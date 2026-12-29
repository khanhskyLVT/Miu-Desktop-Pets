using System;
using System.Collections.Generic;

namespace MiuDesktop;

internal readonly record struct GeminiPlan(GeminiAction Action, PetActivity? Activity = null);

internal sealed class GeminiActivityPlanner(Random? random = null)
{
    private static readonly GeminiPlan[] Candidates =
    [
        .. Array.ConvertAll(PetActivity.RandomChoices, item => new GeminiPlan(GeminiAction.None, item)),
        new(GeminiAction.Dash), new(GeminiAction.Jump), new(GeminiAction.Glide),
        new(GeminiAction.Climb), new(GeminiAction.WindowClimb),
        new(GeminiAction.Perch), new(GeminiAction.Wave), new(GeminiAction.Groom),
        new(GeminiAction.Stretch), new(GeminiAction.Yawn), new(GeminiAction.Look),
        new(GeminiAction.Sneeze), new(GeminiAction.Magic), new(GeminiAction.Orb),
        new(GeminiAction.Ribbon), new(GeminiAction.Walk)
    ];
    private readonly Random variation = random ?? Random.Shared;
    private readonly List<GeminiPlan> recent = new(4);
    public GeminiNeeds Needs { get; } = new();

    public GeminiPlan Choose(bool windowSeat, bool horizontalRoom, bool verticalRoom, bool pointerNearby,
        bool tailRibbon = true, bool windowClimb = false, bool walk = false)
    {
        if (Needs.UrgentActivity is { } urgent)
            return new GeminiPlan(GeminiAction.None, Array.Find(PetActivity.All, activity => activity.Pose == urgent));

        // Stationary gestures are always available, even on a small display.
        GeminiPlan best = default;
        double bestScore = double.NegativeInfinity;
        foreach (var plan in Candidates)
        {
            if (plan.Activity?.Pose is PetPose.Eating or PetPose.Tea or PetPose.Sleeping ||
                (!tailRibbon && plan.Action == GeminiAction.Ribbon) ||
                (!walk && plan.Action == GeminiAction.Walk) ||
                recent.Contains(plan) || !Fits(plan.Action, windowSeat, windowClimb, horizontalRoom, verticalRoom))
                continue;
            double score = Score(plan, pointerNearby) + variation.NextDouble() * .18;
            if (score > bestScore)
            {
                best = plan;
                bestScore = score;
            }
        }
        return best;
    }

    public void Started(GeminiPlan plan)
    {
        Needs.RegisterEffort(plan.Action);
        if (Array.IndexOf(Candidates, plan) < 0)
            return;
        recent.Remove(plan);
        if (recent.Count == 4)
            recent.RemoveAt(0);
        recent.Add(plan);
    }

    private static bool Fits(GeminiAction action, bool windowSeat, bool windowClimb, bool horizontalRoom, bool verticalRoom) =>
        action switch
        {
            GeminiAction.Perch => windowSeat,
            GeminiAction.WindowClimb => windowClimb && verticalRoom,
            GeminiAction.Walk or GeminiAction.Dash => horizontalRoom,
            GeminiAction.Jump or GeminiAction.Climb => verticalRoom,
            GeminiAction.Glide => horizontalRoom && verticalRoom,
            _ => true
        };

    private double Score(GeminiPlan plan, bool pointerNearby)
    {
        double energy = Needs.Energy;
        if (plan.Activity is { } daily)
            return daily.Pose switch
            {
                PetPose.Reading => .69 + (1 - energy) * .10,
                PetPose.Selfie => pointerNearby ? .81 : .70,
                _ => .77
            };

        return plan.Action switch
        {
            GeminiAction.Walk => energy < GeminiNeeds.QuietBelow ? .54 : .84,
            GeminiAction.Dash or GeminiAction.Jump or GeminiAction.Glide => energy < GeminiNeeds.QuietBelow ? .48 : .88,
            GeminiAction.Climb or GeminiAction.WindowClimb => energy < GeminiNeeds.QuietBelow ? .48 : .82,
            GeminiAction.Perch => .73 + (1 - energy) * .21,
            GeminiAction.Wave or GeminiAction.Look => pointerNearby ? .92 : .64,
            GeminiAction.Yawn => .55 + (1 - energy) * .29,
            _ => .75
        };
    }
}
