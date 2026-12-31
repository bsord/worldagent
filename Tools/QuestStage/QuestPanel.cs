#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.UI;

namespace WorldCreation
{
    public sealed partial class CreationPanel
    {
        RectTransform overlay;
        Text inputLabel, info;
        readonly char[] typed = new char[512];
        int length;
        bool upper, keyMode;
        readonly AndroidKeySlot localKey = new AndroidKeySlot();
        static readonly Color32 Sea = new Color32(136,231,205,255);
        static readonly Color32 Warm = new Color32(255,186,146,255);

        void CloseProvider()
        {
            ClearEntry();
            if (overlay)
            {
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
                overlay = null;
                if (panel) panel.gameObject.SetActive(true);
            }
        }

        void OnApplicationPause(bool paused) { if (paused) CloseProvider(); }
        void OnApplicationFocus(bool focused) { if (!focused) CloseProvider(); }
        void ClearEntry()
        {
            Array.Clear(typed,0,typed.Length);
            length = 0;
            upper = false;
        }

        void ProviderPage()
        {
            if (overlay) { overlay.gameObject.SetActive(false); Destroy(overlay.gameObject); }
            panel.gameObject.SetActive(false);
            overlay = Rect("Private provider controls",panel.parent,0,166,860,596);
            overlay.gameObject.AddComponent<Image>().color = new Color32(15,27,46,255);
        }

        void OpenProvider() => Menu("Private to this Android profile. Remove before changing keys.");
        void Menu(string message)
        {
            if (agent.Busy || agent.Recording || agent.AwaitingMic) return;
            ClearEntry();
            ProviderPage();
            Label(overlay,"OpenAI   /   " + QuestOpenAI.Model,0,230,800,36,Color.white,true);
            Label(overlay,"Direct HTTPS   /   Your account pays for each send",0,164,800,26,Sea);
            Label(overlay,message,0,96,800,24,Color.white);
            ButtonAt(overlay,"Enter key",-196,0,348,74,Sea,()=>Edit(true));
            ButtonAt(overlay,"Remove key",196,0,348,74,Warm,RemovePage);
            ButtonAt(overlay,"Describe mesh",0,-100,742,76,Sea,()=>Edit(false));
            ButtonAt(overlay,"Back",0,-212,270,74,Color.white,CloseProvider);
        }

        void RemovePage()
        {
            ProviderPage();
            Label(overlay,"Delete the key on this headset?",0,105,780,34,Color.white,true);
            Label(overlay,"This does not revoke it at OpenAI.",0,20,780,28,Sea);
            ButtonAt(overlay,"Remove",-180,-104,310,74,Warm,
                ()=>Menu(localKey.Remove() ? "Local key removed" : "Removal incomplete. Retry removal."));
            ButtonAt(overlay,"Cancel",180,-104,310,74,Color.white,OpenProvider);
        }

        void Edit(bool secret)
        {
            ClearEntry();
            keyMode = secret;
            KeyboardPage();
        }
        void KeyboardPage()
        {
            ProviderPage();
            info = Label(overlay,keyMode ? "OpenAI key / masked / saved only on this Android profile" :
                "OpenAI " + QuestOpenAI.Model + " / PAID / cap " + QuestOpenAI.Cap + " output tokens",
                0,252,828,24,Sea,true);
            inputLabel = Label(overlay,"",0,191,820,23,Color.white);
            if (!keyMode) inputLabel.resizeTextMinSize = 10;
            RefreshEntry();
            string[] rows = {"1234567890","qwertyuiop","asdfghjkl-","zxcvbnm_./"};
            for (int row=0; row<rows.Length; row++)
                for (int col=0;col<10;col++)
                {
                    char c = rows[row][col];
                    if (upper) c = char.ToUpperInvariant(c);
                    ButtonAt(overlay,c.ToString(),(col-4.5f)*82,119-68*row,74,62,Color.white,()=>AddChar(c));
                }
            ButtonAt(overlay,upper?"abc":"ABC",-312,-155,176,62,Sea,()=>{upper=!upper; KeyboardPage();});
            if (!keyMode) ButtonAt(overlay,"Space",-107,-155,196,62,Sea,()=>AddChar(' '));
            ButtonAt(overlay,"Erase",104,-155,192,62,Sea,()=>{
                if (length>0) typed[--length]='\0';
                RefreshEntry();
            });
            ButtonAt(overlay,"Clear",312,-155,176,62,Warm,()=>{Array.Clear(typed,0,typed.Length);length=0;RefreshEntry();});
            ButtonAt(overlay,"Cancel",-228,-241,332,68,Color.white,OpenProvider);
            ButtonAt(overlay,keyMode?"Save locally":"Send paid request",172,-241,462,68,Warm,FinishEntry);
        }
        void AddChar(char value)
        {
            if (length >= (keyMode ? typed.Length : 112)) return;
            typed[length++] = value;
            RefreshEntry();
        }
        void RefreshEntry()
        {
            inputLabel.text = keyMode ? "Hidden characters: " + length + " / 512" :
                new string(typed,0,length) + "  [" + length + "/112]";
        }
        void FinishEntry()
        {
            if (length == 0) return;
            string value = new string(typed,0,length);
            if (keyMode)
            {
                bool ok = localKey.Save(value);
                Menu(ok ? "Saved on device. No test request sent." :
                    "Save failed. Remove any old entry before replacing.");
                return;
            }
            if (string.IsNullOrWhiteSpace(value)) return;
            CloseProvider();
            agent.SubmitPaid(value);
        }
    }
}
#endif
