#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using UnityEngine;
using UnityEngine.UI;

namespace WorldCreation
{
    // The desktop editor presents the Quest interface. The only difference is input:
    // Enter opens typing, Enter sends, Esc cancels, Tab browses the conversation.
    public sealed partial class CreationPanel
    {
        RectTransform pill;

        void BuildDesktopPill(Transform canvas)
        {
            var legacy=panel;
            pill=Rect("World agent pill",canvas,0,0,VoiceGlass.Width,VoiceGlass.Height);
            pill.anchorMin=pill.anchorMax=new Vector2(.5f,0);
            pill.anchoredPosition=new Vector2(0,150);
            pill.localScale=Vector3.one*1.25f;
            pill.gameObject.AddComponent<Image>().raycastTarget=false;
            pillTyping=deskEditing=false;
            pillDraft="";
            panel=pill;
            BuildHeadset();
            panel=legacy;
            // The earlier text panel stays built for its shortcuts and camera controls but is not shown.
            legacy.gameObject.SetActive(false);
            viewButton.transform.parent.gameObject.SetActive(false);
            guide.gameObject.SetActive(false);
            navGuide.gameObject.SetActive(false);
        }

        void TypePill(char ch)
        {
            if(!pillTyping) return;
            if(ch=='\b') { if(pillDraft.Length>0) pillDraft=pillDraft.Substring(0,pillDraft.Length-1); }
            else if(!char.IsControl(ch) && pillDraft.Length<600) pillDraft+=ch;
        }

        void TickDesktopPill()
        {
            if(!pill) return;
            var world=builder.Landscape;
            var k=keyboard;
            bool enter=k!=null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
            bool esc=k!=null && k.escapeKey.wasPressedThisFrame;
            bool tab=k!=null && k.tabKey.wasPressedThisFrame;
            // Left click marks or unmarks what the cursor touches as context for the next request.
            var mouse=UnityEngine.InputSystem.Mouse.current;
            if(mouse!=null && mouse.leftButton.wasPressedThisFrame && !world.Busy && history<0)
            {
                var eye=inspection && inspection.enabled ? inspection : builder.View;
                if(eye) world.Point(eye.ScreenPointToRay(mouse.position.ReadValue()));
            }
            if(deskEditing)
            {
                if(world.Reviewing)
                {
                    if(world.CanKeep && (!world.PartialPreview || enter))
                    {
                        world.KeepActions();
                        deskEditing=false;
                        ShowResult(world.LatestAnswer);
                    }
                    else if(esc) { world.Cancel(); deskEditing=false; ShowResult("Cancelled"); }
                }
                else if(!world.AgentEditing) { deskEditing=false; ShowResult(world.LatestAnswer); }
                else if(esc) { world.Cancel(); deskEditing=false; ShowResult("Cancelled"); }
            }
            else if(pillTyping)
            {
                if(k!=null && k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame)
                {
                    foreach(char c in GUIUtility.systemCopyBuffer??"")
                        if(pillDraft.Length<600) pillDraft+=char.IsControl(c)?' ':c;
                }
                if(esc) { pillTyping=false; pillDraft=""; world.ClearPointing(); }
                else if(enter && pillDraft.Trim().Length>0)
                {
                    string text=pillDraft.Trim();
                    pillTyping=false;
                    pillDraft="";
                    history=-1;
                    until=0;
                    finalCaption=text;
                    captionAt=Time.unscaledTime;
                    if(world.StartActions(text,new QuestOpenAI(headsetSlot,agent:true),preserveValidParts:true)) deskEditing=true;
                    else ShowResult(world.FinishNotice??"Could not start edit");
                }
            }
            else if(history>=0)
            {
                if(esc || world.Busy) history=-1;
                else if(tab)
                {
                    history=history+1>=world.Conversation.Count?-1:history+1;
                    openedAt=Time.unscaledTime;
                }
            }
            else if(esc && world.Pointing.Count>0) world.ClearPointing();
            else if(tab && !world.Busy && world.Conversation.Count>0) { history=0; openedAt=Time.unscaledTime; }
            else if(enter && !world.Busy && world.Count>0)
            {
                pillTyping=true;
                pillDraft="";
                ClearCaption();
            }
            RefreshHeadset();
        }
    }
}
#endif
