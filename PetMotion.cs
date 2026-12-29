using System;
using System.Windows;

namespace MiuDesktop;

internal enum PetPose
{
    Idle = 0,
    RunRight = 1,
    RunLeft = 2,
    Jump = 4,
    Skincare,
    Selfie,
    Coding,
    Tea,
    Eating,
    Sleeping,
    Reading
}

internal sealed class PetMotion
{
    public const double JumpDuration = 0.68;

    private readonly Random random;
    private double horizontalSpeed;
    private double runLeft;
    private double nextJump = double.PositiveInfinity;
    private double restLeft = 2;
    private double jumpElapsed = JumpDuration;
    private double idleElapsed;
    private double strideElapsed;
    private PetActivity? activity;
    private double activityElapsed;
    private double activityDuration;
    private double nextActivity = double.PositiveInfinity;

    public Point Position { get; private set; }
    public Rect Bounds { get; private set; }
    public bool IsJumping => jumpElapsed < JumpDuration;
    public bool IsPerformingActivity => activity is not null;
    public PetActivity? CurrentActivity => activity;
    public PetActivity[] RandomActivities { get; set; } = PetActivity.RandomChoices;
    public double? CurrentActivityDuration => activity is null ? null : activityDuration;
    public PetPose Pose => activity?.Pose ?? (IsJumping ? PetPose.Jump :
        restLeft > 0 ? PetPose.Idle :
        horizontalSpeed < 0 ? PetPose.RunLeft : PetPose.RunRight);
    public double PoseElapsed => activity is not null ? activityElapsed : Pose switch
    {
        PetPose.Jump => jumpElapsed,
        PetPose.Idle => idleElapsed,
        _ => strideElapsed
    };

    public PetMotion(Random? random = null) => this.random = random ?? Random.Shared;

    public void SetBounds(Rect bounds)
    {
        Bounds = bounds;
        MoveTo(Position);
    }

    public void MoveTo(Point point) => Position = new Point(
        Math.Clamp(point.X, Bounds.Left, Bounds.Right),
        Math.Clamp(point.Y, Bounds.Top, Bounds.Bottom));

    public void Jump()
    {
        StopActivity();
        if (!IsJumping)
            jumpElapsed = 0;
    }

    public void StartActivity(PetActivity selected, double? duration = null, double elapsed = 0)
    {
        jumpElapsed = JumpDuration;
        activityDuration = duration ?? selected.Duration;
        Settle(Math.Max(restLeft, activityDuration - elapsed + 1.5));
        activity = selected;
        activityElapsed = elapsed;
    }

    public void StopActivity() => activity = null;

    public void Settle(double seconds)
    {
        restLeft = seconds;
        idleElapsed = 0;
        nextActivity = double.PositiveInfinity;
    }

    public void Step(double seconds, bool roaming, double pixelScale = 1)
    {
        if (activity is not null)
        {
            activityElapsed += seconds;
            if (activityElapsed >= activityDuration)
                StopActivity();
        }

        if (IsJumping)
            jumpElapsed = Math.Min(JumpDuration, jumpElapsed + seconds);
        idleElapsed += seconds;
        if (!roaming)
            return;

        if (restLeft > 0)
        {
            restLeft -= seconds;
            nextActivity -= seconds;
            if (nextActivity <= 0 && !IsJumping)
                StartActivity(RandomActivities[random.Next(RandomActivities.Length)]);
            if (restLeft > 0 || IsJumping || IsPerformingActivity)
            {
                restLeft = Math.Max(restLeft, 0.01);
                return;
            }

            double centerX = Bounds.Left + Bounds.Width / 2;
            horizontalSpeed = Position.X < centerX ? Between(83, 112) : -Between(83, 112);
            runLeft = Between(2.3, 4.4);
            nextJump = random.NextDouble() < 0.75 ? Between(0.7, runLeft - 0.7) : double.PositiveInfinity;
            strideElapsed = 0;
        }

        runLeft -= seconds;
        nextJump -= seconds;
        if (runLeft <= 0 && !IsJumping)
        {
            Settle(Between(5, 11));
            if (random.NextDouble() < 0.75)
                nextActivity = Between(1.4, 2.8);
            return;
        }

        if (nextJump <= 0 && !IsJumping)
        {
            Jump();
            nextJump = double.PositiveInfinity;
        }

        strideElapsed += seconds;
        double targetX = Position.X + horizontalSpeed * seconds * pixelScale;
        if (targetX < Bounds.Left || targetX > Bounds.Right)
            horizontalSpeed = -horizontalSpeed;
        MoveTo(new Point(targetX, Position.Y));
    }

    private double Between(double min, double max) => min + random.NextDouble() * (max - min);
}
