using System.Windows;

namespace MiuDesktop;

internal sealed class GeminiPointerPlay
{
    private const double InterestSeconds = 2.5;
    private const double MovementTimeout = .65;
    private const double ProximityGrace = .35;
    private Point? movementAnchor;
    private double? firstMovement;
    private double lastMovement;
    private double lastNearby = double.NegativeInfinity;
    private bool playedDuringApproach;

    public bool Watching { get; private set; }

    public bool Observe(double now, Point cursor, bool nearby, bool idle, double movementThreshold)
    {
        if (nearby)
            lastNearby = now;
        else if (now - lastNearby > ProximityGrace)
        {
            Reset();
            return false;
        }
        if (!idle || playedDuringApproach)
        {
            movementAnchor = null;
            firstMovement = null;
            Watching = false;
            return false;
        }
        if (!nearby)
        {
            movementAnchor = cursor;
            Watching &= now - lastMovement <= MovementTimeout;
            return false;
        }

        movementAnchor ??= cursor;
        if ((cursor - movementAnchor.Value).LengthSquared >= movementThreshold * movementThreshold)
        {
            movementAnchor = cursor;
            if (firstMovement is null || now - lastMovement > MovementTimeout)
                firstMovement = now;
            lastMovement = now;
        }
        Watching = firstMovement.HasValue && now - lastMovement <= MovementTimeout;
        return Watching && firstMovement is { } first && now - first >= InterestSeconds;
    }

    public void MarkPlayed()
    {
        playedDuringApproach = true;
        Watching = false;
    }

    public void Reset()
    {
        movementAnchor = null;
        firstMovement = null;
        lastNearby = double.NegativeInfinity;
        playedDuringApproach = false;
        Watching = false;
    }
}
