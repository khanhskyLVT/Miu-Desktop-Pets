using System;
using System.Collections.Generic;
using System.Linq;

namespace MiuDesktop;

internal static class GeminiActivityTiming
{
    private const double Extension = .65;
    private const int MinimumReadingSeconds = 60;
    private const int MaximumReadingSeconds = 3 * 60;
    private const double ScholarFirstPageTurn = 1;
    private const double ScholarPageTurnInterval = 12;
    public const double RibbonDuration = 3.2 * (1 + Extension);

    private static readonly Dictionary<PetPose, (double RepeatAt, double BaseDuration)> extended = PetActivity.All
        .Select(activity => (activity.Pose, RepeatAt: activity.Pose switch
        {
            PetPose.Skincare => 1.75,
            PetPose.Coding => 1.75,
            PetPose.Tea => 1.90,
            PetPose.Eating => 1.70,
            PetPose.Sleeping => 4.20,
            PetPose.Reading => 2.25,
            _ => 0
        }, BaseDuration: activity.Duration))
        .Where(timing => timing.RepeatAt > 0)
        .ToDictionary(timing => timing.Pose, timing => (timing.RepeatAt, timing.BaseDuration));

    public static double ExtraTime(PetPose pose) =>
        pose != PetPose.Reading && extended.TryGetValue(pose, out var timing) ? timing.BaseDuration * Extension : 0;

    public static double ChooseDuration(PetActivity activity) => activity.Pose == PetPose.Reading
        ? Random.Shared.Next(MinimumReadingSeconds, MaximumReadingSeconds + 1)
        : activity.Duration + ExtraTime(activity.Pose);

    public static double ReadingExtraTime(double duration) => duration - extended[PetPose.Reading].BaseDuration;

    public static double ReadingCycle(double extraTime) => extraTime / Math.Ceiling(extraTime / 6);

    public static double ReadingPageInterval(double extraTime) => 5 * ReadingCycle(extraTime);

    public static double ScholarReadingTime(double elapsed, double? duration)
    {
        double clip = extended[PetPose.Reading].BaseDuration;
        if (duration is not { } total || total <= clip)
            return elapsed;

        double extra = total - clip;
        if (elapsed >= extra)
            return elapsed - extra;

        if (elapsed < ScholarFirstPageTurn)
            return 0;
        // The first and last frames match the open book. Leave time for a
        // complete turn before playing the final one at the end of the session.
        double cycle = (elapsed - ScholarFirstPageTurn) % ScholarPageTurnInterval;
        if (extra - elapsed + cycle < clip)
            return 0;
        return cycle < clip ? cycle : 0;
    }

    public static double SpriteTime(PetPose pose, double elapsed, double? duration = null)
    {
        if (!extended.TryGetValue(pose, out var timing) || elapsed <= timing.RepeatAt)
            return elapsed;

        if (pose == PetPose.Coding && duration == double.PositiveInfinity)
        {
            double cycleTime = (elapsed - timing.RepeatAt) % 1.6;
            return timing.RepeatAt - .23 * (1 - Math.Cos(2 * Math.PI * cycleTime / 1.6));
        }

        // Redistribute extra time across whole back-and-forth passes through
        // the motion. Long sleeps keep moving and still finish on the same pose.
        double extra = duration is { } total ? total - timing.BaseDuration : ExtraTime(pose);
        if (extra <= 0 || elapsed >= timing.RepeatAt + extra)
            return elapsed - Math.Max(0, extra);
        double replay = elapsed - timing.RepeatAt;
        if (pose == PetPose.Reading)
        {
            // Stay within the seated reading frames and ease both reversals.
            double angle = 2 * Math.PI * (replay / ReadingCycle(extra));
            return timing.RepeatAt - .32 * (1 - Math.Cos(angle));
        }
        double period = extra / Math.Ceiling(extra / 4.8);
        double phase = replay % period;
        return timing.RepeatAt - Math.Min(phase, period - phase);
    }
}
