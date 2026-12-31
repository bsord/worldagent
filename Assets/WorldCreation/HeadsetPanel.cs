#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace WorldCreation
{
    public sealed partial class CreationPanel
    {
        readonly PushToTalk talk=new();
        IKeySlot headsetSlot;
#if UNITY_ANDROID && !UNITY_EDITOR
        QuestDictation dictation;
        bool Listening=>dictation.Listening;
        bool Waiting=>dictation.Pending;
        string Spoken=>dictation.Text;
        string SpeechStatus=>dictation.Status;
        const string Hint="Release to apply";
        void StopVoice()=>dictation?.Cancel();
#else
        bool Listening=>agent.Recording;
        bool Waiting=>agent.Busy;
        string Spoken=>agent.Transcript;
        string SpeechStatus=>agent.Status;
        const string Hint="Release sends audio + scene to OpenAI  /  Paid";
        void StopVoice()=>agent.Cancel();
#endif
        Texture2D glass;
        readonly Image[] levels=new Image[5];
        static readonly Color32 Sea=new(125,246,215,255), Gold=new(255,204,125,255);
        bool HeadsetAgent=>immersive && agentMode && builder.Landscape;
        // Right trigger marks what the controller points at. A thin beam shows while the trigger is touched.
        LineRenderer beam;
        bool triggerWas,stickWas;
        float lastPull=-1;
        void PointWithController(LakeOverlook world,InputDevice right)
        {
            bool tracked=false,pull=false,grip=false,stick=false;
            float squeeze=0;
            Vector3 position=default;
            Quaternion rotation=default;
            bool ready=focused && right.TryGetFeatureValue(CommonUsages.isTracked,out tracked) && tracked &&
                right.TryGetFeatureValue(CommonUsages.devicePosition,out position) &&
                right.TryGetFeatureValue(CommonUsages.deviceRotation,out rotation) &&
                right.TryGetFeatureValue(CommonUsages.trigger,out squeeze) && !world.Busy && history<0;
            right.TryGetFeatureValue(CommonUsages.triggerButton,out pull);
            right.TryGetFeatureValue(CommonUsages.gripButton,out grip);
            right.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out stick);
            if(stick && !stickWas && ready) world.SketchInk=(world.SketchInk+1)%LakeOverlook.Inks.Length;
            stickWas=stick;
            bool show=ready && (squeeze>.02f || grip || holding!=null);
            if(show && !beam)
            {
                beam=new GameObject("Pointing beam").AddComponent<LineRenderer>();
                beam.material=new Material(Resources.Load<Shader>("WorldPick"));
                beam.material.color=new Color(.3f,1f,.85f,.8f);
                beam.positionCount=2;
                beam.startWidth=.006f;
                beam.endWidth=.002f;
                beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if(beam) beam.enabled=show;
            if(show)
            {
                var rig=builder.View.transform.parent;
                var origin=rig?rig.TransformPoint(position):position;
                var forward=(rig?rig.rotation*rotation:rotation)*Vector3.forward;
                beam.SetPosition(0,origin);
                beam.SetPosition(1,origin+forward*60);
                // Holding the grip paints where the beam lands.
                if(grip && holding==null) world.SketchTo(new Ray(origin,forward));
                else if(pull && !triggerWas && PlaceHeld(world,new Ray(origin,forward))) right.SendHapticImpulse(0,.5f,.05f);
                else if(pull && !triggerWas)
                {
                    // A quick second pull marks the whole thing instead of one part.
                    bool twice=Time.unscaledTime-lastPull<.45f;
                    lastPull=twice?-1:Time.unscaledTime;
                    bool marked=world.Point(new Ray(origin,forward),whole:twice)!=null;
                    right.SendHapticImpulse(0,marked?.5f:.15f,.04f);
                }
            }
            if(!grip || !show) world.EndStroke();
            if(beam && show) beam.startColor=beam.endColor=grip?(Color)LakeOverlook.Inks[world.SketchInk].Ink:Color.white;
            triggerWas=pull;
        }
        // The desktop editor shows the same pill as the headset. Typing stands in for holding B.
        bool pillTyping,deskEditing;
        string pillDraft="";
        string Keys(string headset,string desktop)=>immersive?headset:desktop;
        string result,finalCaption="";
        float captionAt;
        int history=-1;
        bool historyArmed;
        float openedAt;
        RectTransform question;
        Text questionText,questionCount;
        void BrowseHistory(LakeOverlook world)
        {
            var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if(shelfOpen) { history=-1; historyArmed=false; return; }
            if(!focused || !Application.isFocused || talk.Active || world.Busy || world.Conversation.Count==0 ||
                !left.TryGetFeatureValue(CommonUsages.primaryButton,out bool older) ||
                !left.TryGetFeatureValue(CommonUsages.secondaryButton,out bool close))
            {
                history=-1;
                historyArmed=false;
                return;
            }
            if(historyArmed && (older || close))
            {
                history=close || history+1>=world.Conversation.Count ? -1 : history+1;
                openedAt=Time.unscaledTime;
            }
            historyArmed=!older && !close;
        }
        void ClearCaption()
        {
            finalCaption="";
            if(feedback)feedback.text="";
        }
        float until, began;
        bool focused=true;

        void BuildHeadset()
        {
            shelfHost=panel;
            shelfPanel=null;
            shelfOpen=false;
            holding=null;
#if UNITY_ANDROID && !UNITY_EDITOR
            headsetSlot=new AndroidKeySlot();
            dictation=new QuestDictation();
#else
            headsetSlot=new WindowsKeySlot();
            agent.UseSpeech(new HeadsetTranscriber(headsetSlot));
#endif
            panel.sizeDelta=new Vector2(VoiceGlass.Width,VoiceGlass.Height);
            panel.GetComponent<Image>().enabled=false;
            var face=Rect("Lantern Sound",panel,0,0,VoiceGlass.Width,VoiceGlass.Height).gameObject.AddComponent<RawImage>();
            glass=new Texture2D(VoiceGlass.Width,VoiceGlass.Height,TextureFormat.RGBA32,false);
            glass.LoadRawTextureData(VoiceGlass.Paint());
            glass.Apply(false,true);
            face.texture=glass;
            face.raycastTarget=false;
            question=Rect("Conversation",panel,0,156,VoiceGlass.Width,VoiceGlass.Height);
            var bubble=question.gameObject.AddComponent<RawImage>();
            bubble.texture=glass;
            bubble.raycastTarget=false;
            questionCount=Label(question,"",44,40,496,19,Sea,true);
            questionText=Label(question,"",44,-12,496,25,Color.white);
            questionText.rectTransform.sizeDelta=new Vector2(496,82);
            questionCount.alignment=questionText.alignment=TextAnchor.MiddleLeft;
            Label(question,"You",-272,0,80,23,Sea,true);
            history=-1;
            historyArmed=false;
            for(int i=0;i<5;i++)
            {
                var bar=Rect("Voice",panel,-272+(i-2)*12,0,6,16);
                levels[i]=bar.gameObject.AddComponent<Image>();
                levels[i].raycastTarget=false;
            }
            context=Label(panel,"",44,41,494,19,Sea,true);
            feedback=Label(panel,"",44,2,494,32,Color.white,true);
            entry=Label(panel,"",44,-39,500,21,new Color32(210,229,242,255));
            foreach(var line in new[]{context,feedback,entry})
                line.alignment=TextAnchor.MiddleLeft;
            RefreshHeadset();
        }

        void ShowResult(string text)
        {
            result=text;
            until=Time.unscaledTime+Mathf.Max(6,3*Mathf.Ceil((text?.Length??0)/66f));
        }

        void ReleaseVoice()
        {
            if(talk.Active && agent)
            {
                if(talk.Editing && builder && builder.Landscape) builder.Landscape.Cancel();
                StopVoice();
            }
            talk.Reset();
            ClearCaption();
#if UNITY_ANDROID && !UNITY_EDITOR
            dictation?.Dispose();
            dictation=null;
#endif
            if(glass) Destroy(glass);
        }

        void OnApplicationPause(bool paused)
        {
            focused=!paused;
            if(paused)ClearCaption();
            if(paused && !talk.Editing && talk.Active)
            {
                talk.Reset();
                StopVoice();
            }
        }

        void PollRecordShortcut()
        {
            var world=builder.Landscape;
            BrowseHistory(world);
            var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if(immersive) PollShelf(world);
            PointWithController(world,right);
            bool held=false, cancel=false;
            bool connected=focused && Application.isFocused && XRSettings.isDeviceActive &&
                right.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked) && tracked &&
                right.TryGetFeatureValue(CommonUsages.secondaryButton,out held) &&
                right.TryGetFeatureValue(CommonUsages.primaryButton,out cancel);
#if UNITY_ANDROID && !UNITY_EDITOR
            dictation.Poll();
#endif
            bool wasActive=talk.Active, wasEditing=talk.Editing;
            bool confirmed=talk.CancelPressed(connected && cancel,Time.unscaledDeltaTime);
            var step=talk.Tick(connected,held,confirmed,!world.Busy && world.Count>0 &&
                !agent.Busy && agent.LocalPort==0 && !Listening,
                Listening,Waiting,!string.IsNullOrWhiteSpace(Spoken),
                world.AgentEditing,world.Reviewing,world.PartialPreview,world.CanKeep);
            switch(step)
            {
                case PushToTalk.Step.Record:
                    history=-1;
                    until=0;
                    ClearCaption();
#if UNITY_ANDROID && !UNITY_EDITOR
                    dictation.Begin();
#else
                    agent.SetDraft("");
                    agent.ToggleCapture();
#endif
                    began=Time.unscaledTime;
                    break;
                case PushToTalk.Step.FinishSpeech:
#if UNITY_ANDROID && !UNITY_EDITOR
                    dictation.Finish();
#else
                    agent.ToggleCapture();
                    if(agent.HasClip) agent.UploadClip();
#endif
                    break;
                case PushToTalk.Step.Edit:
                    finalCaption=Spoken;
                    captionAt=Time.unscaledTime;
                    if(!world.StartActions(Spoken,new QuestOpenAI(headsetSlot,agent:true),preserveValidParts:true))
                    {
                        talk.Reset();
                        ShowResult(world.FinishNotice??"Could not start edit");
                    }
#if UNITY_ANDROID && !UNITY_EDITOR
                    dictation.Cancel();
#else
                    agent.SetDraft("");
#endif
                    break;
                case PushToTalk.Step.Apply:
                    world.KeepActions();
                    ShowResult(world.LatestAnswer);
                    break;
                case PushToTalk.Step.Cancel:
                    ClearCaption();
                    if(wasEditing) world.Cancel();
                    StopVoice();
                    ShowResult("Cancelled");
                    break;
                default:
                    if(wasActive && !talk.Active)
                        ShowResult(wasEditing?world.LatestAnswer:SpeechStatus);
                    else if(connected && cancel && agent.AwaitingMic) StopVoice();
                    break;
            }
        }

        void RefreshHeadset()
        {
            var world=builder.Landscape;
            bool listening=Listening;
            bool working=world.Busy || Waiting;
            var ink=world.Reviewing ? Gold : Sea;
            float time=Time.unscaledTime;
            float age=time-captionAt;
            if(finalCaption.Length>0 && age>Mathf.Max(8,3*Mathf.Ceil(finalCaption.Length/66f)))ClearCaption();
            string preview="";
#if UNITY_ANDROID && !UNITY_EDITOR
            if(listening || Waiting)preview=PushToTalk.Caption(dictation.Caption,-1);
#endif
            string title="";
            string main=Keys("Hold B to speak","Press Enter to type");
            string sub=Keys(Hint,"Describe a change, then press Enter");
            bool browsing=history>=0 && history<world.Conversation.Count;
            question.gameObject.SetActive(browsing);
            if(browsing)
            {
                float elapsed=time-openedAt;
                var turn=world.Conversation.At(history);
                questionCount.text=history==0?"Most recent":history==1?"Previous turn":history+" turns ago";
                questionText.text=PushToTalk.Caption(turn.User,elapsed%(3*Mathf.Max(1,Mathf.Ceil(turn.User.Length/66f))));
                int pages=Mathf.Max(1,Mathf.CeilToInt(turn.Answer.Length/66f));
                int pageIndex=(int)(elapsed/3)%(pages+turn.Labels.Length);
                int action=pageIndex-pages;
                title=action<0?"Agent   ·   "+turn.Outcome:"Action "+(action+1)+" of "+turn.Labels.Length;
                main=action<0?PushToTalk.Caption(turn.Answer,pageIndex*3):turn.Labels[action];
                sub=history+1<world.Conversation.Count?Keys("X for older   ·   Y to close","Tab for older   ·   Esc to close"):Keys("Y to close","Esc to close");
            }
            else if(world.LoadingSound)
            {
                main="Preparing your world";
                sub="Look around as it takes shape";
            }
            else if(world.Count==0) { main="World unavailable";sub="Try reopening the app"; }
            else if(pillTyping)
            {
                title="Your request";
                main=PushToTalk.Caption(pillDraft+(time%1<.5f?"_":" "),-1);
                sub="Enter to send   ·   Esc to cancel";
            }
            else if(world.Reviewing && (world.PartialPreview || !world.CanKeep))
            {
                title="Some changes couldn’t finish";
                main=world.CanKeep?"Keep what’s ready?":"Couldn’t finish this edit";
                sub=world.CanKeep?Keys("B to keep   ·   Hold A to undo","Enter to keep   ·   Esc to undo"):Keys("Hold A to dismiss","Esc to dismiss");
            }
            else if((talk.Editing || deskEditing) && world.AgentEditing)
            {
                title=world.WaitingForImages?"Creating artwork":world.LatestAction.Length>0?"Preview   ·   "+world.LatestAction:"Thinking";
                main=finalCaption.Length>0?PushToTalk.Caption(finalCaption,age):"Working on your request";
                sub=Keys("Hold A to cancel","Esc to cancel");
            }
            else if(immersive && (listening || Waiting))
            {
                title=Waiting?"Finishing up":SpeechStatus=="Starting microphone"?"Getting ready":
                    SpeechStatus=="Release B to apply"?"Heard you":"Listening";
                main=preview.Length>0?preview:Waiting?"One moment":SpeechStatus=="Starting microphone"?"Keep holding B":
                    "What would you like to change?";
                sub=Waiting?"A to cancel":"Release to apply   ·   A to cancel";
                if(listening && time-began>=8) sub=Mathf.CeilToInt(Mathf.Max(0,12-time+began))+" s left   ·   Release to apply";
            }
            else if(immersive && agent.AwaitingMic)
            {
                main=agent.Status;
                sub="Hold B to confirm mic and speak    /    A Cancel";
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            else if(!dictation.Ready) { main=dictation.Status;sub=""; }
#endif
            else if(time<until)
            {
                bool response=world.Conversation.Count>0 && result==world.LatestAnswer;
                title=response?"Agent":"";
                main=response?PushToTalk.Caption(result,time-until+Mathf.Max(6,3*Mathf.Ceil(result.Length/66f))):result;
                sub=Keys("Hold B to reply","Enter to reply")+(world.Conversation.Count>0?Keys("   ·   X for history","   ·   Tab for history"):"");
            }
            else if(world.Conversation.Count>0) sub=Keys(Hint+"   ·   X for history","Describe a change, then press Enter   ·   Tab for history");
            if((world.Pointing.Count>0 || world.SketchCount>0) && !world.Busy && !browsing)
            {
                string drawn=world.SketchCount==0?"":"Sketch of "+world.SketchCount+(world.SketchCount==1?" stroke":" strokes")+" in "+LakeOverlook.Inks[world.SketchInk].Name;
                string marked=world.Pointing.Count==0?"":"Pointing at "+world.PointingLabel;
                title=PushToTalk.Caption(drawn+(drawn!="" && marked!=""?"   ·   ":"")+marked,0);
                if(!pillTyping && !listening && !Waiting) sub=Keys("Hold B and say what it should become   ·   Stick click changes ink","Enter to say what it should become   ·   1-9 ink   ·   Esc to clear");
            }
            else if(!world.Busy && !browsing && !pillTyping && !listening && !Waiting && !world.Reviewing && world.Count>0 && !world.LoadingSound && world.Conversation.Count==0)
                sub=Keys(Hint+"   ·   Trigger points   ·   Grip sketches   ·   Left stick click for library","Click to point, double click for the whole thing   ·   Shift+drag to sketch   ·   L for library");
            if(holding!=null && !world.Busy)
            {
                title="Library";
                main="Placing "+holdingName;
                sub=Keys("Aim and pull the right trigger where it should go   ·   Left stick click to cancel","Click where it should go   ·   Esc to cancel");
            }
            else if(shelfOpen && !world.Busy)
            {
                title="Library";
                main="Choose something to place";
                sub=Keys("Left stick to choose   ·   Left trigger to take","Arrows to choose   ·   Enter to take   ·   L to close");
            }
            if(talk.Confirming){main=world.Reviewing?"Undo changes?":"Cancel this change?";sub="Keep holding A to confirm";}
            feedback.rectTransform.anchoredPosition=new Vector2(44,title==""?14:2);
            feedback.rectTransform.sizeDelta=new Vector2(494,title==""?69:60);
            feedback.resizeTextMaxSize=main!=null && main.Length>36?24:32;
            context.text=title;
            context.color=ink;
            feedback.text=main;
            entry.text=sub;
            for(int i=0;i<5;i++)
            {
                float h=46-16*Mathf.Abs(i-2);
                if(listening || working || pillTyping) h=11+(.55f+.45f*Mathf.Sin(time*(listening?9:4)+i*1.35f))*h;
                levels[i].color=ink;
                levels[i].rectTransform.sizeDelta=new Vector2(6,h);
            }
        }
    }
}
#endif
