using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using TMPro;
using ReInput=Rewired.ReInput;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TracerCam
{
    // Prevent a click on Cancel or Clear from being recorded as Mouse 1.
    internal sealed class CaptureAction:MonoBehaviour,IPointerDownHandler
    {
        internal ControlSheet Source;
        public void OnPointerDown(PointerEventData e){Source.SkipFrame=Time.frameCount;}
    }

    internal sealed class ControlSheet : MonoBehaviour
    {
        private const int Columns=3,FirstColumn=414,ColumnStep=390,CellWidth=378;
        private ShortcutEditor draft;
        private MenuSection section;
        private Action<bool> legacyBlock;
        private readonly Button[,] slots=new Button[FlightShortcuts.Count,Columns];
        private readonly TMP_Text[,] deviceNames=new TMP_Text[FlightShortcuts.Count,Columns];
        private readonly TMP_Text[] hints=new TMP_Text[FlightShortcuts.Count];
        private FlightShortcuts shortcuts;
        private TMP_Text status,deviceCount,description;
        private Button clear,cancel,legacySave,legacyRevert,restoreFocus;
        private float pollTime;
        private int unlock=-1,chosen=-1,column;
        internal int SkipFrame=-1;

        internal static void Attach(MenuSection area,FlightShortcuts owner)
        {
            var panel=area.Root.gameObject.AddComponent<ControlSheet>();
            panel.section=area;panel.shortcuts=owner;
            panel.draft=new ShortcutEditor(owner);
            panel.draft.OtherBinding=(Func<KeyboardShortcut,string,string,string>)area.Port["OtherBinding"];
            area.Port["Find"]=(Func<KeyboardShortcut,string,string>)panel.draft.Find;
            area.Port["Cancel"]=(Action)panel.Cancel;
            area.Port["UndoSave"]=(Action)panel.draft.UndoSave;
            area.Bind(()=>panel.draft.Dirty,panel.Save,()=>{panel.chosen=-1;panel.draft.Revert();},panel.draft.Defaults,panel.Sync,panel.draft.Validate);
            panel.Draw();
        }

        // Compatibility surface for the earlier optional controls connector.
        // Only used when the host cannot supply the shared settings session.
        internal static void Build(RectTransform area,TMP_FontAsset face,Action<bool> lockPage,FlightShortcuts owner)
        {
            var panel=area.gameObject.AddComponent<ControlSheet>();
            panel.section=new MenuSection(area,face,new Dictionary<string,Delegate>());
            panel.shortcuts=owner;panel.legacyBlock=lockPage;
            panel.draft=new ShortcutEditor(owner);
            panel.Draw();
            panel.section.Button("Reset controls","Reset controls",28,808,250,56,()=>{panel.draft.Defaults();panel.Sync();});
            panel.legacyRevert=panel.section.Button("Revert controls","Discard edits",1042,808,236,56,()=>{panel.draft.Revert();panel.Sync();});
            panel.legacySave=panel.section.Button("Save controls","Save controls",1290,808,282,56,()=>{
                try{panel.Save();}catch{panel.status.text="Could not save controls. Your edits are still here.";}
            },true);
            panel.Sync();
        }
        private void Draw()
        {
            var area=section;
            deviceCount=area.Text("",974,0,590,56,24,MenuKit.Accent,TextAlignmentOptions.Right);
            area.Text("Action",32,66,364,42,28,MenuKit.Accent);
            string[] headings={"Keyboard or mouse","Controller slot 1","Controller slot 2"};
            for(int j=0;j<Columns;j++)
                area.Text(headings[j],FirstColumn+ColumnStep*j,66,CellWidth,42,28,MenuKit.Accent,TextAlignmentOptions.Center);
            int row=0;
            for(int i=0;i<FlightShortcuts.Count;i++){
                string hint=shortcuts.Description(i);
                if(hint==null)continue;
                int index=i;
                float y=114+74*row++;
                area.Text(FlightShortcuts.Titles[i],32,y-2,364,38,28,Color.white);
                hints[i]=area.Text(hint,32,y+32,378,38,28,MenuKit.Muted);
                for(int j=0;j<Columns;j++){
                    int col=j;
                    string name=(j==0?"Keys ":j==1?"Stick ":"Alternate ")+i;
                    var cell=area.Button(name,"",FirstColumn+ColumnStep*j,y,CellWidth,68,()=>{
                        chosen=index;column=col;restoreFocus=slots[index,col];
                        draft.Begin(index,col,Time.frameCount,Time.unscaledTime);Sync();
                    });
                    slots[i,j]=cell;
                    if(j!=0)deviceNames[i,j]=MenuKit.Text(cell.transform,area.Face,"",6,32,CellWidth-12,38,28,MenuKit.Muted,TextAlignmentOptions.Center);
                }
            }
            if(row<=4){
                area.Text("Input tips",40,345,1340,48,28,MenuKit.Accent);
                area.Text("A keyboard shortcut is optional.",40,402,1450,44,25,MenuKit.Muted);
                area.Text("Use a gamepad or joystick in either slot. Both slots can use the same controller.",40,447,1450,44,25,MenuKit.Muted);
            }
            area.Panel("Binding feedback",28,641,1544,127);
            description=area.Text("",50,652,1030,47,25,Color.white);
            status=area.Text("",50,703,1492,50,24,MenuKit.Accent);
            clear=area.Button("Clear binding","Clear binding",1090,651,248,52,()=>{
                if(chosen<0 || !restoreFocus)return;
                draft.Clear(chosen,column);unlock=-1;Sync();restoreFocus.Select();
            });
            cancel=area.Button("Cancel binding","Cancel",1350,651,198,52,Cancel);
            clear.gameObject.AddComponent<CaptureAction>().Source=this;
            cancel.gameObject.AddComponent<CaptureAction>().Source=this;
        }
        private void Save()
        {
            draft.Save();chosen=-1;Sync();
        }
        private void Cancel()
        {
            if(draft.Listening>=0)draft.Cancel();
            unlock=-1;Sync();
            if(restoreFocus)restoreFocus.Select();
        }
        private void Sync()
        {
            if(!status)return;
            bool free=draft.Listening<0 && unlock<0;
            bool showClear=false;
            for(int i=0;i<FlightShortcuts.Count;i++){
                if(!hints[i])continue;
                hints[i].text=shortcuts.Description(i)??"Unavailable";
                var item=draft.Items[i];
                for(int j=0;j<Columns;j++){
                    bool listening=draft.Listening==i && draft.Column==j;
                    var device=j==0?null:item.Device(j);
                    bool bound=j==0?item.Keyboard.MainKey!=KeyCode.None:device!=null;
                    if(chosen==i && column==j)showClear=bound;
                    var cell=slots[i,j];
                    MenuKit.Choose(cell,listening || (chosen==i && column==j),free);
                    var label=MenuKit.Caption(cell);
                    label.text=listening?"Listening...":j==0?ShortcutEditor.Caption(item.Keyboard):
                        device==null?"Unbound":device.ButtonName;
                    if(j!=0){
                        bool paired=device!=null && !listening;
                        MenuKit.Place((RectTransform)label.transform,5,paired?-2:0,CellWidth-10,paired?38:68);
                    }
                    label.color=listening?MenuKit.Warning:bound?Color.white:MenuKit.Muted;
                }
            }
            clear.gameObject.SetActive(showClear);
            cancel.gameObject.SetActive(draft.Listening>=0);
            description.text=chosen<0?"Use any one of the assigned buttons or keys.":
                FlightShortcuts.Titles[chosen]+"    /    "+(column==0?"Keyboard or mouse":"Controller slot "+column);
            status.text=draft.Status;
            status.color=draft.Warning?MenuKit.Warning:free && draft.Dirty?MenuKit.Good:MenuKit.Accent;
            if(legacyBlock!=null){
                legacyRevert.interactable=legacySave.interactable=free && draft.Dirty;
                legacyBlock(!free || draft.Dirty);
            }else{
                section.Capture(!free);
                section.Changed();
            }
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
                    label.text=ready?device.DeviceName:(device.Match(sticks)==null?"Offline / ":"Unassigned / ")+device.DeviceName;
                    label.color=ready?MenuKit.Muted:new Color(1,.8f,.31f,1);
                }
        }
        private void LateUpdate()
        {
            if(Time.unscaledTime>=pollTime)RefreshDevices();
            if(draft.Listening>=0){
                if(SkipFrame==Time.frameCount)return;
                draft.Poll(Time.frameCount,Time.unscaledTime);
                if(draft.Listening<0){unlock=Time.frameCount+1;Sync();}
            }else if(unlock>=0 && Time.frameCount>=unlock){
                unlock=-1;Sync();
                if(restoreFocus)restoreFocus.Select();
            }
        }
        private void OnEnable(){if(draft!=null)Sync();}
        private void OnApplicationFocus(bool focused)
        {
            if(!focused && draft!=null && draft.Listening>=0)Cancel();
        }
        private void OnDisable()
        {
            if(draft!=null && draft.Listening>=0)draft.Cancel();
            unlock=-1;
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
            var root=MenuKit.Node(parent,"Control center",0,0,1600,974);
            root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
            root.anchoredPosition=Vector2.zero;
            float scale=Mathf.Min(parent.rect.width/1600,parent.rect.height/974);
            if(scale>0)root.localScale=new Vector3(scale,scale,1);
            MenuKit.Paint(root,MenuKit.Ink,true);
            MenuKit.Text(root,face,owner+"    /    Controls",28,14,456,62,32,Color.white);
            var navigation=new Dictionary<string,Button>();
            RectTransform body=null;
            var back=MenuKit.Button(root,face,"Return to settings","Back",1368,18,204,56,()=>{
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
                var next=MenuKit.Node(root,name+" bindings",0,78,1600,896);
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
                    colors.normalColor=pair.Key==name?MenuKit.Blue:MenuKit.Control;
                    colors.disabledColor=pair.Key==name?MenuKit.Blue:MenuKit.Surface;
                    pair.Value.colors=colors;
                }
            };
            if(pages.Count>1){
                int index=0;
                foreach(string id in new[]{"Flightview","AceTargeting","TracerCam"}){
                    if(!pages.ContainsKey(id))continue;
                    string name=id;
                    navigation[name]=MenuKit.Button(root,face,"Controls "+name,name,492+244*index++,18,233,56,()=>show(name));
                }
            }
            try{show(selected);}
            catch{root.gameObject.SetActive(false);UnityEngine.Object.Destroy(root.gameObject);throw;}
            foreach(var child in hidden)if(child)child.SetActive(false);
        }

    }
}
