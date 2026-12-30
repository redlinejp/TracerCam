using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TracerCam
{
    // Standalone and hosted views use the same editor. Only an explicit save
    // writes these settings. Grid placement belongs to the HUD draft.
    internal sealed partial class CameraOptions:MonoBehaviour
    {
        const int StartMode=0,Angle=1,Inset=2,Pod=3,Clean=4,Feedback=5;
        const int Preview=6,Width=7,Margin=8,Hold=9,Timeout=10;
        const int Launch=11,Guns=12,Missiles=13,Bombs=14,Nuclear=15,Objectives=16;
        const int Lead=17,After=18,NuclearLead=19,NuclearAfter=20,ObjectiveSeconds=21;
        const int TargetSeconds=22,Vertical=23,Other=24,CockpitLanding=25;
        const int TargetShot=26,FlightShot=27,ImpactShot=28,Side=29,Count=30;
        Director owner;
        MenuSection section;
        ConfigEntryBase[] entries;
        object[] draft;
        readonly Button[] choices=new Button[Count],tabs=new Button[4];
        readonly MenuSection[] groups=new MenuSection[4];
        readonly TMP_Text[] labels=new TMP_Text[Count];
        readonly Slider[] sliders=new Slider[Count];
        MenuSection landing;
        bool onLanding;
        TMP_Text landingHint,landingSummary;
        Button landingButton;
        int group;
        Button place,useGrid;
        TMP_Text placement;
        OptionsHub standalone;
        MonoBehaviour page;
        RectTransform editor;
        Button original,launch;
        bool legacyGrid,initialGrid;
        bool Linked {get{return section.Port.ContainsKey("OnGrid");}}
        bool Gridded {get{return Linked?((Func<bool>)section.Port["OnGrid"])():legacyGrid;}}
        bool IsOn(int index){return (bool)draft[index];}
        float ValueAt(int index){return (float)draft[index];}
        bool Dirty()
        {
            if(original && legacyGrid!=initialGrid)return true;
            for(int i=0;i<draft.Length;i++)if(!draft[i].Equals(entries[i].BoxedValue))return true;
            return false;
        }
        void Reload()
        {
            draft=Array.ConvertAll(entries,e=>e.BoxedValue);
            legacyGrid=initialGrid;
        }
        void Defaults()
        {
            draft=Array.ConvertAll(entries,e=>e.DefaultValue);
            if(original)legacyGrid=false;
        }
        void Save()
        {
            if(!owner || !owner.Apply(entries,draft))throw new InvalidOperationException("TracerCam settings could not be written.");
            if(original && legacyGrid!=initialGrid){original.onClick.Invoke();initialGrid=legacyGrid;}
            Reload();
        }
        internal static CameraOptions Embed(Director d,MenuSection section)
        {
            var options=section.Root.gameObject.AddComponent<CameraOptions>();
            options.owner=d;options.section=section;
            options.entries=d.Options();
            options.Reload();
            options.Build();
            section.Bind(options.Dirty,options.Save,options.Reload,options.Defaults,options.Refresh);
            return options;
        }
        internal static CameraOptions Create(Director d,MonoBehaviour host,RectTransform sheet)
        {
            var face=sheet?sheet.GetComponentInChildren<TMP_Text>(true).font:((NativeOptions)host).Face;
            var hub=OptionsHub.Create((RectTransform)host.transform,face,"TracerCam");
            hub.gameObject.SetActive(false);
            var options=Embed(d,hub.Add("TracerCam"));
            options.standalone=hub;options.editor=sheet;options.page=host;
            hub.Controls(d.Shortcuts);
            if(sheet)options.ConnectLegacy(sheet,face);
            hub.Finish();
            return options;
        }
        // Keep the return route for an older Flightview without the shared tabs.
        void ConnectLegacy(RectTransform sheet,TMP_FontAsset font)
        {
            var old=sheet.Find("TracerCam") as RectTransform;
            if(old && owner.HasGrid)original=old.GetComponent<Button>();
            var pos=original?old.anchoredPosition:new Vector2(868,-20);
            var size=original?old.sizeDelta:new Vector2(138,50);
            launch=MenuKit.Button(sheet,font,"TracerCam settings","TracerCam",pos.x,-pos.y,size.x,size.y,()=>OpenFromTab(),true);
            if(original)old.gameObject.SetActive(false);
            MenuKit.Button(standalone.transform.Find("Sections"),font,"TC Back","Back to layout",1240,15,330,61,
                ()=>{if(standalone.AllowExit(null,ReturnToLayout))ReturnToLayout();});
        }
        internal bool OpenFromTab()
        {
            if(!standalone || !page || !owner || !owner.isActiveAndEnabled)return false;
            if(standalone.gameObject.activeSelf)return true;
            if(!page.isActiveAndEnabled)return false;
            initialGrid=legacyGrid=owner.OnGrid;
            if(original){
                var session=HarmonyLib.AccessTools.Field(page.GetType(),"Session").GetValue(page);
                var field=HarmonyLib.AccessTools.Field(session.GetType(),"Draft");
                var layout=field!=null?field.GetValue(session):HarmonyLib.AccessTools.Property(session.GetType(),"Draft").GetValue(session,null);
                initialGrid=legacyGrid=(bool)HarmonyLib.AccessTools.Property(layout.GetType(),"TraceEnabled").GetValue(layout,null);
            }
            if(editor){editor.gameObject.SetActive(false);page.enabled=false;}
            standalone.gameObject.SetActive(true);
            standalone.Open("TracerCam");
            Refresh();
            return true;
        }
        internal void ReturnToLayout()
        {
            if(!standalone || !editor || !standalone.gameObject.activeSelf)return;
            standalone.gameObject.SetActive(false);
            editor.gameObject.SetActive(true);
            if(page)page.enabled=true;
            if(launch)launch.Select();
        }
        void OnEnable(){if(owner)owner.BeginOptions(this);}
        void OnDisable()
        {
            running=false;
            if(playing && play && playhead)Playback(false);
            if(owner)owner.EndOptions(this);
        }
        internal void Detach()
        {
            ReturnToLayout();
            if(original)original.gameObject.SetActive(true);
            if(launch)Destroy(launch.gameObject);
            if(standalone)Destroy(standalone.gameObject);
        }
        void Build()
        {
            BuildPreview();
            section.Panel("Camera settings",784,0,788,778);
            string[] names={"Camera","Events","Timing","Timeline"};
            int[] order={0,2,3,1};
            for(int i=0;i<tabs.Length;i++){
                int index=i;
                tabs[i]=section.Button("TC "+names[i],names[i],806+order[i]*188,20,180,58,()=>{
                    group=index;onLanding=false;Refresh();
                });
                groups[i]=section.Group("TC "+names[i]+" panel",806,90,744,676);
            }
            BuildTimeline();
            var c=groups[0];
            Choice(c,StartMode,"Start mode","Startup mode",0);
            Choice(c,Angle,"Angle","Weapon camera angle",58);
            Choice(c,Inset,"Display","Camera display",116);
            Choice(c,Pod,"Cockpit","Cockpit target preview",174);
            Choice(c,Clean,"Clean","Hide HUD in full screen",232);
            Choice(c,Feedback,"Feedback","Show shortcut feedback",290);
            landingButton=c.Button("TC Landing","Landing camera",0,350,314,54,()=>{
                onLanding=true;Refresh();choices[Vertical].Select();
            });
            landingSummary=c.Text("",330,350,414,54,25,MenuKit.Muted,TextAlignmentOptions.Right);
            placement=c.Text("",0,412,202,54,25,MenuKit.Accent);
            useGrid=c.Button("TC Grid","Place on HUD grid",212,412,288,54,()=>{
                if(Linked)((Action<bool>)section.Port["UseGrid"])(!Gridded);
                else legacyGrid=!legacyGrid;
                Edit();
            });
            place=c.Button("TC Place","Position on HUD",510,412,234,54,()=>((Action)section.Port["Position"])());
            Range(c,Width,"Width","Window width",478,.01f);
            Range(c,Margin,"Margin","Top margin",572,.005f);
            landing=section.Group("TC Landing panel",806,90,744,676);
            landing.Text("Landing camera",0,0,464,58,30,MenuKit.Accent);
            landing.Button("TC Back to camera","Back to camera",478,0,266,58,()=>{
                onLanding=false;Refresh();landingButton.Select();
            });
            landing.Text("In Auto, show the landing view until touchdown.",0,78,744,48,25,MenuKit.Muted);
            Choice(landing,Vertical,"Vertical","VTOLs and helicopters",152);
            Choice(landing,Other,"Other","Other aircraft",224);
            Choice(landing,CockpitLanding,"Cockpit landing","Also show in cockpit",296);
            landing.Text("Nuclear Option",0,398,744,56,28,MenuKit.Accent);
            landingHint=landing.Text("",0,458,744,108,25,Color.white);
            landing.Text("These switches only affect TracerCam.",0,596,744,56,24,MenuKit.Muted);
            var events=groups[1];
            events.Text("When to show the camera",0,0,740,56,29,MenuKit.Accent);
            events.Button("TC Edit timeline","Choose camera scenes",0,64,744,54,OpenTimeline);
            Choice(events,Guns,"Guns","Guns and tracers",136);
            Choice(events,Missiles,"Missiles","Missiles and rockets",208);
            Choice(events,Bombs,"Bombs","Bombs",280);
            Choice(events,Nuclear,"Nuclear","Nuclear detonations",352);
            Choice(events,Objectives,"Objectives","Show new objectives",424);
            events.Text("These events open the camera in Auto mode.",0,534,740,48,26,MenuKit.Muted);
            events.Button("TC Edit timing","Adjust timing",0,600,320,56,()=>{group=2;Refresh();});
            var t=groups[2];
            Range(t,TargetSeconds,"Target preview","Target preview",0,.25f);
            Range(t,Preview,"Preview","Launch view duration",70,.05f);
            Range(t,Lead,"Lead","Before impact",140,.25f);
            Range(t,After,"After","After impact",210,.25f);
            Range(t,NuclearLead,"Nuclear lead","Before nuclear blast",280,.25f);
            Range(t,NuclearAfter,"Nuclear hold","After nuclear blast",350,.25f);
            Range(t,ObjectiveSeconds,"Objective duration","Time on new objectives",420,.25f);
            t.Text("Full screen or Missiles, Guns and Impacts",0,490,744,44,28,MenuKit.Accent);
            Range(t,Hold,"Impact","Time after impact",536,.05f);
            Range(t,Timeout,"Timeout","Max missile tracking time",606,1f);
        }
        void Choice(MenuSection s,int index,string id,string label,float y)
        {
            s.Text(label,0,y,421,54,26,Color.white);
            choices[index]=s.Button("TC "+id,"",430,y,314,54,()=>{
                if(index==StartMode)draft[index]=(Director.Mode)(((int)(Director.Mode)draft[index]+1)%5);
                else if(index==Angle)draft[index]=(Director.Angle)(((int)(Director.Angle)draft[index]+1)%3);
                else draft[index]=!IsOn(index);
                Edit();
            });
        }
        void Range(MenuSection s,int index,string id,string label,float y,float step)
        {
            bool timing=s==groups[2];
            int line=timing?30:36;
            s.Text(label,0,y,452,line,25,Color.white);
            labels[index]=s.Text("",460,y,284,line,25,MenuKit.Accent,TextAlignmentOptions.Right);
            var slider=sliders[index]=MenuKit.Track(s.Root,"TC "+id,0,y+(timing?22:35),744);
            var bounds=(AcceptableValueRange<float>)entries[index].Description.AcceptableValues;
            slider.minValue=bounds.MinValue;slider.maxValue=bounds.MaxValue;
            slider.onValueChanged.AddListener(value=>{
                draft[index]=Mathf.Clamp(Mathf.Round(value/step)*step,slider.minValue,slider.maxValue);
                if(index==Lead || index==After)sample=0;
                if(index==NuclearLead || index==NuclearAfter)sample=1;
                if(index==ObjectiveSeconds)sample=2;
                Edit();
            });
        }
        void Edit(){Refresh();section.Changed();}
        string Value(int i)
        {
            if(i==StartMode || i==Angle || i==Side)return draft[i].ToString();
            if(i==Inset)return IsOn(i)?"Window":"Full screen";
            if(choices[i])return IsOn(i)?"On":"Off";
            float f=ValueAt(i);
            if(i==Width || i==Margin)return (100*f).ToString("0.#")+"%";
            if(i==TargetSeconds && f==0)return "Off";
            if(i==Hold && f==0)return "Skip";
            return f.ToString("0.##")+(i==TargetSeconds || i==Hold || i==Timeout?" s real time":" s game time");
        }
        void Refresh()
        {
            for(int i=0;i<tabs.Length;i++){
                MenuKit.Choose(tabs[i],group==i);
                groups[i].Root.gameObject.SetActive(group==i && !onLanding);
            }
            landing.Root.gameObject.SetActive(onLanding);
            landingSummary.text=IsOn(Vertical)?(IsOn(Other)?"All aircraft":"VTOLs and helicopters"):
                (IsOn(Other)?"Other aircraft only":"Off");
            landingHint.text=PlayerSettings.landingCam==0 ?
                "Turn on the landing camera in Nuclear Option\nto see the live video." :
                PlayerSettings.landingCam==1 ?
                "The game allows VTOLs and helicopters.\nChoose all aircraft in the game’s settings\nto include the other types." :
                "All aircraft can show the landing view with\na working camera and the landing gear down.";
            bool grid=Gridded;
            bool window=IsOn(Inset);
            for(int i=0;i<entries.Length;i++){
                if(choices[i]){
                    MenuKit.Caption(choices[i]).text=Value(i);
                    MenuKit.Choose(choices[i],i>Angle && i!=Side && IsOn(i));
                }else if(sliders[i]){
                    bool sized=i==Width || i==Margin;
                    sliders[i].interactable=!sized || (window && !grid);
                    sliders[i].SetValueWithoutNotify(ValueAt(i));
                    labels[i].text=sliders[i].interactable?Value(i):window?"HUD grid":"Full screen";
                }
            }
            placement.text=window?grid?"HUD grid":"Corner":"Full screen";
            useGrid.gameObject.SetActive(Linked || original);
            MenuKit.Caption(useGrid).text=grid?"Use corner position":"Place on HUD grid";
            MenuKit.Choose(useGrid,false,window);
            place.gameObject.SetActive(Linked);
            MenuKit.Choose(place,false,window);
            bool editing=group==Timeline && !onLanding;
            previewPanel.Root.gameObject.SetActive(!editing);
            boardPanel.Root.gameObject.SetActive(editing);
            if(editing){Playback(false);RefreshTimeline();}
            else{running=false;DrawPreview();}
        }
    }
}
