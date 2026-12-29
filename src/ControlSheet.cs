using System;
using System.Collections.Generic;
using TMPro;
using ReInput=Rewired.ReInput;
using UnityEngine;
using UnityEngine.UI;

namespace TracerCam
{
    // A panel is built by the plugin that owns the bindings. Across assemblies
    // the only contract is a parent, a font and a navigation lock callback.
    internal sealed class ControlSheet : MonoBehaviour
    {
        private const int Columns=3;
        private static readonly Color Ink=new Color(.055f,.093f,.126f,1);
        private static readonly Color Surface=new Color(.09f,.141f,.18f,1);
        private static readonly Color Bar=new Color(.127f,.197f,.254f,1);
        private static readonly Color Blue=new Color(.055f,.40f,.57f,1);
        private static readonly Color Accent=new Color(.52f,.88f,1,1);
        private static readonly Color Soft=new Color(.74f,.84f,.89f,1);
        private TMP_FontAsset font;
        private ShortcutEditor draft;
        private Action<bool> block;
        private readonly Button[,] slots=new Button[FlightShortcuts.Count,Columns];
        private readonly Button[,] clears=new Button[FlightShortcuts.Count,Columns];
        private readonly TMP_Text[,] captions=new TMP_Text[FlightShortcuts.Count,Columns];
        private readonly TMP_Text[,] deviceNames=new TMP_Text[FlightShortcuts.Count,Columns];
        private TMP_Text status,changes,deviceCount;
        private float pollTime;
        private Button reset,revert,save,restoreFocus;
        private int unlock=-1;

        internal static RectTransform Node(Transform parent,string title,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(title,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(w,h);
            return r;
        }
        internal static Image Paint(RectTransform r,Color color,bool input=false)
        {
            var image=r.gameObject.AddComponent<Image>();
            image.color=color;image.raycastTarget=input;
            return image;
        }
        internal static TMP_Text Label(Transform parent,TMP_FontAsset face,string text,
            float x,float y,float w,float h,float size,Color color,bool center=false)
        {
            var label=Node(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            if(face)label.font=face;
            label.fontSize=size;label.enableAutoSizing=true;
            label.fontSizeMin=Mathf.Min(size,18);label.fontSizeMax=size;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.overflowMode=TextOverflowModes.Ellipsis;
            label.alignment=center?TextAlignmentOptions.Center:TextAlignmentOptions.Left;
            label.color=color;label.raycastTarget=false;label.richText=false;label.text=text;
            return label;
        }
        internal static Button Make(RectTransform parent,TMP_FontAsset face,string name,string text,
            float x,float y,float w,float h,Action action,bool primary=false)
        {
            var node=Node(parent,name,x,y,w,h);
            var bg=Paint(node,Color.white,true);
            var b=node.gameObject.AddComponent<Button>();
            b.targetGraphic=bg;
            var palette=b.colors;
            palette.normalColor=primary?Blue:Bar;
            palette.selectedColor=palette.highlightedColor=new Color(.17f,.46f,.62f,1);
            palette.pressedColor=new Color(.055f,.30f,.41f,1);
            palette.disabledColor=Surface;palette.fadeDuration=.06f;
            b.colors=palette;
            Label(node,face,text,5,1,w-10,h-2,24,Color.white,true);
            b.onClick.AddListener(()=>action());
            return b;
        }

        internal static void Standalone(RectTransform parent,TMP_FontAsset face,Button sender,FlightShortcuts owner,Action closed=null)
        {
            var pages=new Dictionary<string,Action<RectTransform,TMP_FontAsset,Action<bool>>>();
            pages[FlightShortcuts.Module]=(area,f,lockPage)=>Build(area,f,lockPage,owner);
            Open(parent,face,sender,FlightShortcuts.Module,FlightShortcuts.Module,pages,closed);
        }

        // Hide just the active children of the settings page. Its owner stays
        // alive with the original unsaved layout, event or targeting draft.
        internal static void Open(RectTransform parent,TMP_FontAsset face,Button sender,string owner,string selected,
            IDictionary<string,Action<RectTransform,TMP_FontAsset,Action<bool>>> pages,Action closed)
        {
            var hidden=new List<GameObject>();
            foreach(Transform child in parent)if(child.gameObject.activeSelf)hidden.Add(child.gameObject);
            var root=Node(parent,"Control center",0,0,1600,974);
            root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
            root.anchoredPosition=Vector2.zero;
            float scale=Mathf.Min(parent.rect.width/1600,parent.rect.height/974);
            if(scale>0)root.localScale=new Vector3(scale,scale,1);
            Paint(root,Ink,true);
            Label(root,face,owner+"    /    Controls",28,14,456,62,32,Color.white);
            var navigation=new Dictionary<string,Button>();
            RectTransform body=null;
            var back=Make(root,face,"Return to settings","Back",1368,18,204,56,()=>{
                root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(root.gameObject);
                foreach(var child in hidden)if(child)child.SetActive(true);
                if(closed!=null)closed();
                if(sender && sender.isActiveAndEnabled)sender.Select();
            });
            string current=null;
            Action<bool> block=busy=>{
                back.interactable=!busy;
                foreach(var tab in navigation)tab.Value.interactable=!busy;
            };
            Action<string> show=name=>{
                if(name==current)return;
                var next=Node(root,name+" bindings",0,78,1600,896);
                try{pages[name](next,face,block);}
                catch{
                    next.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(next.gameObject);
                    block(false);
                    throw;
                }
                if(body){body.gameObject.SetActive(false);UnityEngine.Object.Destroy(body.gameObject);}
                body=next;current=name;
                foreach(var pair in navigation){
                    var colors=pair.Value.colors;
                    colors.normalColor=pair.Key==name?Blue:Bar;
                    colors.disabledColor=pair.Key==name?Blue:Surface;
                    pair.Value.colors=colors;
                }
            };
            if(pages.Count>1){
                int index=0;
                foreach(string id in new[]{"Flightview","AceTargeting","TracerCam"}){
                    if(!pages.ContainsKey(id))continue;
                    string name=id;
                    navigation[name]=Make(root,face,"Controls "+name,name,492+244*index++,18,233,56,()=>show(name));
                }
            }
            try{show(selected);}
            catch{root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);throw;}
            foreach(var child in hidden)if(child)child.SetActive(false);
        }

        internal static void Build(RectTransform area,TMP_FontAsset face,Action<bool> lockPage,FlightShortcuts owner)
        {
            var panel=area.gameObject.AddComponent<ControlSheet>();
            panel.font=face;panel.block=lockPage;panel.draft=new ShortcutEditor(owner);
            panel.Draw(area,owner);
            panel.Sync();
            if(panel.restoreFocus)panel.restoreFocus.Select();
        }

        private void Draw(RectTransform area,FlightShortcuts owner)
        {
            Label(area,font,"Choose a slot and press a key or button. All three slots work together.",
                28,0,1060,45,24,Soft);
            deviceCount=Label(area,font,"",1094,0,472,45,23,Accent);
            deviceCount.alignment=TextAlignmentOptions.Right;
            Label(area,font,"Action",38,48,320,44,24,Accent);
            string[] headings={"Keyboard or mouse","Gamepad or joystick 1","Gamepad or joystick 2"};
            for(int j=0;j<Columns;j++)Label(area,font,headings[j],377+400*j,48,392,44,24,Accent);
            int row=0;
            for(int i=0;i<FlightShortcuts.Count;i++){
                string hint=owner.Description(i);
                if(hint==null)continue;
                int index=i;
                float y=100+68*row++;
                Label(area,font,FlightShortcuts.Titles[i],38,y,329,33,25,Color.white);
                Label(area,font,hint,38,y+31,329,27,20,Soft);
                for(int j=0;j<Columns;j++){
                    int column=j;
                    float x=377+400*j;
                    string name=(j==0?"Keys ":j==1?"Stick ":"Alternate ")+i;
                    var cell=Make(area,font,name,"",x,y,303,58,()=>{
                        restoreFocus=slots[index,column];
                        draft.Begin(index,column,Time.frameCount,Time.unscaledTime);Sync();
                    });
                    slots[i,j]=cell;
                    if(!restoreFocus)restoreFocus=cell;
                    captions[i,j]=cell.GetComponentInChildren<TMP_Text>();
                    if(j!=0)deviceNames[i,j]=Label(cell.transform,font,"",5,30,293,26,20,Soft,true);
                    clears[i,j]=Make(area,font,"Clear "+name,"Clear",x+310,y,78,58,()=>{
                        draft.Clear(index,column);Sync();slots[index,column].Select();
                    });
                }
            }
            if(row==7){
                Paint(Node(area,"Device help",28,597,1544,103),Surface);
                Label(area,font,"To use two devices, pick a different slot for each. Reassign a slot by pressing the new button.",46,607,1500,40,23,Soft);
                Label(area,font,"Use Nuclear Option's Controls menu for flight axes, calibration and native actions.",46,650,1500,40,23,Soft);
            }else if(row<=6){
                Paint(Node(area,"Device help",28,544,1544,156),Surface);
                Label(area,font,"Connecting a controller",46,552,1500,48,26,Accent);
                Label(area,font,"Use a different slot for each device. Select a slot again to change the device or button.",46,599,1500,40,23,Soft);
                Label(area,font,"Use the game's Controls menu for flight axes, calibration and native actions.",46,641,1500,40,23,Soft);
            }
            Paint(Node(area,"Input feedback",28,720,1544,67),Surface);
            status=Label(area,font,"",44,720,1512,67,24,Accent);
            changes=Label(area,font,"",28,804,815,63,23,Soft);
            reset=Make(area,font,"Reset controls","Reset defaults",863,809,224,56,()=>{draft.Defaults();Sync();});
            revert=Make(area,font,"Revert controls","Revert changes",1099,809,224,56,()=>{draft.Revert();Sync();restoreFocus.Select();});
            save=Make(area,font,"Save controls","Save controls",1335,809,237,56,Save,true);
        }

        private void Save()
        {
            try{draft.Save();Sync();restoreFocus.Select();}
            catch(Exception){
                status.color=new Color(1,.8f,.31f,1);
                status.text="Could not save controls. Previous bindings remain active. Try again or revert.";
            }
        }
        private void Sync()
        {
            bool free=draft.Listening<0 && unlock<0;
            bool dirty=draft.Dirty;
            for(int i=0;i<FlightShortcuts.Count;i++){
                var item=draft.Items[i];
                for(int j=0;j<Columns;j++){
                    if(!slots[i,j])continue;
                    bool listening=draft.Listening==i && draft.Column==j;
                    var device=j==0?null:item.Device(j);
                    bool bound=j==0?item.Keyboard.MainKey!=KeyCode.None:device!=null;
                    slots[i,j].interactable=free;
                    clears[i,j].interactable=free && bound;
                    var label=captions[i,j];
                    label.text=listening?"Listening...":j==0?ShortcutEditor.Caption(item.Keyboard):
                        device==null?"Unbound":device.ButtonName;
                    if(j!=0)((RectTransform)label.transform).sizeDelta=new Vector2(293,device==null || listening?56:30);
                    clears[i,j].GetComponentInChildren<TMP_Text>().color=bound?Color.white:Soft;
                    label.color=listening?Accent:bound?Color.white:Soft;
                }
            }
            reset.interactable=free;
            revert.interactable=save.interactable=free && dirty;
            status.text=draft.Status;
            status.color=draft.Warning?new Color(1,.8f,.31f,1):Accent;
            changes.text=dirty?"Save or revert this page before switching.":"Saved separately from your other settings.";
            block(!free || dirty);
            RefreshDevices();
        }
        private void RefreshDevices()
        {
            pollTime=Time.unscaledTime+.5f;
            var sticks=ReInput.isReady?ReInput.controllers.Joysticks:null;
            int count=0;
            if(sticks!=null)
                for(int i=0;i<sticks.Count;i++)if(sticks[i]!=null && sticks[i].enabled)count++;
            deviceCount.text=count==1?"1 controller detected":count+" controllers detected";
            for(int i=0;i<FlightShortcuts.Count;i++)
                for(int j=1;j<Columns;j++){
                    var label=deviceNames[i,j];
                    if(!label)continue;
                    var device=draft.Items[i].Device(j);
                    if(device==null || (draft.Listening==i && draft.Column==j)){label.text="";continue;}
                    var pilot=GameManager.playerInput;
                    bool ready=pilot==null?device.Match(sticks)!=null:device.Assigned(pilot.controllers.Joysticks)!=null;
                    label.text=ready?device.DeviceName:"Check device / "+device.DeviceName;
                    label.color=ready?Soft:new Color(1,.8f,.31f,1);
                }
        }
        private void LateUpdate()
        {
            if(Time.unscaledTime>=pollTime)RefreshDevices();
            if(draft.Listening>=0){
                draft.Poll(Time.frameCount,Time.unscaledTime);
                if(draft.Listening<0){unlock=Time.frameCount+1;Sync();}
            }else if(unlock>=0 && Time.frameCount>=unlock){
                unlock=-1;Sync();
                if(restoreFocus)restoreFocus.Select();
            }
        }
        private void OnEnable()
        {
            if(draft!=null)Sync();
        }
        private void OnApplicationFocus(bool focused)
        {
            if(!focused && draft!=null && draft.Listening>=0){
                draft.Cancel();
                unlock=-1;
                Sync();
            }
        }
        private void OnDisable()
        {
            if(draft!=null && draft.Listening>=0)draft.Cancel();
            unlock=-1;
        }
    }
}
