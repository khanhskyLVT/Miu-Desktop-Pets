using System;
using System.Windows;
using static System.Math;

namespace MiuDesktop;

// A contact is either a released click or a deliberate stroke. Distance is
// measured on the 384x416 art so pet size and monitor DPI don't change the feel.
internal sealed class GemmaTouch
{
    const int ClickThreshold=8;
    const double RubSeconds=5, MovementGap=.65, TurnGap=1.6, Gap=.9, Release=2.35;
    double last=double.NegativeInfinity, start, peak=double.NegativeInfinity;
    double initial, initialPeak, side, carry;
    int clicks;
    double lastClick=double.NegativeInfinity;
    Point anchor, firstEnd, motionSample;
    Vector direction;
    double lastMovement, rubStart, lastStroke;
    bool reversed;

    public bool Holding { get; private set; }

    static Point OnArt(Point fraction) =>
        new(fraction.X*GeminiIdleRig.Width,fraction.Y*GeminiIdleRig.Height);

    void StartPath(Point p,double now)
    {
        anchor=firstEnd=motionSample=p;
        direction=default;
        lastMovement=now;
        rubStart=double.NaN;
        lastStroke=double.NegativeInfinity;
        reversed=false;
    }

    // Called only after a right-button press inside the initial hit area.
    public void BeginRub(Point fraction,double now)
    {
        Holding=true;
        StartPath(OnArt(fraction),now);
    }

    public void Leave()=>Holding=false;

    public void Reset()
    {
        Leave();
        last=peak=lastClick=double.NegativeInfinity;
        clicks=0;
    }

    public bool Active(double now)=>now>=last && now-last<Release;

    public void Click(double now,double x)
    {
        Leave();
        if(now-lastClick<.065)return;
        clicks=now-lastClick>Gap?1:Min(ClickThreshold,clicks+1);
        lastClick=now;
        React(now,x,clicks==ClickThreshold);
    }

    // Mouse movement drives the clock. Holding still, hovering, or leaving
    // and re-entering after a long pause cannot advance it. Allow short
    // excursions at either end of a sweep while the window owns capture.
    public bool Stroke(Point fraction,double now,bool inside=true)
    {
        if(!Holding || !inside)return false;
        var p=OnArt(fraction);
        if(now<lastMovement || now-lastMovement>MovementGap ||
           (!double.IsNaN(rubStart) && now-Max(lastStroke,rubStart)>TurnGap))
        {
            StartPath(p,now);
            return false;
        }
        // A press can be at the midpoint. Measure the first sweep between
        // extrema too, even if neither half reaches the threshold on its own.
        Vector travel=p-anchor;
        if(direction.LengthSquared==0)
        {
            var across=p-firstEnd;
            if(across.LengthSquared>travel.LengthSquared)travel=across;
            else if(travel.LengthSquared>(firstEnd-anchor).LengthSquared)firstEnd=p;
        }
        else if(Vector.Multiply(travel,direction)>0)
        {
            anchor=p;
            travel=default;
        }
        if((p-motionSample).LengthSquared<4)return false;
        motionSample=p;
        lastMovement=now;
        if(double.IsNaN(rubStart))rubStart=now;

        // Follow the furthest point reached along the last stroke. Count only
        // a deliberate return path. Impulse rate limiting is independent of
        // the five-second reaction, so fast or short sweeps don't lose time.
        bool pulse=false;
        if(travel.LengthSquared>=36)
        {
            reversed|=direction.LengthSquared>0;
            direction=travel/travel.Length;
            anchor=p;
            lastStroke=now;
            pulse=true;
        }
        if(direction.LengthSquared>0)
            React(now,fraction.X,reversed && now-rubStart>RubSeconds);
        return pulse;
    }

    void React(double now,double x,bool strong)
    {
        var previous=Sample(now);
        if(now-last>Gap)
        {
            start=now;
            initial=previous.Blush;
            carry=previous.Peak;
            peak=double.NegativeInfinity;
            side=x<.5?1:-1;
        }
        if(strong && double.IsNegativeInfinity(peak))
        {
            peak=now;
            initialPeak=previous.Peak;
        }
        last=now;
    }

    static double Ease(double t)
    {
        t=Clamp(t,0,1);
        return t*t*(3-2*t);
    }

    public GemmaExpression Sample(double now)
    {
        if(!Active(now))return default;
        double age=now-start, quiet=now-last;
        double blush=(initial+(1-initial)*Ease(age/.22))*Ease((Release-quiet)/.84);
        double high=double.IsNegativeInfinity(peak)?carry*Ease(1-age/.34):
            (initialPeak+(1-initialPeak)*Ease((now-peak)/.29))*Ease((1.93-quiet)/.66);
        return new(blush,high,side,now-start);
    }
}

internal readonly record struct GemmaExpression(double Blush,double Peak,double Side,double Age)
{
    internal bool Visible=>Blush>0 || Peak>0;
    internal Vector Head(Vector baseTurn)
    {
        double shy=Blush*(1-Peak);
        return baseTurn*(1-.78*Blush)+
            new Vector(Side*(.47*shy+.17*Peak)+.055*Blush*Sin(Age*4.7),
                .49*shy-.57*Peak+.056*Blush*Sin(Age*5.5));
    }

    internal Vector Eyes(Vector gaze)=>gaze*(1-Blush)+
        new Vector(Side*.83*(1-Peak),.86-2.72*Peak)*Blush;
    internal double Open(double blink)=>blink*(1-.18*Blush+.15*Peak);
}
