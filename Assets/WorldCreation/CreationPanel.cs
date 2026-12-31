using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace WorldCreation
{
    [RequireComponent(typeof(WorldBuilder))]
    public sealed partial class CreationPanel : MonoBehaviour
    {
        WorldBuilder builder;
        RectTransform panel;
        Text status, entry;
        Text feedback, record, context, localButton;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        Text finishStatus;
        void PayForRebuild()
        {
            var world=builder.Landscape;
            if(!world || world.Busy || immersive || agent.Busy || agent.Recording || agent.AwaitingMic || agent.LocalPort!=0) return;
            if(world.StartRebuild(draft,new QuestOpenAI(new WindowsKeySlot(),build:true)))
            { draft=""; displayedDraft=null; }
        }
        void PayForFinish()
        {
            var world=builder.Landscape;
            if(!world || world.Busy || immersive || agent.Busy || agent.Recording || agent.AwaitingMic || agent.LocalPort!=0) return;
            if(world.StartFinish(draft,new QuestOpenAI(new WindowsKeySlot(),true)))
            { draft=""; displayedDraft=null; }
        }
#endif
        SceneAgent agent;
        int page;
        string lastTranscript;
        string lastFocus, lastStatus;
        int lastCount, lastRevision;
        bool lastBuilding;
        bool agentMode = true;
        bool rebuild;
        Font font;
        Keyboard keyboard;
        string draft = "";
        string displayedStatus, displayedDraft;
        bool immersive;

        Quaternion heading;
        Vector3 anchor;

        void Start()
        {
            builder = GetComponent<WorldBuilder>();
            agent = GetComponent<SceneAgent>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildPanel();
        }

        bool InVR => Application.platform == RuntimePlatform.Android || XRSettings.isDeviceActive ||
                     (builder.View && builder.View.stereoEnabled);

        void BuildPanel()
        {
            displayedStatus = displayedDraft = null;
            immersive = InVR;
            var canvas = new GameObject("Creation tools", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            if (immersive)
            {

                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = builder.View;
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(880, 260);
                canvas.transform.localScale = Vector3.one * .00095f;
                canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
                Recenter(canvas.transform);
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.gameObject.AddComponent<GraphicRaycaster>();
                var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = .5f;
                if (!agentMode) BuildDesktopBar(canvas.transform);
            }

            panel = Rect("Palette", canvas.transform, 0, 0, 880, 260);
            if (!immersive)
            {
                panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0);
                panel.anchoredPosition = new Vector2(0, 144);
            }
            panel.gameObject.AddComponent<Image>().color = new Color32(15, 27, 46, 247);
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            if(DesktopAgent) { BuildTextPanel(canvas.transform); BuildDesktopPill(canvas.transform); return; }
#endif
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            if(HeadsetAgent) { BuildHeadset(); return; }
#endif
            ButtonAt(panel, agentMode ? "Classic tools" : "Scene agent", -318, 92, 208, 54,
                new Color32(168, 198, 225, 255), () => { agent.Cancel(); agentMode = !agentMode; rebuild = true; });
            if (agentMode)
            {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                localButton = ButtonAt(panel, "Local input", -114, 92, 184, 54,
                    new Color32(192,191,247,255), agent.ToggleLocal);
                if (builder.Landscape)
                    ButtonAt(panel,"World",46,92,116,54,new Color32(247,204,128,255),RequestLandscape);
                feedback = Label(panel, "", 268, 94, 308, 24, Color.white);
#else
                feedback = Label(panel, "", 132, 94, 578, 25, Color.white);
#endif
                var teal = new Color32(136, 231, 205, 255);
                if (immersive)
                    record = ButtonAt(panel, "Record", -364, 28, 116, 60, teal, agent.ToggleCapture);
                else
                    ButtonAt(panel, "Clear", -364, 28, 116, 60, teal, () => { draft = ""; displayedDraft = null; });
                ButtonAt(panel, "Send", -248, 28, 100, 60, teal, Send);
                ButtonAt(panel, "Cancel", -134, 28, 112, 60, new Color32(255,174,156,255), () => { builder.Landscape?.Cancel(); agent.Cancel(); });
                ButtonAt(panel, "Example", -8, 28, 124, 60, new Color32(255,210,142,255), agent.ImportExample);
                ButtonAt(panel, "Coil", 104, 28, 84, 60, new Color32(255,169,92,255), () => agent.Demo(true));
                ButtonAt(panel, "Sheet", 204, 28, 100, 60, new Color32(104,216,228,255), () => agent.Demo(false));
                ButtonAt(panel, "Mountain", 342, 28, 160, 60, new Color32(180,199,250,255), agent.DemoTerrain);
                context = Label(panel, "", 0, -34, 840, 23, teal);
                entry = Label(panel, "", 0, -88, 840, 24, Color.white);
                lastStatus = null;
                if (immersive)
                {
                    entry.raycastTarget = true;
                    var next = entry.gameObject.AddComponent<Button>();
                    next.navigation = new Navigation { mode = Navigation.Mode.None };
                    next.onClick.AddListener(() => page++);
                }
                return;
            }
            status = Label(panel, "", 125, 90, 590, 24, new Color32(172, 230, 219, 255));
            Tool("Cube", "cube", -318, new Color32(117, 204, 255, 255));
            Tool("Sphere", "sphere", -106, new Color32(255, 190, 110, 255));
            Tool("Tree", "tree", 106, new Color32(139, 231, 169, 255));
            Tool("Delete", "delete", 318, new Color32(255, 151, 154, 255));
            entry = Label(panel, "", 0, -86, 850, 25, Color.white);
        }

        void Recenter(Transform canvas)
        {
            heading = builder.Heading;
            anchor = builder.View.transform.position;
            canvas.SetPositionAndRotation(anchor + heading * new Vector3(0, -.49f, .92f),
                heading * Quaternion.Euler(28, 0, 0));
        }

        static RectTransform Rect(string title, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        Text Label(Transform parent, string value, float x, float y, float width, int size, Color color, bool bold = false)
        {
            var text = Rect("Label", parent, x, y, width, 56).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.text = value;
            return text;
        }

        void Tool(string title, string command, float x, Color32 color)
        {
            ButtonAt(panel, title, x, 4, 196, 92, color, () => builder.SubmitTranscript(command));
        }

        void BuildDesktopBar(Transform parent)
        {
            var bar = Rect("Classic scenery", parent, 0, 0, 1120, 150);
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 1);
            bar.anchoredPosition = new Vector2(0, -91);
            bar.gameObject.AddComponent<Image>().color = new Color32(15, 27, 46, 247);
            ButtonAt(bar, "Mountains", -420, 21, 230, 65, new Color32(190, 207, 255, 255),
                () => builder.SubmitTranscript("show mountains"));
            ButtonAt(bar, "Ocean", -174, 21, 230, 65, new Color32(120, 225, 232, 255),
                () => builder.SubmitTranscript("show ocean"));
            ButtonAt(bar, "Reset scenery", 72, 21, 230, 65, Color.white,
                () => builder.SubmitTranscript("reset scenery"));
            Label(bar, "Classic scenery", 369, 21, 332, 27, Color.white);
        }

        void RequestLandscape()
        {
            var world=builder.Landscape;
            if(!world || agent.Busy || agent.Recording || agent.LocalPort!=0) return;
            if(world.RequestWorld(immersive ? agent.Transcript : draft) && !immersive)
            { draft=""; displayedDraft=null; }
        }

        void Send()
        {
            if (builder.Landscape && builder.Landscape.AgentEditing) return;
            if (immersive) agent.SendTranscript();
            else if (!agent.Busy)
            {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                if (!agent.Ready) agent.SubmitPaid(draft);
                else agent.Submit(draft);
#else
                agent.Submit(draft);
#endif
                if (agent.Busy) draft = "";
            }
        }

        Text ButtonAt(Transform parent, string title, float x, float y, float width, float height,
            Color color, UnityEngine.Events.UnityAction action)
        {
            var rect = Rect(title, parent, x, y, width, height);
            var background = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.gray;
            button.colors = colors;
            button.onClick.AddListener(action);
            return Label(rect, title, 0, 0, width - 12, 31, new Color32(10, 26, 45, 255), true);
        }

        void Update()
        {

            if (rebuild || immersive != InVR)
            {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                CloseView();
#endif
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
                ReleaseVoice();
#endif
                rebuild = false;
                draft = "";
                Destroy(panel.parent.gameObject);
                BuildPanel();
            }
            if (immersive && (Vector3.Distance(anchor, builder.View.transform.position) > .55f ||
                              Quaternion.Angle(heading, builder.Heading) > 60))
                Recenter(panel.parent);

#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            if(HeadsetAgent) { PollRecordShortcut(); RefreshHeadset(); return; }
#endif
            if (keyboard != Keyboard.current)
            {
                Disconnect();
                keyboard = Keyboard.current;
                if (keyboard != null) keyboard.onTextInput += Type;
            }
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            if(DesktopAgent)
            {
                TickDesktopPill();
                bool review=builder.Landscape.Reviewing;
                if(!review && keyboard!=null && keyboard.escapeKey.wasPressedThisFrame)
                {
                    if(extraTools.activeSelf) ToggleTools();
                    else CancelRequest();
                }
                RefreshTextPanel();
                NavigateDesktop();
                if(review || keyboard==null || StartedTyping) return;
                if(keyboard.f2Key.wasPressedThisFrame) ToggleTools();
                if(!Running && keyboard.f3Key.wasPressedThisFrame)
                {
                    if(keyboard.shiftKey.isPressed) builder.Landscape.DemoMesh();
                    else builder.Landscape.ReplayCastle();
                    return;
                }
            }
#endif
            if (keyboard != null)
            {
                if (agentMode && !immersive)
                {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                    if (keyboard.f4Key.wasPressedThisFrame) RequestLandscape();
                    if (keyboard.f5Key.wasPressedThisFrame) builder.Landscape?.Replay();
                    if (keyboard.f7Key.wasPressedThisFrame) agent.ToggleLocal();
                    else if (keyboard.f8Key.wasPressedThisFrame) agent.ShareDraft(draft);
#endif
#if UNITY_EDITOR
                    if (keyboard.f6Key.wasPressedThisFrame) agent.Exchange(draft, false);
                    if (keyboard.f9Key.wasPressedThisFrame) agent.Exchange(draft, true);
#endif
                    if (keyboard.upArrowKey.wasPressedThisFrame) agent.AdjustFocus("shift", "0 0 0.1");
                    if (keyboard.downArrowKey.wasPressedThisFrame) agent.AdjustFocus("shift", "0 0 -0.1");
                    if (keyboard.rightArrowKey.wasPressedThisFrame) agent.AdjustFocus("scale", "1.1");
                    if (keyboard.leftArrowKey.wasPressedThisFrame) agent.AdjustFocus("scale", "0.9");
                }
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                if(DesktopAgent) { if(draft=="") requestBox.text=""; return; }
#endif
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    draft = "";
                    builder.Landscape?.Cancel();
                    agent.Cancel();
                }
                if (keyboard.backspaceKey.wasPressedThisFrame && draft.Length > 0)
                    draft = draft.Substring(0, draft.Length - 1);
                if (draft.Length > 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    if (!agentMode) { builder.SubmitTranscript(draft); draft = ""; }
                }
            }
            if (agentMode)
            {
                var stage = agent.Stage;
                bool building = stage.Building;
                if (lastStatus != agent.Status || lastFocus != stage.Focus || lastCount != stage.Count ||
                    lastRevision != stage.Revision || lastBuilding != building)
                {
                    feedback.text = lastStatus = agent.Status;
                    lastFocus = stage.Focus;
                    lastCount = stage.Count;
                    lastRevision = stage.Revision;
                    lastBuilding = building;
                    if (immersive) record.text = agent.Recording ? "Upload" : agent.AwaitingMic ? "Confirm" : "Record";
                    context.text = $"Focus   {(lastFocus.Length > 0 ? lastFocus : "-")}    /    {lastCount} parts    /    revision {lastRevision}    /    {(building ? "Forming" : "Coil, Sheet, Mountain = offline")}";
                }
                if (localButton) localButton.text = agent.LocalPort == 0 ? "Local input" : "Stop local";
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                if (!immersive && !agent.Ready && !agent.Busy)
                    context.text = $"OpenAI {QuestOpenAI.Model} / PAID Send button / {QuestOpenAI.Cap} tokens max / revision {stage.Revision}";
#endif
                if (builder.Landscape && !agent.Busy && agent.LocalPort==0 && !agent.Recording && !agent.AwaitingMic)
                {
                    if(builder.Landscape.Busy || agent.Status=="" || agent.Status=="No provider connected")
                        feedback.text=builder.Landscape.Status;
                    else feedback.text=agent.Status;
                    if(!immersive && !agent.Ready) context.text=$"World = local  /  F5 replay  /  PAID Send button  /  world {builder.Landscape.Revision}  /  mesh {stage.Revision}";
                }
                if (agent.LocalPort != 0)
                {
                    entry.text = $"127.0.0.1:{agent.LocalPort}    /    Trusted local apps only    /    Cancel closes input";
                    return;
                }
                string value = immersive ? agent.Transcript : draft;
                if (lastTranscript != value) { lastTranscript = value; page = 0; }
                if (immersive && value.Length > 68)
                {
                    int pages = (value.Length+67)/68;
                    page %= pages;
                    entry.text = $"Tap {page+1}/{pages}   {value.Substring(page*68, Mathf.Min(68,value.Length-page*68))}";
                }
                else entry.text = value.Length == 0 ? (immersive ? "Record, upload for transcription, then Send to edit" :
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                    "OpenAI paid: click Send  /  F8 share draft")
#else
                    "Describe + Enter  /  F6 export  /  F9 import  /  Example is offline")
#endif
                    : value.Length <= 100 ? value : "..." + value.Substring(value.Length-97);
                return;
            }
            if (builder.Status != displayedStatus)
            {
                displayedStatus = builder.Status;
                status.text = $"{displayedStatus}   /   Target  {builder.TargetName}";
            }
            if (draft == displayedDraft) return;

            displayedDraft = draft;
            entry.text = draft.Length > 0 ? $">  {draft}_" : immersive
                ? "Trigger to choose   /   Grip to move   /   Delete removes target"
                : "Type a command + Enter     /     Try make a tree     /     Esc clears";
        }

        void Type(char ch)
        {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            if(DesktopAgent) { TypePill(ch); return; }
            if(HeadsetAgent) return;
#endif
            if (!char.IsControl(ch) && !immersive && draft.Length < (agentMode ? 1200 : 42)) draft += ch;
        }

        void OnDisable()
        {
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            ReleaseVoice();
#endif
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            CloseView();
#endif
            Disconnect();
        }

        void Disconnect()
        {
            if (keyboard != null) keyboard.onTextInput -= Type;
            keyboard = null;
        }
    }
}

