using System;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TracerCam
{
    // Both routes use the same draft and commit path. When entering from the
    // layout editor, keep its unsaved changes alive without accepting input.
    internal sealed class CameraOptions:MonoBehaviour
    {
        Director owner;
        MonoBehaviour page;
        RectTransform editor,root,content,cameraPanel,eventPanel,returnTo;
        Button launch,original,first,save,cameraTab,eventTab;
        TMP_FontAsset font;
        TMP_Text status,gridText,help,weaponNote,nuclearNote,objectiveNote;
        ConfigEntryBase[] entries;
        object[] draft;
        TMP_Text[] labels;
        Slider[] sliders;
        const int FirstKey=11,Launch=17,Guns=18,Missiles=19,Bombs=20,Nuclear=21,Objectives=22;
        const int Lead=23,After=24,NuclearLead=25,NuclearAfter=26,ObjectiveSeconds=27;
        int listening=-1,listenFrom;
        bool editing,grid,gridAtOpen;
        static readonly Color Ink=new Color(.055f,.093f,.126f,1),Surface=new Color(.09f,.141f,.18f,1);
        static readonly Color Blue=new Color(.055f,.40f,.57f,1),Control=new Color(.127f,.197f,.254f,1);
        static readonly Color Cyan=new Color(.52f,.88f,1,1),Soft=new Color(.74f,.84f,.89f,1);
        static readonly KeyCode[] Modifiers={KeyCode.LeftControl,KeyCode.RightControl,KeyCode.LeftShift,
            KeyCode.RightShift,KeyCode.LeftAlt,KeyCode.RightAlt,KeyCode.LeftCommand,KeyCode.RightCommand};
        static readonly KeyCode[] Keys=((KeyCode[])Enum.GetValues(typeof(KeyCode))).Where(k=>
            k>KeyCode.None && k<KeyCode.Mouse0 && !Modifiers.Contains(k)).Distinct().ToArray();

        internal static CameraOptions Create(Director d,MonoBehaviour host,RectTransform sheet)
        {
            var node=Node(host.transform,"TracerCam options",0,0,1600,910);
            node.anchorMin=node.anchorMax=node.pivot=new Vector2(.5f,.5f);
            node.gameObject.SetActive(false);
            var o=node.gameObject.AddComponent<CameraOptions>();
            o.root=node;o.page=host;o.editor=sheet;o.owner=d;
            o.font=sheet?sheet.GetComponentInChildren<TMP_Text>(true).font:((NativeOptions)host).Face;
            o.entries=d.Options();
            o.labels=new TMP_Text[o.entries.Length];
            o.sliders=new Slider[o.entries.Length];
            var old=sheet?sheet.Find("TracerCam"):null;
            if(old && d.HasGrid)o.original=old.GetComponent<Button>();
            o.Build();
            if(!sheet)return o;
            // The earlier editor leaves a gap after Show alerts. The newer
            // one has its own grid toggle, now available inside this page.
            if(o.original){
                var r=(RectTransform)old;
                o.launch=o.MakeButton(sheet,"TracerCam settings","TracerCam",r.anchoredPosition.x,
                    -r.anchoredPosition.y,r.sizeDelta.x,r.sizeDelta.y,o.Open,true);
                old.gameObject.SetActive(false);
            }else{
                o.launch=o.MakeButton(sheet,"TracerCam settings","TracerCam",868,20,138,50,o.Open,true);
            }
            return o;
        }
        static RectTransform Node(Transform parent,string id,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(id,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=Vector2.up;
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
            return r;
        }
        static Image Fill(RectTransform rect,Color color,bool interactive=false)
        {
            var image=rect.gameObject.AddComponent<Image>();
            image.color=color;image.raycastTarget=interactive;
            return image;
        }
        TMP_Text Text(Transform parent,string text,float x,float y,float w,float h,float size,Color color,
            TextAlignmentOptions alignment=TextAlignmentOptions.Left)
        {
            var label=Node(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            if(font)label.font=font;
            label.fontSize=size;label.fontSizeMin=16;label.fontSizeMax=size;label.enableAutoSizing=true;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.overflowMode=TextOverflowModes.Ellipsis;
            label.alignment=alignment;label.color=color;label.text=text;label.raycastTarget=false;
            return label;
        }
        Button MakeButton(Transform parent,string id,string title,float x,float y,float w,float h,Action action,bool primary=false)
        {
            var r=Node(parent,id,x,y,w,h);
            var b=r.gameObject.AddComponent<Button>();
            b.targetGraphic=Fill(r,Color.white,true);
            var c=b.colors;
            c.normalColor=primary?Blue:Control;
            c.selectedColor=c.highlightedColor=new Color(.18f,.47f,.63f,1);
            c.pressedColor=new Color(.055f,.3f,.41f,1);c.fadeDuration=.07f;
            b.colors=c;
            Text(r,title,7,0,w-14,h,24,Color.white,TextAlignmentOptions.Center);
            b.onClick.AddListener(()=>{listening=-1;action();});
            return b;
        }
        void Column(float x,string title)
        {
            Fill(Node(content,title,x,106,502,686),Surface);
            Text(content,title,x+24,118,455,50,25,Cyan);
            Fill(Node(content,"Divider",x+24,176,454,2),Control);
        }
        void Choice(int id,string name,string caption)
        {
            int y=195+(id>=Launch?id-Launch:id)*98;
            Text(content,caption,52,y,236,66,25,Color.white);
            var b=MakeButton(content,"TC "+name,"",302,y,204,66,()=>{
                if(id==0)draft[id]=(Director.Mode)(((int)(Director.Mode)draft[id]+1)%5);
                else if(id==1)draft[id]=(Director.Angle)(((int)(Director.Angle)draft[id]+1)%3);
                else draft[id]=!(bool)draft[id];
                Refresh();
            });
            if(id==0)first=b;
            labels[id]=b.GetComponentInChildren<TMP_Text>();
        }
        void Range(int id,string name,string caption,int y,float increment)
        {
            var bounds=(AcceptableValueRange<float>)entries[id].Description.AcceptableValues;
            Text(content,caption,573,y,308,40,24,Color.white);
            labels[id]=Text(content,"",885,y,142,40,25,Cyan,TextAlignmentOptions.Right);
            var r=Node(content,"TC "+name,573,y+39,454,45);
            Fill(r,Color.clear,true);
            var track=Node(r,"Track",11,18,432,9);
            Fill(track,Control);
            var fill=Node(track,"Level",0,0,432,9);
            fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;
            fill.offsetMin=fill.offsetMax=Vector2.zero;
            Fill(fill,Cyan);
            var thumb=Node(track,"Adjust",0,0,22,32);
            thumb.pivot=new Vector2(.5f,.5f);
            var handle=Fill(thumb,Color.white,true);
            var s=r.gameObject.AddComponent<Slider>();
            s.targetGraphic=handle;s.fillRect=fill;s.handleRect=thumb;
            s.minValue=bounds.MinValue;s.maxValue=bounds.MaxValue;
            s.onValueChanged.AddListener(v=>{
                listening=-1;
                draft[id]=(float)Math.Round(Mathf.Clamp(Mathf.Round(v/increment)*increment,s.minValue,s.maxValue),3);
                Refresh();
            });
            sliders[id]=s;
        }
        void Binding(int i,string caption)
        {
            int y=195+i*98;
            Text(content,caption,1094,y,206,66,25,Color.white);
            var button=MakeButton(content,"TC Key "+i,"",1302,y,246,66,()=>{
                listening=i;listenFrom=Time.frameCount+1;Refresh();
            });
            labels[FirstKey+i]=button.GetComponentInChildren<TMP_Text>();
        }
        void Build()
        {
            Fill(root,Ink,true);
            Text(root,"TracerCam",28,13,270,74,42,Color.white);
            cameraTab=MakeButton(root,"TC Camera","Camera",312,20,211,58,()=>SelectPanel(false));
            eventTab=MakeButton(root,"TC Events","Events",532,20,211,58,()=>SelectPanel(true));
            MakeButton(root,"TC Defaults","Reset defaults",896,20,234,58,Defaults);
            MakeButton(root,"TC Back","Back",1146,20,159,58,Back);
            save=MakeButton(root,"TC Save","Save settings",1321,20,251,58,Save,true);
            cameraPanel=content=Node(root,"Camera and shortcuts",0,0,1600,910);
            Column(28,"CAMERA");
            Choice(0,"Start mode","Start mode");
            Choice(1,"Angle","Starting angle");
            Choice(2,"Display","Display");
            Choice(3,"Cockpit","Pod in cockpit");
            Choice(4,"Clean","Clean full screen");
            Choice(5,"Feedback","Shortcut feedback");
            Column(549,"TIMING AND WINDOW");
            Range(6,"Preview","Launch preview",190,.25f);
            Range(9,"Impact","Manual impact hold",297,.05f);
            Range(10,"Timeout","Missile timeout",404,1f);
            Range(7,"Width","Window width",511,.01f);
            Range(8,"Margin","Top margin",618,.005f);
            if(original){
                gridText=MakeButton(content,"TC Grid","",573,719,454,50,()=>{grid=!grid;Refresh();})
                    .GetComponentInChildren<TMP_Text>();
            }else Text(content,owner.OnGrid?"Placement follows the Flightview grid.":"Window size follows the 3:2 display.",573,715,454,46,23,Soft);
            Column(1070,"KEYBOARD SHORTCUTS");
            Binding(0,"Display");Binding(1,"Mode");Binding(2,"Angle");
            Binding(3,"Slow motion");Binding(4,"Stop");Binding(5,"Cockpit pod");
            eventPanel=content=Node(root,"Event choices",0,0,1600,910);
            Column(28,"AUTO EVENTS");
            Choice(Launch,"Launch","Weapon view");
            Choice(Guns,"Guns","Guns and cannons");
            Choice(Missiles,"Missiles","Missiles and rockets");
            Choice(Bombs,"Bombs","Bombs");
            Choice(Nuclear,"Nuclear","Nuclear weapons");
            Choice(Objectives,"Objectives","Objectives");
            Column(549,"EVENT TIMING");
            Range(Lead,"Lead","Before impact",190,.25f);
            Range(After,"After","After impact",297,.25f);
            Range(NuclearLead,"NuclearLead","Before detonation",404,.25f);
            Range(NuclearAfter,"NuclearAfter","After detonation",511,.25f);
            Range(ObjectiveSeconds,"ObjectiveSeconds","Objective view",618,.25f);
            Text(content,"These times follow game speed.",573,715,454,46,23,Soft);
            Column(1070,"AUTO PIP");
            weaponNote=Note(195,"Your weapons");
            nuclearNote=Note(399,"Nuclear detonations");
            objectiveNote=Note(596,"Mission objectives");
            status=Text(root,"",28,802,1544,47,24,Cyan);
            help=Text(root,"",28,850,1544,42,23,Soft);
        }
        TMP_Text Note(int y,string title)
        {
            Text(content,title,1094,y,454,44,26,Color.white);
            return Text(content,"",1094,y+51,454,135,23,Soft,TextAlignmentOptions.TopLeft);
        }
        void SelectPanel(bool events)
        {
            cameraPanel.gameObject.SetActive(!events);
            eventPanel.gameObject.SetActive(events);
            var palette=cameraTab.colors;
            palette.normalColor=events?Control:Blue;cameraTab.colors=palette;
            palette.normalColor=events?Blue:Control;eventTab.colors=palette;
            listening=-1;
            Refresh();
            if(events)labels[Launch].GetComponentInParent<Button>().Select();
            else first.Select();
        }

        internal bool OpenFromTab()
        {
            if(editing)return true;
            if(!page || !page.isActiveAndEnabled)return false;
            Open();
            return editing;
        }
        internal void ReturnToLayout()
        {
            if(editor && editing)Close();
        }
        void Open()
        {
            if(!owner || !owner.isActiveAndEnabled || editing)return;
            draft=Array.ConvertAll(entries,e=>e.BoxedValue);
            gridAtOpen=grid=owner.OnGrid;
            if(original){
                var session=HarmonyLib.AccessTools.Field(page.GetType(),"Session").GetValue(page);
                var field=HarmonyLib.AccessTools.Field(session.GetType(),"Draft");
                var layout=field!=null?field.GetValue(session):HarmonyLib.AccessTools.Property(session.GetType(),"Draft").GetValue(session,null);
                gridAtOpen=grid=(bool)HarmonyLib.AccessTools.Property(layout.GetType(),"TraceEnabled").GetValue(layout,null);
            }
            if(editor){
                returnTo=editor.gameObject.activeSelf?editor:page.transform.Find("Flightview controls") as RectTransform;
                if(!returnTo || !returnTo.gameObject.activeSelf)return;
            }
            owner.BeginOptions(this);
            editing=true;
            if(editor){
                page.enabled=false;
                returnTo.gameObject.SetActive(false);
            }
            gameObject.SetActive(true);Fit();
            SelectPanel(false);
        }
        void Fit()
        {
            if(!root)return;
            var rect=((RectTransform)root.parent).rect;
            float scale=Mathf.Min(rect.width/1600,rect.height/910);
            if(scale>0)root.localScale=new Vector3(scale,scale,1);
        }
        void OnRectTransformDimensionsChange(){Fit();}
        void Back()
        {
            if(editor){Close();return;}
            var menu=GetComponentInParent<SettingsMenu>();
            if(menu)menu.CloseSettingsMenu();
        }
        void Close()
        {
            if(!editing)return;
            editing=false;
            if(owner)owner.EndOptions(this);
            listening=-1;
            if(returnTo)returnTo.gameObject.SetActive(true);
            if(page && editor)page.enabled=true;
            if(gameObject.activeSelf)gameObject.SetActive(false);
            if(launch && launch.isActiveAndEnabled)launch.Select();
        }
        void OnDisable()
        {
            // The game's own Back button or another tab destroys this page.
            // Do not activate children while the parent is shutting down.
            if(editing && owner)owner.EndOptions(this);
            editing=false;
            listening=-1;
        }
        internal void Detach()
        {
            Close();
            if(original)original.gameObject.SetActive(true);
            if(launch)Destroy(launch.gameObject);
            Destroy(gameObject);
        }
        void Defaults()
        {
            draft=Array.ConvertAll(entries,e=>e.DefaultValue);
            grid=!original && owner.OnGrid;
            Refresh();
        }
        void Save()
        {
            if(listening>=0)return;
            if(!owner.Apply(entries,draft)){
                status.text="Could not save. Your changes are still here.";
                return;
            }
            if(!editor){
                Refresh();
                status.text="Settings saved. Start mode applies to your next aircraft.";
                return;
            }
            if(original && grid!=gridAtOpen)original.onClick.Invoke();
            Close();
        }
        static string KeyName(KeyCode key)
        {
            return key.ToString().Replace("Control","Ctrl").Replace("Left","Left ").Replace("Right","Right ").Trim();
        }
        static string Shortcut(KeyboardShortcut binding)
        {
            string chord=string.Join(" + ",binding.Modifiers.Concat(new[]{binding.MainKey}).Select(KeyName).ToArray());
            if(chord.Length>19)chord=chord.Replace("Right ","R").Replace("Left ","L").Replace(" + ","+");
            return chord;
        }
        string Duration(int id){return ((float)draft[id]).ToString("0.##")+" s";}
        string Timing(int before,int after)
        {
            if((float)draft[before]==0 && (float)draft[after]==0)return "No impact view at zero duration.";
            if((float)draft[before]==0)return "At impact for "+Duration(after)+".";
            if((float)draft[after]==0)return "Up to "+Duration(before)+" before impact.";
            return Duration(before)+" before, "+Duration(after)+" after.";
        }
        void RefreshEvents()
        {
            bool launch=(bool)draft[Launch];
            labels[Launch].text=launch?"Launch and impact":"Impact only";
            for(int i=Guns;i<=Objectives;i++)labels[i].text=(bool)draft[i]?"On":"Off";
            for(int i=Lead;i<=ObjectiveSeconds;i++){
                sliders[i].SetValueWithoutNotify((float)draft[i]);
                labels[i].text=Duration(i);
            }
            bool weapons=(bool)draft[Guns] || (bool)draft[Missiles] || (bool)draft[Bombs];
            weaponNote.text=weapons?
                (launch?"Show launch and final approach.":"Track the final approach.")+"\n"+
                Timing(Lead,After)+"\nNearby hits share one view.":
                "All conventional weapons are off.";
            nuclearNote.text=(bool)draft[Nuclear]?
                "Watch detonations on either side.\n"+Timing(NuclearLead,NuclearAfter):
                "Nuclear views are off.";
            objectiveNote.text=(bool)draft[Objectives]?
                "Show a new mission target or\nroute step for "+Duration(ObjectiveSeconds)+".":
                "Objective views are off.";
        }
        void Refresh()
        {
            labels[0].text=draft[0].ToString();labels[1].text=draft[1].ToString();
            labels[2].text=(bool)draft[2]?"PIP window":"Full screen";
            for(int i=3;i<6;i++)labels[i].text=(bool)draft[i]?"On":"Off";
            for(int i=6;i<11;i++){
                float v=(float)draft[i];
                var s=sliders[i];
                s.SetValueWithoutNotify(v);
                bool percent=i==7 || i==8;
                s.interactable=!percent || !grid;
                labels[i].text=percent?(grid?"HUD grid":(v*100).ToString("0.#")+"%"):
                    v>0?v.ToString("0.##")+" s":i==6?"Full shot":"Skip";
            }
            RefreshEvents();
            if(gridText)gridText.text=grid?"Use Flightview grid   On":"Use Flightview grid   Off";
            for(int i=0;i<6;i++)
                labels[FirstKey+i].text=i==listening?"Press a key":Shortcut((KeyboardShortcut)draft[FirstKey+i]);
            save.interactable=listening<0;
            help.text=eventPanel.gameObject.activeSelf?
                "Before impact is an estimate. Set it to zero to start at impact. Back discards unsaved changes.":
                "Back discards unsaved changes. Select a shortcut and press a key combination to change it.";
            status.text=listening>=0?"Press your new shortcut. Backspace cancels the change.":
                eventPanel.gameObject.activeSelf?
                "Events apply to Auto in the PIP window. Use Camera to change the start mode and display.":
                grid && !original?"Flightview controls window size and position. Edit the grid under Flightview > TracerCam.":
                grid?"The 3:2 window fits inside the grid panel. Use Save layout in Flightview to keep grid changes.":
                gridAtOpen?"After saving settings, use Save layout in Flightview to turn off grid placement.":
                "Start mode applies to your next aircraft. Hiding the cockpit pod keeps event views visible.";
        }
        internal void Capture(KeyCode key,KeyCode[] modifiers)
        {
            if(listening<0 || key==KeyCode.None || Modifiers.Contains(key))return;
            int i=listening;
            listening=-1;
            if(key==KeyCode.Escape || key==KeyCode.Backspace){Refresh();return;}
            var shortcut=new KeyboardShortcut(key,modifiers);
            bool reserved=owner.Reserved(shortcut);
            bool inUse=Enumerable.Range(0,6).Any(n=>n!=i && shortcut.Equals((KeyboardShortcut)draft[FirstKey+n]));
            if(!reserved && !inUse)draft[FirstKey+i]=shortcut;
            Refresh();
            if(reserved || inUse)status.text=Shortcut(shortcut)+" is already used by "+(reserved?"Flightview":"TracerCam")+". Select a different shortcut.";
        }
        void Update()
        {
            if(listening<0 || Time.frameCount<listenFrom || !Input.anyKeyDown)return;
            foreach(var key in Keys)
                if(Input.GetKeyDown(key)){Capture(key,Modifiers.Where(k=>Input.GetKey(k)).ToArray());break;}
        }
    }
}
