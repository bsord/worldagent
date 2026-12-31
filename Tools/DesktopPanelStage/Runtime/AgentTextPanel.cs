#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace WorldCreation
{
    public sealed partial class CreationPanel
    {
        Text keepLabel,cancelLabel,replanLabel;
        CanvasGroup launch;
        Text launchProgress;
        void BuildLaunch(Transform canvas)
        {
            if(!builder.Landscape.LoadingSound) return;
            var cover=Rect("Lantern Sound opening",canvas,0,0,0,0);
            cover.anchorMin=Vector2.zero;
            cover.anchorMax=Vector2.one;
            launch=cover.gameObject.AddComponent<CanvasGroup>();
            var shade=cover.gameObject.AddComponent<Image>();
            shade.color=new Color32(11,31,43,255);
            var brass=new Color32(244,195,122,255);
            Rect("Horizon",cover,0,75,90,4).gameObject.AddComponent<Image>().color=brass;
            Label(cover,"Lantern Sound",0,14,840,52,Color.white,true);
            launchProgress=Label(cover,"Opening the waterfront",0,-51,840,27,brass);
        }

        void RefreshLaunch(LakeOverlook world)
        {
            if(!launch) return;
            if(!world.LoadingSound)
            {
                Destroy(launch.gameObject);
                launch=null;
                return;
            }
            // Reveal the actual construction as soon as the dock is submitted.
            // Never wait for a fake progress timer or obscure an error.
            if(world.LoadedItems==0) return;
            launch.blocksRaycasts=false;
            launch.alpha=Mathf.MoveTowards(launch.alpha,0,Time.unscaledDeltaTime*2.5f);
            launchProgress.text="Arriving at the dock";
            if(launch.alpha<=0) { Destroy(launch.gameObject); launch=null; }
        }

        InputField requestBox;
        GameObject extraTools;
        Text worldLine,characterCount,price;
        Button askButton;
        Image fieldEdge,signal,guide;
        RectTransform reviewActions;
        Sprite corners;
        Texture2D cornerPixels;
        static readonly Color32 Mint=new Color32(111,232,199,255);
        static readonly Color32 Fog=new Color32(192,211,221,255);
        static readonly Color32 Ink=new Color32(12,27,37,255);
        static readonly Color32 Amber=new Color32(255,205,134,255);
        bool DesktopAgent=>!immersive && agentMode && builder.Landscape;
        bool Running=>agent.Busy || agent.Recording || agent.AwaitingMic || agent.LocalPort!=0 || builder.Landscape.Busy;

        // A single anti-aliased nine-slice shared by the desktop panel and chips.
        void Round(Image image,Color color)
        {
            if(!corners)
            {
                cornerPixels=new Texture2D(48,48,TextureFormat.RGBA32,false);
                cornerPixels.wrapMode=TextureWrapMode.Clamp;
                for(int y=0;y<48;y++) for(int x=0;x<48;x++)
                {
                    float dx=Mathf.Max(0,Mathf.Abs(x-23.5f)-2);
                    float dy=Mathf.Max(0,Mathf.Abs(y-23.5f)-2);
                    cornerPixels.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(22-Mathf.Sqrt(dx*dx+dy*dy))));
                }
                cornerPixels.Apply(false,true);
                corners=Sprite.Create(cornerPixels,new Rect(0,0,48,48),new Vector2(.5f,.5f),100,
                    0,SpriteMeshType.FullRect,new Vector4(22,22,22,22));
            }
            image.sprite=corners;
            image.type=Image.Type.Sliced;
            image.color=color;
        }

        void OnDestroy()
        {
            if(corners) Destroy(corners);
            if(cornerPixels) Destroy(cornerPixels);
        }

        Image Chip(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var image=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();
            Round(image,color);
            image.raycastTarget=false;
            return image;
        }

        Text ActionChip(Transform parent,string title,float x,float y,float w,float h,Color color,UnityEngine.Events.UnityAction run)
        {
            var label=ButtonAt(parent,title,x,y,w,h,color,run);
            var button=label.GetComponentInParent<Button>();
            Round(button.image,Color.white);
            var colors=button.colors;
            colors.highlightedColor=Color.Lerp(color,Color.white,.24f);
            colors.pressedColor=Color.Lerp(color,Ink,.18f);
            colors.disabledColor=new Color32(112,139,150,255);
            colors.fadeDuration=.09f;
            button.colors=colors;
            label.resizeTextMaxSize=26;
            label.fontSize=26;
            return label;
        }

        void BuildTextPanel(Transform canvas)
        {
            viewButton=ActionChip(canvas,"Inspect island",0,0,230,52, Fog,ToggleView);
            var viewRect=(RectTransform)viewButton.transform.parent;
            viewRect.anchorMin=viewRect.anchorMax=new Vector2(1,1);
            viewRect.anchoredPosition=new Vector2(-145,-54);
            panel.sizeDelta=new Vector2(1192,222);
            panel.anchoredPosition=new Vector2(0,139);
            Round(panel.GetComponent<Image>(),new Color32(12,26,38,248));
            var shadow=panel.gameObject.AddComponent<Shadow>();
            shadow.effectDistance=new Vector2(0,-6);
            shadow.effectColor=new Color32(0,9,16,66);
            signal=Chip(panel,"Request state",-554,76,16,16,Mint);
            var title=Label(panel,"World Agent",-432,76,192,28,Color.white,true);
            title.alignment=TextAnchor.MiddleLeft;
            worldLine=Label(panel,"",258,76,610,22,Fog);
            worldLine.alignment=TextAnchor.MiddleRight;
            fieldEdge=Chip(panel,"Input focus",-101,1,932,92,new Color32(73,99,113,255));
            var field=Rect("World request",panel,-101,1,928,88);
            var background=field.gameObject.AddComponent<Image>();
            Round(background,new Color32(31,51,65,255));
            var ink=Color.white;
            Text FieldLabel(string value,Color color)
            {
                var t=Label(field,value,0,0,882,28,color);
                t.rectTransform.sizeDelta=new Vector2(882,70);
                t.resizeTextForBestFit=false;
                t.alignment=TextAnchor.UpperLeft;
                t.horizontalOverflow=HorizontalWrapMode.Wrap;
                t.verticalOverflow=VerticalWrapMode.Truncate;
                return t;
            }
            var placeholder=FieldLabel("Describe a change to the world…",new Color32(163,187,199,255));
            var content=FieldLabel("",ink);
            requestBox=field.gameObject.AddComponent<InputField>();
            requestBox.targetGraphic=background;
            requestBox.textComponent=content;
            requestBox.placeholder=placeholder;
            requestBox.lineType=InputField.LineType.MultiLineNewline;
            requestBox.characterLimit=600;
            requestBox.customCaretColor=true;
            requestBox.caretColor=Mint;
            requestBox.caretWidth=3;
            requestBox.selectionColor=new Color(0,.55f,.72f,.35f);
            requestBox.onValueChanged.AddListener(value=>draft=value);
            requestBox.SetTextWithoutNotify(draft);

            askButton=ActionChip(panel,"Send",476,1,182,86,Mint,AskAgent).GetComponentInParent<Button>();
            cancelLabel=ActionChip(panel,"Cancel",476,1,182,86,new Color32(255,181,163,255),CancelRequest);
            reviewActions=Rect("Review",panel,0,1,1134,88);
            keepLabel=ActionChip(reviewActions,"Keep changes",-389,0,356,78,Mint,builder.Landscape.KeepActions);
            replanLabel=ActionChip(reviewActions,"Replan - PAID",0,0,356,78,Amber,
                ()=>builder.Landscape.Replan(new QuestOpenAI(new WindowsKeySlot(),agent:true)));
            finishStatus=Label(panel,"",-176,-76,780,22,Fog);
            finishStatus.alignment=TextAnchor.MiddleLeft;
            price=Label(panel,"",391,-76,352,21,Amber,true);
            price.alignment=TextAnchor.MiddleRight;
            characterCount=Label(panel,"",-217,76,160,21,Fog);
            characterCount.alignment=TextAnchor.MiddleLeft;
            navGuide=Label(canvas,"",0,0,1100,21,Color.white);
            navGuide.rectTransform.anchorMin=navGuide.rectTransform.anchorMax=new Vector2(.5f,1);
            navGuide.rectTransform.anchoredPosition=new Vector2(0,-52);
            guide=Chip(canvas,"Camera hints",0,0,970,48,new Color32(11,28,41,208));
            guide.rectTransform.anchorMin=guide.rectTransform.anchorMax=new Vector2(.5f,1);
            guide.rectTransform.anchoredPosition=navGuide.rectTransform.anchoredPosition;
            navGuide.transform.SetAsLastSibling();
            var tools=Rect("Development shortcuts",panel,0,203,1360,144);
            extraTools=tools.gameObject;
            Round(extraTools.AddComponent<Image>(),new Color32(15,27,46,250));
            var teal=Mint;var gold=Amber;var blue=Fog;
            ButtonAt(tools,"AI Finish - PAID",-502,34,304,52,gold,()=>LegacyAction(PayForFinish));
            ButtonAt(tools,"Rebuild house - PAID",-160,34,350,52,gold,()=>LegacyAction(PayForRebuild));
            ButtonAt(tools,"New mesh - PAID",188,34,305,52,gold,()=>LegacyAction(Send));
            ButtonAt(tools,"Classic tools",510,34,282,52,blue,()=>{ if(!Running){agentMode=false; rebuild=true;} });
            localButton=ButtonAt(tools,"Local input",-548,-34,214,52,blue,agent.ToggleLocal);
            ButtonAt(tools,"World file",-317,-34,210,52,blue,()=>LegacyAction(RequestLandscape));
            ButtonAt(tools,"Example",-93,-34,200,52,teal,agent.ImportExample);
            ButtonAt(tools,"Coil",106,-34,158,52,teal,()=>agent.Demo(true));
            ButtonAt(tools,"Sheet",300,-34,187,52,teal,()=>agent.Demo(false));
            ButtonAt(tools,"Mountain",534,-34,238,52,teal,agent.DemoTerrain);
            extraTools.SetActive(false);
            BuildLaunch(canvas);
            RefreshTextPanel();
        }

        void ToggleTools()
        {
            extraTools.SetActive(!extraTools.activeSelf);
        }

        void LegacyAction(System.Action action)
        {
            if(Running || string.IsNullOrWhiteSpace(requestBox.text)) return;
            draft=NormalizedRequest();
            action();
            if(draft=="") requestBox.text="";
        }

        string NormalizedRequest()=>requestBox.text.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim();

        void AskAgent()
        {
            if(!DesktopSubmission.CanSend(Running,builder.Landscape.Count,requestBox.text)) return;
            if(builder.Landscape.StartActions(NormalizedRequest(),new QuestOpenAI(new WindowsKeySlot(),agent:true)))
            {
                requestBox.text="";
                extraTools.SetActive(false);
            }
        }

        void CancelRequest()
        {
            if(builder.Landscape.Reviewing) { builder.Landscape.Cancel(); return; }
            builder.Landscape.Cancel();
            agent.Cancel();
        }

        void RefreshTextPanel()
        {
            var world=builder.Landscape;
            RefreshLaunch(world);
            bool review=world.Reviewing;
            bool running=Running;
            bool overhead=inspection && inspection.orthographic;
            bool typing=StartedTyping;
            navGuide.text=overhead ? "Drag to pan    /    Wheel to zoom    /    Home to return" :
                "Right drag to look    /    Middle drag to pan    /    WASD to move    /    Home to reset";
            var screen=((RectTransform)panel.parent).rect;
            float panelScale=Mathf.Min(1f,screen.width/1420f,screen.height/470f);
            panel.localScale=Vector3.one*panelScale;
            panel.anchoredPosition=new Vector2(0,139*panelScale);
            float guideScale=Mathf.Clamp01((screen.width-570)/980);
            guide.rectTransform.localScale=navGuide.rectTransform.localScale=Vector3.one*guideScale;
            fieldEdge.color=typing ? Mint : new Color32(73,99,113,255);
            signal.color=review ? Amber : running ? new Color32(133,193,255,255) : Mint;
            requestBox.gameObject.SetActive(!review);
            fieldEdge.gameObject.SetActive(!review);
            reviewActions.gameObject.SetActive(review);
            askButton.gameObject.SetActive(!running && !review);
            cancelLabel.transform.parent.gameObject.SetActive(running || review);
            replanLabel.transform.parent.gameObject.SetActive(review && world.CanReplan);
            ((RectTransform)keepLabel.transform.parent).anchoredPosition=new Vector2(world.CanReplan?-389:-302,0);
            keepLabel.GetComponentInParent<Button>(true).interactable=world.CanKeep;
            keepLabel.text=world.PartialPreview?"Keep partial":"Keep changes";
            cancelLabel.text=review?"Roll back":"Cancel";
            if(review && extraTools.activeSelf) ToggleTools();
            var msg=world.FinishNotice;
            if(world.Busy) msg=world.AgentEditing ? msg : world.Status;
            else if(agent.Busy || agent.LocalPort!=0) msg=agent.Status;
            else if(string.IsNullOrEmpty(msg))
                msg=agent.Status!="No provider connected" && agent.Status!="Cancelled" &&
                    agent.Status!="Confirmation expired" ? agent.Status :
                    world.Status.StartsWith("World revision") ? "Enter for a new line" : world.Status;
            if(agent.AwaitingMic || agent.Recording) msg="Microphone pending / Cancel to type";
            if(!running && world.Count==0) msg="Waiting for world / "+world.Status;
            finishStatus.text=world.LoadingSound ? $"Lantern Sound   /   Loading   /   {world.LoadedItems} items" : msg;
            if(!string.IsNullOrEmpty(world.BoxNotice)) finishStatus.text+=" / "+world.BoxNotice;
            worldLine.text=$"World {world.Revision}     /     Mesh {agent.Stage.Revision}     /     {world.Count} items";
            characterCount.text=review?"Preview":$"{requestBox.text.Length} / 600";
            price.text=review ? (world.CanReplan?"Replan costs extra":"Review before keeping") :
                running ? "Esc to cancel" : "Astra   /   Send uses paid API";
            localButton.text=agent.LocalPort==0 ? "Local input" : "Stop local";
            askButton.interactable=DesktopSubmission.CanSend(running,world.Count,requestBox.text);
        }
    }
}
#endif
