using System;

namespace MiuDesktop;

internal enum GeminiReminder
{
    Eyes,
    Water
}

internal sealed class GeminiReminders
{
    private static readonly TimeSpan EyeRestInterval = TimeSpan.FromMinutes(80);
    private const double WaterInterval = 50 * 60;
    private double nextWater;
    private DateTimeOffset observedUtc;
    private bool waterPending;

    public bool Enabled { get; private set; }
    public DateTimeOffset? EyeRestDueUtc { get; private set; }
    public event Action? EyeRestScheduleChanged;
    public GeminiReminder? Pending => !Enabled ? null :
        EyeRestDueUtc is { } due && due <= observedUtc ? GeminiReminder.Eyes :
        waterPending ? GeminiReminder.Water : null;

    public void RestoreEyeRestSchedule(DateTimeOffset? savedDue, DateTimeOffset nowUtc)
    {
        EyeRestDueUtc ??= savedDue?.ToUniversalTime() ?? nowUtc + EyeRestInterval;
        observedUtc = nowUtc;
    }

    public void SetEnabled(bool enabled, double now, DateTimeOffset nowUtc)
    {
        RestoreEyeRestSchedule(null, nowUtc);
        if (Enabled == enabled)
            return;
        Enabled = enabled;
        nextWater = now + WaterInterval;
        waterPending = false;
    }

    public void Observe(double now, DateTimeOffset nowUtc)
    {
        observedUtc = nowUtc;
        if (!Enabled)
            return;
        if (now >= nextWater)
        {
            waterPending = true;
            nextWater += (Math.Floor((now - nextWater) / WaterInterval) + 1) * WaterInterval;
        }
    }

    public void Shown(GeminiReminder reminder)
    {
        if (reminder == GeminiReminder.Water)
        {
            waterPending = false;
            return;
        }
        if (EyeRestDueUtc is not { } due || observedUtc < due)
            return;

        // Coalesce missed reminders and keep the original 80-minute schedule.
        long overdueTicks = (observedUtc - due).Ticks;
        EyeRestDueUtc = observedUtc.AddTicks(EyeRestInterval.Ticks - overdueTicks % EyeRestInterval.Ticks);
        EyeRestScheduleChanged?.Invoke();
    }
}
