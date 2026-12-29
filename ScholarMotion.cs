using System;
using System.Windows;

namespace MiuDesktop;

// The eyes lead the head. A pair of damped joints per strand transfers
// shoulder acceleration into the tips without moving the hem or the shoes.
internal readonly record struct ScholarPose(Vector Gaze, Vector Head, double Open, double Breath,
    double HairRoot, double HairTip, double BowRoot, double BowTip, double Lift);

internal sealed class ScholarMotion
{
    private readonly Random random;
    private double last = double.NegativeInfinity, start, blink, phase;
    private Vector gaze, head, velocity;
    private Joint hair, ends, bow, loops, lift;
    private bool quickBlink;

    private struct Joint
    {
        internal double Position;
        private double speed;
        internal void Step(double goal, double omega, double damping, double dt)
        {
            speed += ((goal - Position) * omega * omega - 2 * damping * omega * speed) * dt;
            Position += speed * dt;
        }
    }

    public ScholarMotion(Random? random = null) => this.random = random ?? Random.Shared;
    public void Suspend() => last = double.NegativeInfinity;

    private static double Smooth(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2*x); }

    public ScholarPose Sample(double now, Vector target)
    {
        if (now - last > .3 || now < last)
        {
            start = last = now;
            gaze = head = velocity = default;
            hair = ends = bow = loops = lift = default;
            quickBlink = false;
            blink = now + 1.25 + random.NextDouble() * .88;
            phase = random.NextDouble() * Math.Tau;
        }
        double delta = Math.Min(.1, now - last);
        last = now;
        target = new Vector(Math.Clamp(target.X, -1, 1), Math.Clamp(target.Y, -1, 1));
        double t = now - start;
        double amount = Smooth(t / .55);
        double air = Math.Sin(t * 1.54 - .14 * Math.Sin(t * 1.54)) * amount;
        double draft = Math.Sin(t * 1.83 + phase) * amount;
        double sway = Math.Sin(t * 1.27 + phase + .65) * amount;
        int steps = Math.Max(1, (int)Math.Ceiling(delta * 120));
        double dt = delta / steps;
        for (int i=0; i<steps; i++)
        {
            gaze += (target - gaze) * (1 - Math.Exp(-26 * dt));
            velocity += ((gaze - head) * 112 - velocity * 19) * dt;
            head += velocity * dt;
            hair.Step(draft * 1.7 + head.X * 2.4 - velocity.X * .52, 10, .7, dt);
            ends.Step(hair.Position * 1.45 + sway * 1.5, 7.2, .62, dt);
            bow.Step(sway * 2.9 - velocity.X * .66 + head.X * 2.1, 7, .63, dt);
            loops.Step(bow.Position * 1.37 + draft * 1.9, 5.6, .61, dt);
            lift.Step(air * 2.2 - velocity.Y * .55, 7.8, .69, dt);
        }
        double age = now - blink;
        if (age > .217)
        {
            quickBlink = !quickBlink && random.NextDouble() < .115;
            blink = now + (quickBlink ? .105 : 2.15 + random.NextDouble() * 2.4);
        }
        double open = age < 0 ? 1 : age < .066 ? 1-Smooth(age/.066) : Smooth((age-.106)/.111);
        return new(gaze, head, open, air, hair.Position, ends.Position, bow.Position, loops.Position, lift.Position);
    }
}
