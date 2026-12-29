using System;

namespace MiuDesktop;

internal readonly record struct GeminiVitals(double Hunger, double Thirst, double Energy);
internal readonly record struct GeminiProgress(GeminiVitals Vitals, double SleepRemaining = 0,
    bool DeepSleep = false, double? AutomaticSleepStartEnergy = null, double? SleepRecoveryRate = null,
    bool StayAwakeUntilExhausted = false, double? ManualSleepTarget = null);

internal sealed class GeminiNeeds
{
    public const double EatOrDrinkAt = .70;
    public const double QuietBelow = .50;
    public const double SleepBelow = .30;
    public const double DeepSleepBelow = .15;
    public const double DeepSleepWakeAt = .40;
    public const double SulkBelow = .60;
    public const double AngryBelow = .40;
    public const int MinutesToThirst = 15;
    public const int MinutesToHunger = 20;
    private const double SleepTarget = .85;
    private const double NeedsRateWhileSleeping = .25;
    private const double EnergyPerSecondAwake = .01 / 60;
    public const double EnergyPerSecondAsleep = .03 / 120;

    public double Energy { get; private set; } = .80;
    public double Hunger { get; private set; }
    public double Thirst { get; private set; }
    public GeminiVitals Vitals => new(Hunger, Thirst, Energy);
    public bool StayAwakeUntilExhausted { get; set; }
    public bool NeedsSleep => Energy < (StayAwakeUntilExhausted ? DeepSleepBelow : SleepBelow);

    public void Restore(GeminiVitals vitals)
    {
        Hunger = RestoreLevel(vitals.Hunger, Hunger);
        Thirst = RestoreLevel(vitals.Thirst, Thirst);
        Energy = RestoreLevel(vitals.Energy, Energy);
    }

    private static double RestoreLevel(double value, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, 0, 1) : fallback;

    public PetPose? UrgentActivity => NeedsSleep ? PetPose.Sleeping : MealActivity;

    public PetPose? MealActivity => Math.Max(Hunger, Thirst) < EatOrDrinkAt ? null :
        Thirst >= Hunger ? PetPose.Tea : PetPose.Eating;

    public static double GetManualSleepTarget(double energy, double? requestedRecovery) =>
        requestedRecovery is { } recovery ? Math.Min(1, energy + recovery) : 1;

    public static double GetSleepRecoverySeconds(double energy, double target) =>
        Math.Max(0, target - energy) / EnergyPerSecondAsleep;

    public double SleepDuration(double animationDuration, double? manualTarget = null) =>
        Math.Max(animationDuration, GetSleepRecoverySeconds(Energy, manualTarget ?? SleepTarget));

    public void Advance(double elapsed, bool sleeping, double? manualSleepTarget = null)
    {
        Energy = sleeping ? Math.Min(Math.Max(Energy, manualSleepTarget ?? 1), Energy + elapsed * EnergyPerSecondAsleep) :
            Math.Max(0, Energy - elapsed * EnergyPerSecondAwake);
        double needsElapsed = sleeping ? elapsed * NeedsRateWhileSleeping : elapsed;
        Hunger = Math.Min(1, Hunger + needsElapsed * EatOrDrinkAt / (MinutesToHunger * 60));
        Thirst = Math.Min(1, Thirst + needsElapsed * EatOrDrinkAt / (MinutesToThirst * 60));
    }

    public void RegisterEffort(GeminiAction action)
    {
        // A short jump or glide is lighter than sprinting, chasing or climbing.
        double effort = action switch
        {
            GeminiAction.Walk => .25,
            GeminiAction.Jump or GeminiAction.Glide => .5,
            GeminiAction.Dash or GeminiAction.Chase or GeminiAction.Climb or
                GeminiAction.WindowClimb or GeminiAction.Ceiling => 1,
            _ => 0
        };
        Energy = Math.Max(0, Energy - .015 * effort);
        Hunger = Math.Min(1, Hunger + .0025 * effort);
        Thirst = Math.Min(1, Thirst + .006 * effort);
    }

    public void Complete(PetPose pose)
    {
        if (pose == PetPose.Eating)
            Hunger = 0;
        else if (pose == PetPose.Tea)
            Thirst = 0;
    }
}
