using System;
using System.Collections.Generic;
using System.Windows;

namespace MiuDesktop;

internal enum GeminiAction
{
    None, Dash, Jump, Glide, Perch, Lean, Climb, Ceiling, Peek, Slide, Wave,
    Groom, Stretch, Look, Sneeze, Ribbon, Magic, Orb, Horn, Tail, Pat, Poke,
    Held, Fall, Land, Splat, Chase, PointerRest, Typing, Reminder, LowBattery, Clone,
    WindowClimb, Yawn, Pounce, Waking, Sulking, Angry, GoingToBed, ReminderApproach, ReminderReturn, ReadingAngry,
    Walk
}

internal sealed class GeminiBehavior(PetMotion motion, Func<Size, DesktopLedge?>? findClimbWindow = null)
{
    private readonly record struct SuspendedActivity(PetActivity Activity, double Duration, double Elapsed,
        bool AutonomousReading);
    private readonly record struct SleepRequest(PetActivity Activity, bool Automatic, double? Recovery);

    private readonly GeminiActivityPlanner planner = new();
    private readonly Stack<SuspendedActivity> suspendedActivities = new();
    private const double YawnDuration = 2.5;
    internal const double PerchApproachSeconds = 1.1;
    private const double PerchSeatedSeconds = 18;
    private const int ReadingInterruptionLimit = 3;
    public const double WakeDuration = 2.35;
    public const double WakeMoodDuration = 2;
    // All three characters close the book and stand before reacting.
    public const int ReadingAngerFrames = 80;
    public const double ReadingAngerDuration = ReadingAngerFrames / (double)GeminiClips.FramesPerSecond;
    public const double SleepPeekDuration = .84;
    public const double ReminderDisplaySeconds = 5;
    private const double WakeClickGap = .48;
    private const int WakeClickCount = 3;
    private const double IdleBetweenActions = 15;
    private double nextAction = IdleBetweenActions;
    private double remaining;
    private Vector velocity;
    private Point origin;
    private Point target;
    private double groundSpeed;
    private bool supported;
    private bool deepSleep;
    private double? automaticSleepStartEnergy;
    private double? manualSleepTarget;
    private bool autonomousMeal;
    private bool autonomousReading;
    private int readingInterruptions;
    private bool readingPausedByUser;
    private int sleepClicks;
    private double lastSleepClick = double.NegativeInfinity;
    private GeminiAction wakeMood;
    private bool ideCoding;
    private nint perchWindow;
    private bool leftWindowEdge;
    private bool alreadyOnWall;
    private GeminiAction? afterLanding;
    private SleepRequest? pendingSleep;
    private Point reminderReturn;
    private GeminiReminder showingReminder;
    public GeminiAction Action { get; private set; }
    public double Elapsed { get; private set; }
    public bool FacingLeft { get; private set; }
    public nint AttachedWindow => perchWindow;
    public GeminiVitals Vitals => planner.Needs.Vitals;
    public bool IsSleeping => motion.CurrentActivity?.Pose == PetPose.Sleeping;
    public bool IsGoingToSleep => pendingSleep.HasValue;
    public bool IsReminding => Action is GeminiAction.ReminderApproach or GeminiAction.Reminder or GeminiAction.ReminderReturn;
    public GeminiReminder? ReminderSign => Action == GeminiAction.Reminder ? showingReminder : null;
    public GeminiReminders Reminders { get; } = new();
    private double? SleepActivityRemaining => IsSleeping && motion.CurrentActivityDuration is { } duration
        ? Math.Max(0, duration - motion.PoseElapsed) : null;
    public double? SleepRemainingSeconds
    {
        get
        {
            double? remaining = SleepActivityRemaining;
            if (remaining is { } scheduled && manualSleepTarget is { } target)
                return Math.Min(scheduled, GeminiNeeds.GetSleepRecoverySeconds(Vitals.Energy, target));
            return remaining;
        }
    }
    public bool IsWaking => Action is GeminiAction.Waking or GeminiAction.Sulking or GeminiAction.Angry;
    public bool WakingFromClicks { get; private set; }
    public bool SleepClickProtected => IsSleeping && deepSleep && Vitals.Energy < GeminiNeeds.DeepSleepWakeAt;
    public bool CanWakeWithButton => IsSleeping && Vitals.Energy >= GeminiNeeds.DeepSleepBelow;
    public double SleepPeekAge { get; private set; } = double.PositiveInfinity;
    public bool StayAwakeUntilExhausted => planner.Needs.StayAwakeUntilExhausted;
    public double? AutomaticSleepStartEnergy => IsSleeping ? automaticSleepStartEnergy : null;
    public double? ManualSleepTarget => IsSleeping ? manualSleepTarget : null;
    public PetPose? LockedMeal => autonomousMeal &&
        motion.CurrentActivity is { Pose: PetPose.Eating or PetPose.Tea } activity ? activity.Pose : null;
    public bool BlocksUserActions => IsSleeping || IsGoingToSleep || IsWaking || LockedMeal is not null;
    public bool CanReact => Action is GeminiAction.None or GeminiAction.Dash or GeminiAction.Walk;
    public bool CanPlayWithPointer => Action == GeminiAction.None && motion.Pose == PetPose.Idle && !IdeFocused;
    public bool FallingTowardGround => Action == GeminiAction.Fall && velocity.Y >= 0;
    private const double Gravity = 1480, HardLandingSpeed = 990;

    // Only a hint for preloading. Actual contact speed still determines the reaction.
    internal bool ExpectHardLanding(double scale)
    {
        double drop = Math.Max(0, motion.Bounds.Bottom - motion.Position.Y);
        double threshold = HardLandingSpeed * scale;
        return velocity.Y * velocity.Y + 2 * Gravity * scale * drop > threshold * threshold;
    }
    public bool FollowsPointer { get; set; } = true;
    public bool IdeFocused { get; set; }
    public bool IsIdeCoding => ideCoding && motion.CurrentActivity?.Pose == PetPose.Coding;
    public bool ChaseEnabled { get; set; } = true;
    public bool TypingEnabled { get; set; }
    public bool TailRibbonEnabled { get; set; } = true;
    public bool WalkEnabled { get; set; }
    internal double SeatHeight { get; set; } = .70;
    public double ApproachDuration { get; private set; }
    internal double ApproachDistance => (target - origin).Length;
    public bool ApproachingEdge => (Action is GeminiAction.Climb or GeminiAction.Lean or GeminiAction.Slide or GeminiAction.Peek)
        && Elapsed < ApproachDuration;
    public double EdgeTime => Math.Max(0, Elapsed - ApproachDuration);
    public bool SlidingDown => Action == GeminiAction.Slide && (alreadyOnWall || EdgeTime >= 1.83);

    public GeminiProgress CaptureProgress() => SleepActivityRemaining is { } remaining
        ? new GeminiProgress(Vitals, remaining, deepSleep, automaticSleepStartEnergy,
            GeminiNeeds.EnergyPerSecondAsleep, ManualSleepTarget: manualSleepTarget)
        : new GeminiProgress(Vitals, StayAwakeUntilExhausted: StayAwakeUntilExhausted);

    public void RestoreProgress(GeminiProgress progress)
    {
        planner.Needs.Restore(progress.Vitals);
        planner.Needs.StayAwakeUntilExhausted = progress.StayAwakeUntilExhausted;
        if (!double.IsFinite(progress.SleepRemaining) || progress.SleepRemaining <= 0)
            return;
        if (progress.AutomaticSleepStartEnergy is { } start && (!double.IsFinite(start) || start < 0 ||
            start >= GeminiNeeds.SleepBelow))
            return;

        var sleep = Array.Find(PetActivity.All, activity => activity.Pose == PetPose.Sleeping)!;
        double regularDuration = sleep.Duration + GeminiActivityTiming.ExtraTime(sleep.Pose);
        manualSleepTarget = progress.AutomaticSleepStartEnergy is null && progress.ManualSleepTarget is > 0 and <= 1
            ? progress.ManualSleepTarget : null;
        double fullRecovery = planner.Needs.SleepDuration(regularDuration, manualSleepTarget);
        double remainingSleep = manualSleepTarget is null && progress.SleepRecoveryRate == GeminiNeeds.EnergyPerSecondAsleep
            ? Math.Min(progress.SleepRemaining, fullRecovery)
            : fullRecovery;
        Reset(remainingSleep + 4.5);
        deepSleep = progress.DeepSleep || Vitals.Energy < GeminiNeeds.DeepSleepBelow;
        automaticSleepStartEnergy = progress.AutomaticSleepStartEnergy;
        autonomousMeal = false;
        planner.Needs.StayAwakeUntilExhausted = false;
        ResetSleepTaps();
        motion.StartActivity(sleep, remainingSleep);
    }

    public bool WakeWithButton() => CanWakeWithButton && Wake();

    public bool TapSleeper(double now)
    {
        if (!IsSleeping)
            return false;

        // Repeated taps extend the glance without closing and reopening the
        // eyelids on every click. Sleep and its recovery timer continue.
        SleepPeekAge = SleepPeekAge >= SleepPeekDuration ? 0 : Math.Min(SleepPeekAge, SleepPeekDuration * .22);
        sleepClicks = SleepClickProtected ? 0 : now - lastSleepClick <= WakeClickGap ? sleepClicks + 1 : 1;
        lastSleepClick = now;
        return sleepClicks >= WakeClickCount && CanWakeWithButton && Wake(fromClicks: true);
    }

    public void InterruptSleepTaps()
    {
        sleepClicks = 0;
        lastSleepClick = double.NegativeInfinity;
    }

    private void ResetSleepTaps()
    {
        InterruptSleepTaps();
        SleepPeekAge = double.PositiveInfinity;
    }

    private bool Wake(bool fromClicks = false)
    {
        WakingFromClicks = fromClicks;
        wakeMood = Vitals.Energy < GeminiNeeds.AngryBelow ? GeminiAction.Angry :
            Vitals.Energy < GeminiNeeds.SulkBelow ? GeminiAction.Sulking : GeminiAction.None;
        motion.StopActivity();
        manualSleepTarget = null;
        planner.Needs.StayAwakeUntilExhausted = true;
        ResetSleepTaps();
        Reset();
        Begin(GeminiAction.Waking, WakeDuration);
        return true;
    }

    public void Reset(double pause = IdleBetweenActions)
    {
        Action = GeminiAction.None;
        Elapsed = 0;
        remaining = 0;
        velocity = default;
        supported = false;
        perchWindow = 0;
        afterLanding = null;
        nextAction = pause;
        motion.Settle(pause);
    }

    public void Release(Vector speed)
    {
        Reset();
        if (motion.Bounds.Bottom - motion.Position.Y > 2 || speed.Length > 160)
        {
            velocity = speed;
            if (Math.Abs(speed.X) > 30)
                FacingLeft = speed.X < 0;
            Begin(GeminiAction.Fall, double.PositiveInfinity);
        }
    }

    public void Begin(GeminiAction action, double seconds)
    {
        Action = action;
        Elapsed = 0;
        remaining = seconds;
        planner.Started(new GeminiPlan(action));
    }

    public bool PlayActivity(PetActivity activity, bool autonomous = false, double? sleepRecovery = null)
    {
        if (BlocksUserActions || (autonomous && activity.Pose == PetPose.Sleeping && !planner.Needs.NeedsSleep))
            return false;
        if (sleepRecovery is { } recovery && recovery is not (> 0 and <= 1))
            return false;
        if (motion.CurrentActivity == activity && !IsIdeCoding)
            return true;
        if (activity.Pose == PetPose.Reading)
        {
            DiscardSuspended(PetPose.Reading);
            readingInterruptions = 0;
            readingPausedByUser = false;
        }
        SuspendActivity(userInitiated: !autonomous);
        if (activity.Pose == PetPose.Sleeping)
        {
            var request = new SleepRequest(activity, autonomous, sleepRecovery);
            Rect bounds = motion.Bounds;
            if ((bounds.BottomRight - motion.Position).LengthSquared <= 4)
                StartSleeping(request);
            else
            {
                pendingSleep = request;
                if (motion.Position.Y < bounds.Bottom - 2)
                    Release(default);
                else
                    Begin(GeminiAction.GoingToBed, double.PositiveInfinity);
            }
            return true;
        }
        double duration = GeminiActivityTiming.ChooseDuration(activity);
        autonomousReading = autonomous && activity.Pose == PetPose.Reading;
        autonomousMeal = autonomous && (activity.Pose is PetPose.Eating or PetPose.Tea);
        motion.StartActivity(activity, duration);
        nextAction = duration + IdleBetweenActions;
        planner.Started(new GeminiPlan(GeminiAction.None, activity));
        return true;
    }

    private void StartSleeping(SleepRequest request)
    {
        pendingSleep = null;
        Reset();
        motion.MoveTo(motion.Bounds.BottomRight);
        ResetSleepTaps();
        planner.Needs.StayAwakeUntilExhausted = false;
        deepSleep = Vitals.Energy < GeminiNeeds.DeepSleepBelow;
        automaticSleepStartEnergy = request.Automatic ? Vitals.Energy : null;
        manualSleepTarget = request.Automatic ? null : GeminiNeeds.GetManualSleepTarget(Vitals.Energy, request.Recovery);
        autonomousMeal = false;
        autonomousReading = false;
        double duration = planner.Needs.SleepDuration(GeminiActivityTiming.ChooseDuration(request.Activity), manualSleepTarget);
        motion.StartActivity(request.Activity, duration);
        planner.Started(new GeminiPlan(GeminiAction.None, request.Activity));
    }

    public void SuspendActivity(bool userInitiated = false)
    {
        if (IsSleeping)
            return;
        bool reading = motion.CurrentActivity?.Pose == PetPose.Reading;
        bool abandonReading = userInitiated && (reading || readingPausedByUser) &&
            ++readingInterruptions >= ReadingInterruptionLimit;
        if (abandonReading)
        {
            DiscardSuspended(PetPose.Reading);
            readingPausedByUser = false;
        }
        else if (reading)
            readingPausedByUser = userInitiated;

        if (!(reading && abandonReading) && !IsIdeCoding && motion.CurrentActivity is { } activity &&
            motion.CurrentActivityDuration is { } duration)
            suspendedActivities.Push(new SuspendedActivity(activity, duration, motion.PoseElapsed,
                autonomousReading));

        motion.StopActivity();
        ideCoding = false;
    }

    public bool StopReadingFromPointer()
    {
        if (Action != GeminiAction.None || motion.CurrentActivity?.Pose != PetPose.Reading)
            return false;
        motion.StopActivity();
        DiscardSuspended(PetPose.Reading);
        autonomousReading = readingPausedByUser = false;
        readingInterruptions = 0;
        Begin(GeminiAction.ReadingAngry, ReadingAngerDuration);
        return true;
    }

    private void DiscardSuspended(PetPose pose)
    {
        var paused = suspendedActivities.ToArray();
        suspendedActivities.Clear();
        for (int i = paused.Length - 1; i >= 0; i--)
            if (paused[i].Activity.Pose != pose)
                suspendedActivities.Push(paused[i]);
    }

    public void ClearSuspendedActivities()
    {
        suspendedActivities.Clear();
        pendingSleep = null;
        readingInterruptions = 0;
        readingPausedByUser = false;
    }

    private bool ResumeActivity(PetPose? urgent)
    {
        if (!suspendedActivities.TryPeek(out var paused) || (IdeFocused && paused.AutonomousReading) ||
            (urgent.HasValue && paused.Activity.Pose != urgent))
            return false;

        suspendedActivities.Pop();
        if (paused.Activity.Pose == PetPose.Reading)
            readingPausedByUser = false;
        autonomousReading = paused.AutonomousReading;
        autonomousMeal = false;
        motion.StartActivity(paused.Activity, paused.Duration, paused.Elapsed);
        nextAction = paused.Duration - paused.Elapsed + IdleBetweenActions;
        return true;
    }

    public void ExtendTyping() => remaining = Math.Max(remaining, 0.66);

    public bool Start(GeminiAction action, double scale, Size size, DesktopLedge? ledge, Point cursor,
        bool userInitiated = true)
    {
        if (BlocksUserActions || (action == GeminiAction.Ribbon && !TailRibbonEnabled) ||
            (action == GeminiAction.Walk && (!WalkEnabled || motion.Bounds.Width < 1)))
            return false;
        if (action is GeminiAction.Perch && (ledge is not { } seat || !CanUseWindow(seat, size, true)) ||
            action is GeminiAction.WindowClimb && (ledge is not { } wall || !CanUseWindow(wall, size, false)))
            return false;
        SuspendActivity(userInitiated);
        afterLanding = null;
        if ((action is GeminiAction.Walk or GeminiAction.Dash or GeminiAction.Jump) &&
            motion.Position.Y < motion.Bounds.Bottom - 2 && !(action == GeminiAction.Jump && supported))
        {
            if (Action is not (GeminiAction.Jump or GeminiAction.Fall or GeminiAction.Land or GeminiAction.Splat))
                Release(default);
            afterLanding = action;
            return true;
        }
        origin = motion.Position;
        supported = false;
        perchWindow = 0;
        velocity = default;
        Rect bounds = motion.Bounds;
        double center = bounds.Left + bounds.Width / 2;
        FacingLeft = origin.X > center;
        double edge = FacingLeft ? bounds.Right : bounds.Left;
        groundSpeed = (FacingLeft ? -1 : 1) * 1.3 * size.Width;
        ApproachDuration = Math.Clamp(Math.Abs(edge - origin.X) / (size.Width * 2.4), 0.22, 2.8);
        alreadyOnWall = action == GeminiAction.Slide && Math.Abs(edge - origin.X) < size.Width * .16 &&
            bounds.Bottom - origin.Y > size.Height * .32;
        if (alreadyOnWall)
            ApproachDuration = 0;
        target = origin;
        switch (action)
        {
            case GeminiAction.Jump:
                velocity.Y = -Math.Min(565 * scale, Math.Sqrt(2 * Gravity * scale * Math.Max(1, origin.Y - bounds.Top)));
                Begin(action, double.PositiveInfinity);
                break;
            case GeminiAction.Glide:
                target = new Point(Math.Clamp(origin.X + (FacingLeft ? -1 : 1) * size.Width * 1.35,
                    bounds.Left, bounds.Right), Math.Max(bounds.Top, origin.Y - size.Height * 0.52));
                Begin(action, 4.15);
                break;
            case GeminiAction.Perch when ledge is { } window:
                perchWindow = window.Handle;
                target = PerchTarget(window, size, origin.X);
                Begin(action, PerchApproachSeconds + PerchSeatedSeconds);
                break;
            case GeminiAction.WindowClimb when ledge is { } climbWindow:
                perchWindow = climbWindow.Handle;
                leftWindowEdge = climbWindow.Bounds.Right > bounds.Right + size.Width * 0.55 ||
                    climbWindow.Bounds.Left >= bounds.Left + size.Width * 0.55 &&
                    Math.Abs(origin.X + size.Width * 0.5 - climbWindow.Bounds.Left) <=
                    Math.Abs(origin.X + size.Width * 0.5 - climbWindow.Bounds.Right);
                FacingLeft = !leftWindowEdge;
                Begin(action, 4.3);
                break;
            case GeminiAction.Lean:
            case GeminiAction.Climb:
            case GeminiAction.Peek:
            case GeminiAction.Slide:
                target = new Point(edge, bounds.Bottom);
                Begin(action, ApproachDuration + (action switch
                {
                    GeminiAction.Climb => 3.3,
                    GeminiAction.Slide => alreadyOnWall ? 2.2 : 4.0,
                    _ => 2.9
                }));
                break;
            case GeminiAction.Ceiling:
                target = new Point(origin.X + (FacingLeft ? -1 : 1) * 250 * scale, bounds.Top);
                Begin(action, 3.7);
                break;
            case GeminiAction.Walk:
                Begin(action, GeminiWalk.Duration);
                break;
            case GeminiAction.Dash:
                Begin(action, 1.45);
                break;
            case GeminiAction.Chase:
                Begin(action, Vitals.Energy < GeminiNeeds.QuietBelow ? 2.5 : 4);
                break;
            case GeminiAction.PointerRest:
                target = new Point(cursor.X - size.Width / 2, cursor.Y - size.Height / 2);
                Begin(action, 4);
                break;
            case GeminiAction.LowBattery:
                groundSpeed = (FacingLeft ? -1 : 1) * 28 * scale;
                Begin(action, 7);
                break;
            default:
                Begin(action, action switch
                {
                    GeminiAction.Typing => 1.15,
                    GeminiAction.Sneeze => 1.5,
                    GeminiAction.Groom => GroomSeconds,
                    GeminiAction.Ribbon => GeminiActivityTiming.RibbonDuration,
                    GeminiAction.Orb => 3.2,
                    GeminiAction.Yawn => YawnDuration,
                    _ => 2.5
                });
                break;
        }
        return true;
    }

    public bool CanUseWindow(DesktopLedge window, Size size, bool seat)
    {
        Rect bounds = motion.Bounds;
        if (seat)
            return window.Bounds.Top >= bounds.Top + size.Height * .66;
        return window.Bounds.Left >= bounds.Left + size.Width * .55 ||
            window.Bounds.Right <= bounds.Right + size.Width * .55;
    }

    public void Step(double elapsed, bool roam, double scale, Size size, DesktopLedge? ledge, Point cursor,
        bool watchingPointer = false, bool holdSleepingPose = false)
    {
        if (roam || IsSleeping)
            planner.Needs.Advance(elapsed, IsSleeping, manualSleepTarget);
        PetActivity? previousActivity = motion.CurrentActivity;
        double activityElapsed = holdSleepingPose && IsSleeping && motion.CurrentActivityDuration is { } duration
            ? Math.Min(elapsed, Math.Max(0, duration - motion.PoseElapsed - 1.0 / GeminiClips.FramesPerSecond))
            : elapsed;
        motion.Step(activityElapsed, false);
        if (previousActivity?.Pose == PetPose.Sleeping)
        {
            SleepPeekAge += elapsed;
            if (IsSleeping && (holdSleepingPose || manualSleepTarget is not { } target || Vitals.Energy < target))
                return;
            motion.StopActivity();
            if (manualSleepTarget.HasValue && Vitals.Energy < GeminiNeeds.SleepBelow)
                planner.Needs.StayAwakeUntilExhausted = true;
            manualSleepTarget = null;
            ResetSleepTaps();
            wakeMood = GeminiAction.None;
            WakingFromClicks = false;
            Begin(GeminiAction.Waking, WakeDuration);
            return;
        }
        if (previousActivity is not null && !motion.IsPerformingActivity)
            planner.Needs.Complete(previousActivity.Pose);
        if (Action == GeminiAction.None)
        {
            if (!roam)
                return;
            if (LockedMeal is null && motion.Position.Y < motion.Bounds.Bottom - 2)
            {
                Release(default);
                return;
            }

            nextAction -= elapsed;
            PetPose? urgent = planner.Needs.UrgentActivity;
            bool reading = motion.CurrentActivity?.Pose == PetPose.Reading;
            if ((IsIdeCoding && (!IdeFocused || urgent.HasValue)) ||
                (reading && (urgent.HasValue || (IdeFocused && autonomousReading))))
            {
                SuspendActivity();
                nextAction = IdleBetweenActions;
            }
            if (!urgent.HasValue && Reminders.Pending is { } reminder &&
                motion.CurrentActivity?.Pose is not (PetPose.Eating or PetPose.Tea))
            {
                SuspendActivity();
                reminderReturn = motion.Position;
                showingReminder = reminder;
                Begin(GeminiAction.ReminderApproach, double.PositiveInfinity);
                return;
            }
            if (motion.IsPerformingActivity)
                return;
            if (ResumeActivity(urgent))
                return;
            if (IdeFocused && !urgent.HasValue)
            {
                var coding = Array.Find(PetActivity.All, activity => activity.Pose == PetPose.Coding)!;
                motion.StartActivity(coding, double.PositiveInfinity);
                ideCoding = true;
                return;
            }
            if ((nextAction > 0 || watchingPointer) && !urgent.HasValue)
                return;
            PickAction(scale, size, ledge, cursor);
            return;
        }

        Elapsed += elapsed;
        remaining -= elapsed;
        switch (Action)
        {
            case GeminiAction.Jump:
                if (Elapsed < .12)
                    break;
                StepAir(elapsed, scale);
                break;
            case GeminiAction.Fall:
                StepAir(elapsed, scale);
                break;
            case GeminiAction.Walk:
                // Re-evaluate the distance at the current pet scale, including mid-walk resizes.
                groundSpeed = (FacingLeft ? -1 : 1) * size.Width * GeminiWalk.StrideWidths;
                if (motion.Position.Y < motion.Bounds.Bottom - 2)
                    Release(new Vector(groundSpeed, 0));
                else
                    MoveGround(GeminiWalk.Phase(Elapsed) - GeminiWalk.Phase(Elapsed - elapsed));
                break;
            case GeminiAction.Dash:
                if (motion.Position.Y < motion.Bounds.Bottom - 2)
                    Release(new Vector(groundSpeed, 0));
                else
                    MoveGround(elapsed);
                break;
            case GeminiAction.Glide:
                double glide = Ease(Math.Min(1, Elapsed / 3.9));
                double flight = Math.Sin(Math.PI * Math.Clamp(Elapsed / 4.1, 0, 1));
                MoveAlong(glide, flight, -Math.Sin(Elapsed * 5) * 6 * scale * flight);
                break;
            case GeminiAction.Perch:
                if (ledge is not { } window || window.Handle != perchWindow)
                {
                    Release(default);
                    break;
                }
                target = PerchTarget(window, size, target.X);
                double approach = Ease(Math.Min(1, Elapsed / PerchApproachSeconds));
                MoveAlong(approach, approach, -Math.Sin(approach * Math.PI) * 35 * scale);
                supported = Elapsed >= PerchApproachSeconds;
                break;
            case GeminiAction.Lean:
            case GeminiAction.Peek:
                double arrive = Ease(Math.Min(1, Elapsed / ApproachDuration));
                MoveAlong(arrive, arrive);
                break;
            case GeminiAction.Climb:
                double up = Ease(Math.Clamp((Elapsed - ApproachDuration) / 2.7, 0, 1));
                double toWall = Ease(Math.Min(1, Elapsed / ApproachDuration));
                MoveAlong(toWall, toWall, -motion.Bounds.Height * up);
                break;
            case GeminiAction.WindowClimb:
                if (ledge is not { } side || side.Handle != perchWindow)
                {
                    Release(default);
                    break;
                }
                double edgeX = leftWindowEdge ? side.Bounds.Left - size.Width * 0.74 :
                    side.Bounds.Right - size.Width * 0.26;
                double foot = Math.Min(motion.Bounds.Bottom, side.Bounds.Bottom - size.Height * 0.7);
                double head = Math.Max(motion.Bounds.Top, side.Bounds.Top - size.Height * 0.40);
                double approachEdge = Ease(Math.Min(1, Elapsed / 0.95));
                double climb = Ease(Math.Clamp((Elapsed - 0.95) / 3.0, 0, 1));
                target = new Point(edgeX, foot + (head - foot) * climb);
                MoveAlong(approachEdge, approachEdge);
                break;
            case GeminiAction.Ceiling:
                MoveAlong(Ease(Math.Clamp((Elapsed - 1.25) / 2.2, 0, 1)), Ease(Math.Min(1, Elapsed / 1.25)));
                break;
            case GeminiAction.Slide:
                if (alreadyOnWall)
                {
                    double descend = Ease(Math.Min(1, Elapsed / 1.82));
                    MoveAlong(Ease(Math.Min(1, Elapsed / .19)), descend);
                    break;
                }
                double wallTime = Elapsed - ApproachDuration;
                double elevation = wallTime < 1.65 ? Ease(Math.Clamp(wallTime / 1.65, 0, 1)) :
                    1 - Ease(Math.Clamp((wallTime - 1.85) / 1.85, 0, 1));
                double rise = motion.Bounds.Height * .83;
                double toSlide = Ease(Math.Min(1, Elapsed / ApproachDuration));
                MoveAlong(toSlide, toSlide, -rise * elevation);
                break;
            case GeminiAction.Chase:
                Point position = motion.Position;
                FacingLeft = cursor.X < position.X + size.Width * .5;
                target = BesidePointer(cursor, size);
                if ((target - position).Length < 54 * scale)
                {
                    origin = position;
                    Begin(GeminiAction.Pounce, 0.59);
                    break;
                }
                motion.MoveTo(new Point(position.X + Math.Clamp(target.X - position.X, -570 * scale * elapsed, 570 * scale * elapsed),
                    position.Y + Math.Clamp(target.Y - position.Y, -340 * scale * elapsed, 340 * scale * elapsed)));
                break;
            case GeminiAction.PointerRest:
                if ((BesidePointer(cursor, size) - motion.Position).Length > 75 * scale)
                    Release(default);
                break;
            case GeminiAction.Pounce:
                double pounce = Math.Clamp((Elapsed - 0.12) / 0.38, 0, 1);
                target = BesidePointer(cursor, size);
                MoveAlong(Ease(pounce), Ease(pounce), -32 * scale * Math.Sin(pounce * Math.PI));
                if (remaining <= 0)
                    Begin(GeminiAction.PointerRest, 3.2);
                break;
            case GeminiAction.GoingToBed:
                if (pendingSleep is { } sleep && TravelAlongFloor(motion.Bounds.Right, elapsed, scale))
                    StartSleeping(sleep);
                return;
            case GeminiAction.ReminderApproach:
                if (TravelAlongFloor(motion.Bounds.Left + motion.Bounds.Width / 2, elapsed, scale))
                {
                    Begin(GeminiAction.Reminder, ReminderDisplaySeconds);
                    Reminders.Shown(showingReminder);
                }
                return;
            case GeminiAction.Reminder:
                if (remaining <= 0)
                    Begin(GeminiAction.ReminderReturn, double.PositiveInfinity);
                return;
            case GeminiAction.ReminderReturn:
                if (TravelAlongFloor(reminderReturn.X, elapsed, scale))
                    Reset();
                return;
            case GeminiAction.LowBattery:
                MoveGround(elapsed);
                break;
            case GeminiAction.Poke:
            case GeminiAction.Sneeze:
                if (Action == GeminiAction.Sneeze && Elapsed is > 0.42 and < 0.63)
                    motion.MoveTo(origin + new Vector(-Math.Sin((Elapsed - .42) / .21 * Math.PI) * size.Width * .04, 0));
                else if (Action == GeminiAction.Poke && Elapsed < 0.22)
                    motion.MoveTo(new Point(motion.Position.X + (FacingLeft ? 1 : -1) * elapsed * 110 * scale, motion.Position.Y));
                break;
        }

        if (remaining <= 0)
        {
            if (pendingSleep.HasValue)
            {
                Begin(GeminiAction.GoingToBed, double.PositiveInfinity);
                return;
            }
            if (Action == GeminiAction.Waking && wakeMood != GeminiAction.None)
            {
                Begin(wakeMood, WakeMoodDuration);
                return;
            }
            GeminiAction? pending = afterLanding;
            Release(default);
            if (pending is { } selected)
                Start(selected, scale, size, ledge, cursor, userInitiated: false);
        }
    }

    private void PickAction(double scale, Size size, DesktopLedge? ledge, Point cursor)
    {
        bool windowSeat = ledge is { } window && CanUseWindow(window, size, true);
        bool verticalRoom = motion.Bounds.Height >= size.Height * .45;
        DesktopLedge? climbTarget = null;
        if (verticalRoom && planner.Needs.UrgentActivity is null)
        {
            var candidate = findClimbWindow is null ? ledge : findClimbWindow(size);
            if (candidate is { } climbWindow && CanUseWindow(climbWindow, size, false))
                climbTarget = climbWindow;
        }
        Point center = motion.Position + new Vector(size.Width / 2, size.Height / 2);
        GeminiPlan plan = planner.Choose(windowSeat, motion.Bounds.Width >= size.Width * .85,
            verticalRoom, (cursor - center).Length <= size.Height * 1.4,
            TailRibbonEnabled, windowClimb: climbTarget.HasValue, walk: WalkEnabled);
        if (plan.Activity is { } activity)
            PlayActivity(activity, autonomous: true);
        else
            Start(plan.Action, scale, size, plan.Action == GeminiAction.WindowClimb ? climbTarget : ledge,
                cursor, userInitiated: false);
    }

    private Point PerchTarget(DesktopLedge ledge, Size size, double x)
    {
        double min = ledge.Bounds.Left - size.Width * 0.25;
        double max = ledge.Bounds.Right - size.Width * 0.75;
        return new Point(min <= max ? Math.Clamp(x, min, max) : (min + max) / 2,
            ledge.Bounds.Top - size.Height * SeatHeight);
    }

    private Point BesidePointer(Point cursor, Size size) => new(
        Math.Clamp(cursor.X - size.Width * (FacingLeft ? 0.12 : 0.88), motion.Bounds.Left, motion.Bounds.Right),
        Math.Clamp(cursor.Y - size.Height * 0.84, motion.Bounds.Top, motion.Bounds.Bottom));

    private void StepAir(double elapsed, double scale)
    {
        Point position = motion.Position;
        velocity.Y += Gravity * scale * elapsed;
        position += velocity * elapsed;
        if (position.X < motion.Bounds.Left || position.X > motion.Bounds.Right)
        {
            velocity.X *= -0.38;
            FacingLeft = velocity.X < 0;
        }
        if (position.Y <= motion.Bounds.Top && velocity.Y < 0)
            velocity.Y = 0;
        motion.MoveTo(position);
        if (Action == GeminiAction.Jump && velocity.Y >= 0)
            Begin(GeminiAction.Fall, double.PositiveInfinity);
        if (position.Y >= motion.Bounds.Bottom && velocity.Y >= 0)
        {
            bool hard = velocity.Y > HardLandingSpeed * scale;
            velocity = default;
            Begin(hard ? GeminiAction.Splat : GeminiAction.Land, hard ? 1.65 : 0.46);
        }
    }

    internal const double GroomSeconds=1.34;
    private void MoveGround(double elapsed)
    {
        Point position = motion.Position;
        double x = position.X + groundSpeed * elapsed;
        if (x < motion.Bounds.Left || x > motion.Bounds.Right)
        {
            groundSpeed = -groundSpeed;
            FacingLeft = groundSpeed < 0;
        }
        motion.MoveTo(new Point(x, motion.Bounds.Bottom));
    }

    private bool TravelAlongFloor(double destination, double elapsed, double scale)
    {
        Rect bounds = motion.Bounds;
        double x = motion.Position.X;
        double distance = Math.Clamp(destination, bounds.Left, bounds.Right) - x;
        if (distance != 0)
            FacingLeft = distance < 0;
        double step = Math.Max(280 * scale, bounds.Width / 6) * elapsed;
        motion.MoveTo(new Point(x + Math.Clamp(distance, -step, step), bounds.Bottom));
        return Math.Abs(distance) <= step;
    }

    private void MoveAlong(double x, double y, double height = 0) =>
        motion.MoveTo(new Point(origin.X + (target.X - origin.X) * x,
            origin.Y + (target.Y - origin.Y) * y + height));

    private static double Ease(double value) => value * value * (3 - 2 * value);
}
