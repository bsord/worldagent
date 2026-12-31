#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR) || QUEST_PROBE
using System;

namespace WorldCreation
{
    internal static class DesktopSubmission
    {
        internal static bool CanSend(bool running,int worldItems,string prompt) =>
            !running && worldItems>0 && !string.IsNullOrWhiteSpace(prompt);
    }

    // Input decisions are independent of cameras and safe to exercise without Unity.
    internal sealed class DesktopMotion
    {
        internal enum Drag { None, Look, Pan }
        internal Drag Active {get; private set;}
        internal struct Input
        {
            internal bool allowed,overUI,rightDown,middleDown,rightHeld,middleHeld,top,fast,home;
            internal float dx,dy,wheel,strafe,forward,lift,dt;
        }
        internal struct Motion
        {
            internal bool reset;
            internal float yaw,pitch,panX,panY,x,y,z,zoom;
            internal bool Changed=>yaw!=0||pitch!=0||panX!=0||panY!=0||x!=0||y!=0||z!=0||zoom!=0;
        }
        internal void Stop()=>Active=Drag.None;
        internal Motion Read(Input f)
        {
            Motion m=default;
            if(!f.allowed || f.home)
            {
                Stop();
                m.reset=f.allowed && f.home;
                return m;
            }
            if(!f.rightHeld && !f.middleHeld) Stop();
            if(f.overUI)
            {
                // Hover blocks mouse navigation. Keyboard movement already
                // requires a focused Game view with no text field selected.
                Stop();
                f.rightDown=f.middleDown=false;
                f.wheel=0;
            }
            if(f.rightDown || f.middleDown)
                Active=f.middleDown || f.top ? Drag.Pan : Drag.Look;
            if(Active==Drag.Look && !f.rightHeld) Stop();
            if(Active==Drag.Pan && !(f.middleHeld || (f.top && f.rightHeld))) Stop();
            // Ignore pre-click motion accumulated earlier in the same frame.
            if(!f.rightDown && !f.middleDown)
            {
                if(Active==Drag.Look) { m.yaw=f.dx*.14f; m.pitch=-f.dy*.14f; }
                if(Active==Drag.Pan) { m.panX=-f.dx; m.panY=-f.dy; }
            }
            float distance=Math.Min(.08f,Math.Max(0,f.dt))*(f.fast?15f:4f);
            float length=(float)Math.Sqrt(f.strafe*f.strafe+f.forward*f.forward+f.lift*f.lift);
            float unit=distance/Math.Max(1,length);
            m.x=f.strafe*unit;
            m.y=f.lift*unit;
            m.z=f.forward*unit;
            m.zoom=Math.Max(-3,Math.Min(3,f.wheel));
            return m;
        }
    }
}
#endif
