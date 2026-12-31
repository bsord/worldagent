using System;
using WorldCreation;
using Sample=WorldCreation.DesktopMotion.Input;

static class DesktopProbe
{
    static int checks;
    static void Check(bool ok) { checks++; if(!ok) throw new Exception("Desktop check "+checks); }
    static void Main()
    {
        var motion=new DesktopMotion();
        var f=new Sample {allowed=true,dx=20,dy=10,dt=.02f,rightHeld=true,rightDown=true};
        Check(!motion.Read(f).Changed);
        f.rightDown=false;
        var drag=motion.Read(f);
        Check(drag.yaw>0 && drag.pitch<0 && drag.panX==0);
        f.overUI=true;
        f.wheel=120;
        Check(!motion.Read(f).Changed);
        f.wheel=0;
        f.overUI=false;
        Check(!motion.Read(f).Changed);
        f.overUI=true; f.rightDown=true;
        Check(!motion.Read(f).Changed);
        f.rightDown=f.overUI=false;
        Check(!motion.Read(f).Changed);
        f.rightHeld=false; f.middleDown=f.middleHeld=true;
        Check(!motion.Read(f).Changed);
        f.middleDown=false;
        var pan=motion.Read(f);
        Check(pan.panX==-20 && pan.panY==-10 && pan.yaw==0);
        f.allowed=false; f.home=true; f.forward=1; f.lift=1; f.strafe=1; f.wheel=1;
        var locked=motion.Read(f);
        Check(!locked.Changed && !locked.reset && motion.Active==DesktopMotion.Drag.None);
        f.allowed=true;
        Check(motion.Read(f).reset);
        f.home=false;
        var flight=motion.Read(f);
        Check(flight.zoom==1 && flight.x>0 && flight.y>0 && flight.z>0 && Math.Abs(Math.Sqrt(flight.x*flight.x*3)-.08)<.0001);
        f.fast=true; f.dt=5;
        Check(Math.Abs(motion.Read(f).x*Math.Sqrt(3)-1.2)<.0001);
        f=new Sample {allowed=true,top=true,rightHeld=true,rightDown=true,dx=6,dy=-8};
        motion.Read(f); f.rightDown=false;
        var overhead=motion.Read(f);
        Check(overhead.panX==-6 && overhead.panY==8 && overhead.pitch==0);
        f.rightHeld=false;
        Check(!motion.Read(f).Changed);
        Check(DesktopSubmission.CanSend(false,229,"Make the house blue"));
        Check(!DesktopSubmission.CanSend(true,229,"Keep this draft"));
        Check(!DesktopSubmission.CanSend(false,0,"Still loading"));
        Check(!DesktopSubmission.CanSend(false,229," \n\t "));
        Check(!DesktopSubmission.CanSend(false,229,null));
        Console.WriteLine(checks+" desktop motion and input gating checks passed");
    }
}
