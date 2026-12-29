using System;
using System.Windows;
using System.Windows.Media;

namespace MiuDesktop;

internal readonly record struct GeminiCarryExpression(double GazeX, double GazeY, double EyeOpen,
    double Surprise, double Smile);

internal sealed class GeminiCarryMotion
{
    private const double TurnDelay = .078;
    private Point previous;
    private double time;
    private Vector velocity;
    private double angle, angularSpeed;
    private double age;
    private double turnIntent, lastTurn, surprise;

    public double Angle => angle;
    public Vector Legs { get; private set; }
    public bool FacingLeft { get; private set; }
    public GeminiCarryExpression Expression { get; private set; }

    public void Start(Point cursor, double now, bool facingLeft = false)
    {
        previous = cursor;
        time = now;
        velocity = default;
        angle = angularSpeed = age = 0;
        Legs = default;
        FacingLeft = facingLeft;
        turnIntent = surprise = 0;
        lastTurn = double.NegativeInfinity;
        Expression = new(0, 0, 1, 0, 0);
    }

    public void Sample(Point cursor, double now, double pixelsPerDip)
    {
        double elapsed = now - time;
        if (elapsed < .006)
            return;
        Vector speed = (cursor - previous) / (Math.Max(.008, elapsed) * pixelsPerDip);
        speed.X = Math.Clamp(speed.X, -1600, 1600);
        speed.Y = Math.Clamp(speed.Y, -1000, 1000);
        previous = cursor;
        time = now;

        double dt = Math.Min(elapsed, .075);
        age += dt;
        velocity += (speed - velocity) * (1 - Math.Exp(-16 * dt));
        double forward = FacingLeft ? -velocity.X : velocity.X;
        if (forward < -90)
        {
            turnIntent += dt;
            if (turnIntent >= TurnDelay)
            {
                FacingLeft = !FacingLeft;
                lastTurn = age;
                turnIntent = 0;
            }
        }
        else
            turnIntent = Math.Max(0, turnIntent - dt * 2);

        double reaction = Math.Clamp((speed - velocity).Length / 850, 0, 1);
        double burst = Math.Exp(-(age - lastTurn) * 6);
        double mood = Math.Max(reaction, burst * .82);
        surprise += (mood - surprise) * (1 - Math.Exp(-dt * (mood > surprise ? 19 : 6)));
        double blink = Math.Max(Blink(age < 2.4 ? age - 1.14 : (age - 2.4) % 3.18 - 1.14),
            Blink(age - lastTurn - .075));
        Expression = new(
            Math.Tanh(velocity.X / 270) * (FacingLeft ? -1 : 1),
            Math.Tanh(velocity.Y / 380),
            1 - blink,
            surprise, (1 - surprise) * (1 - Math.Exp(-age * 3)));

        // In WPF, a positive rotation swings pixels below the grip left.
        // The body trails the drag and overshoots a little when it changes direction.
        double target = 12 * Math.Tanh(velocity.X / 760);
        int steps = Math.Max(1, (int)Math.Ceiling(dt * 120));
        double step = dt / steps;
        for (int n = 0; n < steps; n++)
        {
            angularSpeed += ((target - angle) * 145 - angularSpeed * 17) * step;
            angle += angularSpeed * step;
        }
        double rise = 1 - Math.Exp(-age * 10);
        Legs = new Vector(-angle * .64, rise * (3.7 + 2.8 * Math.Tanh(Math.Abs(velocity.Y) / 510)));
    }

    public Matrix Transform(Matrix initial, Point pivot)
    {
        const double hoverPeriod = 2.45;
        double hover = 1.65 * Math.Sin(age * Math.Tau / hoverPeriod) * (1 - Math.Exp(-age * 8));
        double turning = Math.Max(turnIntent / TurnDelay, Math.Exp(-(age - lastTurn) * 12));
        initial.ScaleAt(1 - .09 * turning, 1 + .025 * turning, pivot.X, pivot.Y);
        initial.RotateAt(angle + hover, pivot.X, pivot.Y);
        return initial;
    }

    public Point DisplayGrip(Point sourceGrip) =>
        FacingLeft ? new Point(1 - sourceGrip.X, sourceGrip.Y) : sourceGrip;

    private static double Blink(double time)
    {
        if (time is < 0 or > .18)
            return 0;
        double phase = Math.Min(time / .055, (.18 - time) / .099);
        phase = Math.Clamp(phase, 0, 1);
        return phase * phase * (3 - 2 * phase);
    }
}
