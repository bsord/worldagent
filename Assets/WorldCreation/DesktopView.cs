#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace WorldCreation
{
    public sealed partial class CreationPanel
    {
        Camera inspection;
        readonly DesktopMotion motion=new DesktopMotion();
        float pitch,yaw;
        Text viewButton,navGuide;
        AudioListener mutedEars;
        bool StartedTyping=>pillTyping || requestBox.isFocused || (EventSystem.current &&
            EventSystem.current.currentSelectedGameObject==requestBox.gameObject);

        void OpenView()
        {
            if(inspection) return;
            var source=builder.View;
            inspection=new GameObject("Desktop explorer").AddComponent<Camera>();
            inspection.enabled=false;
            inspection.transform.SetParent(transform,false);
            inspection.CopyFrom(source);
            inspection.stereoTargetEye=StereoTargetEyeMask.None;
            inspection.targetTexture=null;
            inspection.depth=source.depth+10;
            inspection.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            var angles=source.transform.eulerAngles;
            yaw=angles.y;
            pitch=Mathf.DeltaAngle(0,angles.x);
            inspection.enabled=true;
            // Hear positional sounds from wherever the desktop camera flies.
            mutedEars=FindAnyObjectByType<AudioListener>();
            if(mutedEars) mutedEars.enabled=false;
            inspection.gameObject.AddComponent<AudioListener>();
        }

        void ToggleView()
        {
            if(inspection && inspection.orthographic) { CloseView();return; }
            if(!DesktopAgent || InVR || !builder.View) return;
            var target=builder.Landscape.transform.Find("Lantern Sound/boathouse/house");
            if(!target) return;
            motion.Stop();
            OpenView();
            inspection.orthographic=true;
            inspection.orthographicSize=5.9f;
            inspection.transform.SetPositionAndRotation(target.position+new Vector3(0,15,1.5f),Quaternion.Euler(90,180,0));
            viewButton.text="Return to dock";
        }

        void CloseView()
        {
            motion.Stop();
            if(viewButton) viewButton.text="Inspect island";
            if(!inspection) return;
            inspection.enabled=false;
            Destroy(inspection.GetComponent<AudioListener>());
            if(mutedEars) mutedEars.enabled=true;
            mutedEars=null;
            Destroy(inspection.gameObject);
            inspection=null;
        }

        void OnApplicationFocus(bool focused) { if(!focused) motion.Stop(); }

        bool OverControls(Vector2 p)
        {
            bool Over(RectTransform rt)=>rt && rt.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(rt,p);
            return Over(panel) || Over(guide.rectTransform) || Over((RectTransform)viewButton.transform.parent) ||
                   Over((RectTransform)extraTools.transform);
        }

        void NavigateDesktop()
        {
            var mouse=Mouse.current;
            var k=keyboard;
            if(!DesktopAgent || InVR || !builder.View || !Application.isFocused || StartedTyping ||
                extraTools.activeSelf || (launch && launch.blocksRaycasts) ||
                (k!=null && (k.ctrlKey.isPressed || k.altKey.isPressed || k.leftMetaKey.isPressed || k.rightMetaKey.isPressed)))
            { motion.Stop();return; }
            bool top=inspection && inspection.orthographic;
            var f=new DesktopMotion.Input {allowed=true,dt=Time.unscaledDeltaTime,top=top};
            if(k!=null)
            {
                f.home=k.homeKey.wasPressedThisFrame;
                f.fast=k.shiftKey.isPressed;
                f.strafe=(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0);
                f.forward=(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0);
                f.lift=(k.eKey.isPressed?1:0)-(k.qKey.isPressed?1:0);
            }
            if(mouse!=null)
            {
                var p=mouse.position.ReadValue();
                f.overUI=OverControls(p) || p.x<0 || p.y<0 || p.x>=Screen.width || p.y>=Screen.height ||
                    mouse.leftButton.isPressed;
                f.rightDown=mouse.rightButton.wasPressedThisFrame;
                f.middleDown=mouse.middleButton.wasPressedThisFrame;
                f.rightHeld=mouse.rightButton.isPressed;
                f.middleHeld=mouse.middleButton.isPressed;
                var delta=mouse.delta.ReadValue();
                f.dx=delta.x; f.dy=delta.y;
                float wheel=mouse.scroll.ReadValue().y;
                f.wheel=Mathf.Abs(wheel)>10?wheel/120:wheel;
            }
            var m=motion.Read(f);
            if(m.reset) { CloseView();return; }
            if(!m.Changed) return;
            OpenView();
            var t=inspection.transform;
            if(!top)
            {
                yaw=Mathf.Repeat(yaw+m.yaw,360);
                pitch=Mathf.Clamp(pitch+m.pitch,-87,87);
                t.rotation=Quaternion.Euler(pitch,yaw,0);
            }
            float scale=2*(top?inspection.orthographicSize:5f)/Mathf.Max(1,inspection.pixelHeight);
            var shift=t.right*(m.x+m.panX*scale)+t.up*(m.panY*scale);
            if(top)
            {
                shift+=t.up*m.z;
                inspection.orthographicSize=Mathf.Clamp(inspection.orthographicSize*Mathf.Exp(-.16f*m.zoom-.25f*m.y),.25f,512f);
            }
            else shift+=Vector3.up*m.y+t.forward*(m.z+m.zoom*(f.fast?4:1));
            t.position+=shift;
        }
    }
}
#endif
