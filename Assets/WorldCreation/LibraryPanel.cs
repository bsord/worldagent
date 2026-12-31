#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace WorldCreation
{
    // Browsable library above the pill: thumbnail, name and tags per saved thing.
    // Desktop: L opens, arrows or mouse choose, Enter or click takes one, then click where it goes.
    // Quest: left stick click opens, left stick chooses, left trigger takes one, right trigger places it.
    public sealed partial class CreationPanel
    {
        const int ShelfCards=4;
        RectTransform shelfHost,shelfPanel;
        Text shelfTitle,shelfHint;
        readonly Image[] cardFrames=new Image[ShelfCards];
        readonly RawImage[] cardPictures=new RawImage[ShelfCards];
        readonly Text[] cardNames=new Text[ShelfCards],cardTags=new Text[ShelfCards];
        bool shelfOpen;
        int shelfChoice;
        string shelfFilter;
        string holding,holdingName;
        bool leftClickWas,leftPullWas;
        float leftFlick;

        void BuildShelf()
        {
            shelfPanel=Rect("Library",shelfHost,0,immersive?265:255,720,300);
            var back=shelfPanel.gameObject.AddComponent<Image>();
            back.color=new Color32(9,22,34,236);
            back.raycastTarget=false;
            shelfTitle=Label(shelfPanel,"Library",0,126,680,24,Sea,true);
            shelfHint=Label(shelfPanel,"",0,-128,690,18,new Color32(192,211,221,255));
            for(int i=0;i<ShelfCards;i++)
            {
                int slot=i;
                var card=Rect("Saved thing",shelfPanel,-261+174*i,0,164,208);
                cardFrames[i]=card.gameObject.AddComponent<Image>();
                var button=card.gameObject.AddComponent<Button>();
                button.targetGraphic=cardFrames[i];
                button.transition=Selectable.Transition.None;
                button.navigation=new Navigation {mode=Navigation.Mode.None};
                button.onClick.AddListener(()=>TakeFromShelf(slot));
                cardPictures[i]=Rect("Picture",card,0,26,148,148).gameObject.AddComponent<RawImage>();
                cardPictures[i].raycastTarget=false;
                cardNames[i]=Label(card,"",0,-62,152,17,Color.white,true);
                cardTags[i]=Label(card,"",0,-86,152,13,new Color32(170,196,208,255));
                cardNames[i].rectTransform.sizeDelta=new Vector2(152,24);
                cardTags[i].rectTransform.sizeDelta=new Vector2(152,22);
            }
            shelfPanel.gameObject.SetActive(false);
        }

        System.Collections.Generic.List<LakeOverlook.Saved> ShelfList(LakeOverlook world)=>
            world.ShelfItems.Where(i=>shelfFilter==null || i.Tags.Contains(shelfFilter)).ToList();

        void OpenShelf(bool open)
        {
            if(!shelfPanel) BuildShelf();
            shelfOpen=open;
            if(open) { holding=null; shelfChoice=0; shelfFilter=null; }
            shelfPanel.gameObject.SetActive(open);
        }

        void MoveShelf(LakeOverlook world,int by)
        {
            int count=ShelfList(world).Count;
            if(count>0) shelfChoice=((shelfChoice+by)%count+count)%count;
        }

        // Cycles a tag filter through the tags of the highlighted thing.
        void FilterShelf(LakeOverlook world)
        {
            var all=world.ShelfItems.SelectMany(i=>i.Tags).GroupBy(t=>t).Where(g=>g.Count()>0).Select(g=>g.Key).OrderBy(t=>t).ToList();
            int at=shelfFilter==null?-1:all.IndexOf(shelfFilter);
            shelfFilter=at+1<all.Count?all[at+1]:null;
            shelfChoice=0;
        }

        void TakeFromShelf(int slot)
        {
            var world=builder.Landscape;
            var list=ShelfList(world);
            int page=shelfChoice/ShelfCards;
            int index=slot<0?shelfChoice:page*ShelfCards+slot;
            if(index>=list.Count) return;
            holding=list[index].Key;
            holdingName=list[index].Name;
            OpenShelf(false);
            holding=list[index].Key;
        }

        // True when the placement was attempted, so the caller does not also treat the click as pointing.
        bool PlaceHeld(LakeOverlook world,Ray ray)
        {
            if(holding==null) return false;
            string problem=world.PlaceFromLibrary(holding,ray);
            ShowResult(problem??"Placed "+holdingName);
            if(problem==null) holding=null;
            return true;
        }

        void RefreshShelf(LakeOverlook world)
        {
            if(!shelfOpen || !shelfPanel) return;
            var list=ShelfList(world);
            if(shelfChoice>=list.Count) shelfChoice=Mathf.Max(0,list.Count-1);
            int pages=Mathf.Max(1,(list.Count+ShelfCards-1)/ShelfCards),page=shelfChoice/ShelfCards;
            shelfTitle.text=list.Count==0?(shelfFilter==null?"Library is empty":"Library   ·   nothing tagged "+shelfFilter):
                "Library   ·   "+list.Count+(list.Count==1?" thing":" things")+(shelfFilter==null?"":"   ·   tagged "+shelfFilter)+"   ·   page "+(page+1)+" of "+pages;
            shelfHint.text=list.Count==0 && shelfFilter==null?"Point at something and ask to save it to your library":
                Keys("Left stick to choose   ·   Left trigger to take   ·   X to filter by tag   ·   Stick click to close",
                     "Arrows to choose   ·   Enter or click to take   ·   F to filter by tag   ·   L or Esc to close");
            for(int i=0;i<ShelfCards;i++)
            {
                int index=page*ShelfCards+i;
                bool used=index<list.Count;
                cardFrames[i].gameObject.SetActive(used);
                if(!used) continue;
                var item=list[index];
                cardFrames[i].color=index==shelfChoice?new Color32(46,112,104,255):new Color32(27,46,60,255);
                cardPictures[i].texture=world.ShelfPicture(item);
                cardPictures[i].color=cardPictures[i].texture?Color.white:new Color32(40,64,80,255);
                cardNames[i].text=item.Name;
                cardTags[i].text=string.Join(", ",item.Tags.Take(4));
            }
        }

        // Desktop keys. Returns true while the library has the keyboard and mouse.
        bool TickShelfDesktop(LakeOverlook world,UnityEngine.InputSystem.Keyboard k,UnityEngine.InputSystem.Mouse mouse,Camera eye)
        {
            if(k==null || pillTyping || world.Busy) { if(world.Busy && shelfOpen) OpenShelf(false); return false; }
            if(holding!=null)
            {
                if(k.escapeKey.wasPressedThisFrame) holding=null;
                else if(eye && mouse!=null && mouse.leftButton.wasPressedThisFrame) PlaceHeld(world,eye.ScreenPointToRay(mouse.position.ReadValue()));
                return true;
            }
            if(k.lKey.wasPressedThisFrame) { OpenShelf(!shelfOpen); return true; }
            if(!shelfOpen) return false;
            if(k.escapeKey.wasPressedThisFrame) OpenShelf(false);
            else if(k.rightArrowKey.wasPressedThisFrame) MoveShelf(world,1);
            else if(k.leftArrowKey.wasPressedThisFrame) MoveShelf(world,-1);
            else if(k.downArrowKey.wasPressedThisFrame) MoveShelf(world,ShelfCards);
            else if(k.upArrowKey.wasPressedThisFrame) MoveShelf(world,-ShelfCards);
            else if(k.fKey.wasPressedThisFrame) FilterShelf(world);
            else if(k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) TakeFromShelf(-1);
            RefreshShelf(world);
            return true;
        }

        // Left controller. Returns true while the library is open so history browsing stays out of the way.
        bool PollShelf(LakeOverlook world)
        {
            var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            bool click=false,pull=false,filter=false;
            Vector2 stick=default;
            bool ready=focused && !world.Busy && left.TryGetFeatureValue(CommonUsages.primary2DAxisClick,out click);
            left.TryGetFeatureValue(CommonUsages.triggerButton,out pull);
            left.TryGetFeatureValue(CommonUsages.primary2DAxis,out stick);
            left.TryGetFeatureValue(CommonUsages.primaryButton,out filter);
            if(!ready) { if(shelfOpen) OpenShelf(false); leftClickWas=click; leftPullWas=pull; return false; }
            if(click && !leftClickWas)
            {
                if(holding!=null) holding=null;
                else OpenShelf(!shelfOpen);
            }
            leftClickWas=click;
            if(shelfOpen)
            {
                if(Mathf.Abs(stick.x)<.35f) leftFlick=0;
                else if(Time.unscaledTime>leftFlick)
                {
                    MoveShelf(world,stick.x>0?1:-1);
                    leftFlick=Time.unscaledTime+.3f;
                }
                if(filter && !shelfFilterWas) FilterShelf(world);
                if(pull && !leftPullWas) TakeFromShelf(-1);
                RefreshShelf(world);
            }
            shelfFilterWas=filter;
            leftPullWas=pull;
            return shelfOpen;
        }
        bool shelfFilterWas;
#if UNITY_EDITOR_WIN
        // Development entry point for the editor command bridge.
        public string ShelfFromEditor(string action)
        {
            var world=builder.Landscape;
            if(action=="open") OpenShelf(true);
            else if(action=="close") OpenShelf(false);
            else if(action=="next") MoveShelf(world,1);
            else if(action=="filter") FilterShelf(world);
            else if(action=="take") TakeFromShelf(-1);
            RefreshShelf(world);
            return $"open {shelfOpen} choice {shelfChoice} filter {shelfFilter} holding {holding}";
        }
#endif
    }
}
#endif
