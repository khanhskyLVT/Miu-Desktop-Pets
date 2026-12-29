using System;
using System.Windows;
using static System.Math;

namespace MiuDesktop;

// Secondary motion in the character's own coordinate system. Positive Y is
// down. The two sides share tension, but not their position or velocity.
internal sealed partial class GemmaMotion
{
    Spring left, right, leftTrailing, rightTrailing, sway;
    double pendingLift, pendingRoll, pendingSway;
    double contactTime=double.NaN;
    Vector cursor, cursorSpeed;

    internal Vector Displacement=>new(Saturate(sway.Offset,4.5),Saturate((left.Offset+right.Offset)*.5,7.8));
    internal double Follow=>Saturate((leftTrailing.Offset+rightTrailing.Offset)*.5,7.8);
    internal double Roll=>Saturate((right.Offset-left.Offset)*.5,2.85);
    internal double Twist=>Saturate((rightTrailing.Offset-leftTrailing.Offset)*.5,2.85);

    void ResetResponse()
    {
        left=right=leftTrailing=rightTrailing=sway=default;
        pendingLift=pendingRoll=pendingSway=0;
        contactTime=double.NaN;
        cursorSpeed=cursor=default;
    }
    void MirrorResponse()
    {
        (left,right)=(right,left);
        (leftTrailing,rightTrailing)=(rightTrailing,leftTrailing);
        sway.Offset=-sway.Offset;
        sway.Speed=-sway.Speed;
        pendingRoll=-pendingRoll;
        pendingSway=-pendingSway;
        cursor.X=-cursor.X;
        cursorSpeed.X=-cursorSpeed.X;
    }

    // Continuous pointer samples drive pressure and tangential movement.
    // Gesture thresholds used by the face never gate a physics update.
    internal void TraceContact(Point point,double now,bool inside)
    {
        if(!inside || !canTap || zone.Width<=0 || zone.Height<=0){
            contactTime=double.NaN;
            cursorSpeed=default;
            return;
        }
        var next=new Vector(Clamp((point.X*W-zone.X)/zone.Width,-1,1),
                            Clamp((point.Y*H-zone.Y)/zone.Height,-1,1));
        double dt=now-contactTime;
        if(!(dt>=0 && dt<.18))cursorSpeed=default;
        else if(dt<.001)return;
        else{
            var v=(next-cursor)/dt;
            v.X=Saturate(v.X,8);
            v.Y=Saturate(v.Y,7);
            cursorSpeed+=(v-cursorSpeed)*(1-Exp(-dt/.039));
        }
        contactTime=now;
        cursor=next;
    }

    void Integrate(double h,double now,double drive,double balance,Vector change,Vector relative,bool stride)
    {
        // Spread impulses over time rather than assigning a new pose. This
        // also keeps momentum when another click arrives during a rebound.
        double pressure=1-Exp(-h/.031);
        double vertical=pendingLift*pressure-change.Y*.218-relative.Y*(stride?.36:.19);
        double differential=pendingRoll*pressure-change.X*.047-relative.X*.067;
        double lateral=pendingSway*pressure-change.X*.114-relative.X*.125;
        pendingLift*=1-pressure;
        pendingRoll*=1-pressure;
        pendingSway*=1-pressure;

        // If the pointer stops, tangential force fades even without a mouse-up.
        double active=double.IsNaN(contactTime)?0:Exp(-Max(0,now-contactTime-.026)/.054);
        double friction=active*Saturate(cursorSpeed.X*.84,3.15);
        double press=active*(.78+.72*cursor.Y+Saturate(cursorSpeed.Y*.72,2.6));
        double bias=Clamp(1.65*cursor.X,-1,1);
        double rest=drive+press;
        double tilt=balance+.79*bias*press+.4*friction;

        left.Kick(vertical-differential,262);
        right.Kick(vertical+differential,262);
        sway.Kick(lateral,105);
        double a=left.Offset,b=right.Offset;
        // Spring and dashpot across the center. Evaluate both forces at
        // the same instant so the solver has no preferred side.
        double bridge=.18*(b-a)+.012*(right.Speed-left.Speed);
        double strength=Min(1,(Abs(left.Speed)+Abs(right.Speed))*.003);
        double hz=2.06+.13*strength, damping=4.88+1.18*strength;
        left.Step(h,rest-tilt+bridge,hz,damping);
        right.Step(h,rest+tilt-bridge,hz,damping);
        leftTrailing.Step(h,(a+left.Offset)*.5,3.85,18.1);
        rightTrailing.Step(h,(b+right.Offset)*.5,3.85,18.1);
        sway.Step(h,.56*balance+friction-.13*(right.Offset-left.Offset),2.14,6.85);
    }
}
