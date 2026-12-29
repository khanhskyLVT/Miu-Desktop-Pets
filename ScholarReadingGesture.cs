using System;
using System.Windows;

namespace MiuDesktop;

internal sealed class ScholarReadingGesture
{
    private const double MaxPause = .65;
    private const double CancelAfter = 1.5;
    private const int CancelAfterReversals = 3;
    private const double SulkSeconds = 1.05;
    private Point? previous;
    private double laneY, extremeX, lastMotion, sulkUntil;
    private double? started;
    private int direction, reversals;

    public bool IsSulking(double now) => now < sulkUntil;

    public bool Observe(double now, Point cursor, Size size, bool nearby)
    {
        if (!nearby)
        {
            ResetSweep();
            return false;
        }
        if (previous is not { } last || now - lastMotion > MaxPause ||
            Math.Abs(cursor.Y - laneY) > Math.Max(18, size.Height * .22))
        {
            ResetSweep();
            previous = cursor;
            laneY = cursor.Y;
            extremeX = cursor.X;
            lastMotion = now;
            return false;
        }
        if (Math.Abs(cursor.X - last.X) < Math.Max(1, size.Width * .008))
            return false;

        previous = cursor;
        lastMotion = now;
        started ??= now;
        double delta = cursor.X - extremeX;
        double sweep = Math.Max(18, size.Width * .16);
        if (direction == 0 && Math.Abs(delta) >= sweep)
        {
            direction = Math.Sign(delta);
            extremeX = cursor.X;
        }
        else if (direction * delta > 0)
            extremeX = cursor.X;
        else if (direction * delta <= -sweep)
        {
            direction = -direction;
            extremeX = cursor.X;
            reversals++;
        }

        if (reversals > 0)
            sulkUntil = now + SulkSeconds;
        return reversals >= CancelAfterReversals && now - started.Value >= CancelAfter;
    }

    public void Reset()
    {
        ResetSweep();
        sulkUntil = 0;
    }

    private void ResetSweep()
    {
        previous = null;
        started = null;
        direction = 0;
        reversals = 0;
    }
}
