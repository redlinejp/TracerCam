using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TracerCam
{
    // One instance per real Options page. The native inactive template never
    // holds a draft. Each contributor owns its controls and its save routine.
    internal sealed class OptionsHub : MonoBehaviour
    {
        private sealed class Page
        {
            internal string Tab,Module,Section;
            internal RectTransform Switcher;
            internal RectTransform Panel;
            internal readonly IDictionary<string,Delegate> Port=new Dictionary<string,Delegate>();
            internal Button Filter;
            internal bool Dirty {get{return ((Func<bool>)Port["Dirty"])();}}
            internal void Run(string key){((Action)Port[key])();}
            internal string Name {get{return Section??(Module==null?Tab:Module+" controls");}}
        }
        private sealed class Tab
        {
            internal Button Button;
            internal GameObject Underline;
        }
        private readonly List<Page> pages=new List<Page>();
        private readonly Dictionary<string,Tab> tabs=new Dictionary<string,Tab>();
        private readonly List<string> titles=new List<string>();
        private RectTransform root,body,filters;
        private TMP_FontAsset face;
        private string owner;
        private Page current;
        private Button reset,discard,save;
        private TMP_Text status;
        private GameObject modal;
        private Button keep,saveAndLeave;
        private TMP_Text prompt,detail;
        private Action afterConfirm;
        private bool capturing,ready,saving,confirming;
        internal string ActiveTab {get{return current==null?null:current.Tab;}}
        internal bool PreviewVisible {get{return !confirming && root && root.gameObject.activeSelf;}}
        internal bool Pending {get{return pages.Exists(p=>p.Dirty);}}
        internal bool Confirming {get{return confirming;}}

        internal static bool Register(object host,Action<RectTransform,TMP_FontAsset,IDictionary<string,Delegate>> settings,
            FlightShortcuts shortcuts)
        {
            var register=host.GetType().GetMethod("ConnectSettingsV2");
            if(register==null)return false;
            Action<RectTransform,TMP_FontAsset,IDictionary<string,Delegate>> controls=(root,font,callbacks)=>
                ControlSheet.Attach(new MenuSection(root,font,callbacks),shortcuts);
            return (bool)register.Invoke(host,new object[]{FlightShortcuts.Module,settings,controls});
        }

        internal static OptionsHub Create(RectTransform host,TMP_FontAsset font,string name)
        {
            var node=MenuKit.Node(host,name+" options",0,0,1600,974);
            node.pivot=node.anchorMin=node.anchorMax=new Vector2(.5f,.5f);
            node.anchoredPosition=Vector2.zero;
            var hub=node.gameObject.AddComponent<OptionsHub>();
            hub.root=node;hub.face=font;hub.owner=name;
            MenuKit.Paint(node,MenuKit.Ink,true);
            hub.body=MenuKit.Node(node,"Sections",0,0,1600,974);
            hub.Fit();
            return hub;
        }
        internal void Fit()
        {
            if(!root)return;
            var area=((RectTransform)root.parent).rect;
            float s=Mathf.Min(area.width/1600,area.height/974);
            if(s>0)root.localScale=new Vector3(s,s,1);
        }
        private void OnRectTransformDimensionsChange(){Fit();}

        internal MenuSection Add(string name,string module=null,string section=null)
        {
            var page=new Page{Tab=name,Module=module,Section=section};
            if(!titles.Contains(name))titles.Add(name);
            page.Panel=MenuKit.Node(body,page.Name+" panel",0,96,1600,778);
            page.Panel.gameObject.SetActive(false);
            page.Port["Changed"]=(Action)Changed;
            page.Port["Capture"]=(Action<bool>)(value=>{if(page==current){capturing=value;Redraw();}});
            page.Port["OtherBinding"]=(Func<KeyboardShortcut,string,string,string>)((key,button,saved)=>OtherBinding(page,key,button,saved));
            page.Port["Open"]=(Action<string>)(tab=>Open(tab));
            pages.Add(page);
            return new MenuSection(page.Panel,face,page.Port);
        }
        internal void Controls(FlightShortcuts shortcuts)
        {
            var section=Add("Controls",FlightShortcuts.Module);
            ControlSheet.Attach(section,shortcuts);
        }
        // Only delegates cross between plugins. The companion may have loaded
        // before this HUD, or may have been installed without it.
        internal void Contribute(string tab,string module,Action<RectTransform,TMP_FontAsset,IDictionary<string,Delegate>> build,
            Action<IDictionary<string,Delegate>> extend=null,string detail=null)
        {
            var section=Add(tab,module,detail);
            if(extend!=null)extend(section.Port);
            build(section.Root,face,section.Port);
        }
        private string OtherBinding(Page source,KeyboardShortcut key,string button,string saved)
        {
            foreach(var p in pages){
                Delegate find;
                if(p==source || p.Module==null || !p.Port.TryGetValue("Find",out find))continue;
                var result=((Func<KeyboardShortcut,string,string>)find)(key,button);
                if(result!=null)return p.Module+" / "+result;
                if(saved!=null && saved.StartsWith(p.Module+" / ",StringComparison.Ordinal))saved=null;
            }
            return saved;
        }
        // Pages may share a tab while keeping independent save and reset
        // handlers. The single-page case needs no extra navigation.
        private void SectionButtons(string tab)
        {
            var group=pages.FindAll(p=>p.Tab==tab && p.Section!=null);
            if(group.Count<2)return;
            var row=MenuKit.Node(body,tab+" sections",0,96,1600,63);
            row.gameObject.SetActive(false);
            float stride=1556f/group.Count;
            for(int i=0;i<group.Count;i++){
                var p=group[i];
                p.Switcher=row;
                p.Filter=MenuKit.Button(row,face,"Section "+p.Section,p.Section,28+i*stride,0,stride-12,54,()=>Show(p));
                const float scale=714f/778;
                MenuKit.Place(p.Panel,800*(1-scale),160,1600,778);
                p.Panel.localScale=new Vector3(scale,scale,1);
            }
        }
        internal void Finish(float reserved=0)
        {
            MenuKit.Text(body,face,owner,30,13,267,65,34,Color.white);
            float width=Mathf.Min(292,(1260f-reserved-10*(titles.Count-1))/titles.Count);
            int i=0;
            foreach(var title in titles){
                string name=title;
                SectionButtons(name);
                float x=310+i++*(width+10);
                var b=MenuKit.Button(body,face,"Tab "+name,name,x,15,width,61,()=>Open(name));
                var line=MenuKit.Bar(body,name+" active",x,76,width,4,MenuKit.Accent);
                tabs[name]=new Tab{Button=b,Underline=line.gameObject};
            }
            MenuKit.Bar(body,"Menu divider",28,88,1544,2,MenuKit.Control);
            filters=MenuKit.Node(body,"Control filters",0,96,1600,64);
            int count=pages.FindAll(p=>p.Module!=null).Count;
            int index=0;
            foreach(var item in pages){
                if(item.Module==null)continue;
                var p=item;
                if(count==1){
                    MenuKit.Text(filters,face,"Button assignments",30,0,720,58,29,MenuKit.Accent);
                }else{
                    if(index==0)MenuKit.Text(filters,face,"Controls for",30,0,239,58,24,MenuKit.Muted);
                    p.Filter=MenuKit.Button(filters,face,"Controls "+p.Module,p.Module,273+index*214,0,204,54,()=>Show(p));
                }
                index++;
            }
            MenuKit.Bar(body,"Footer divider",28,887,1544,2,MenuKit.Control);
            reset=MenuKit.Button(body,face,"Defaults","",28,901,434,58,Reset);
            status=MenuKit.Text(body,face,"",482,892,504,77,24,MenuKit.Muted,TextAlignmentOptions.Center);
            discard=MenuKit.Button(body,face,"Discard","Discard all edits",1006,901,278,58,()=>Confirm(null));
            save=MenuKit.Button(body,face,"Save changes","Save all changes",1296,901,276,58,()=>Save(),true);
            BuildConfirmation();
            ready=true;
            Show(pages[0]);
            tabs[ActiveTab].Button.Select();
        }
        internal void Open(string tab)
        {
            if(capturing || confirming || tab==ActiveTab)return;
            var next=pages.Find(p=>p.Tab==tab && (p.Module==null ||
                p.Module==(ActiveTab=="Targeting"?"AceTargeting":ActiveTab=="TracerCam"?"TracerCam":owner)));
            Show(next??pages.Find(p=>p.Tab==tab));
        }
        private void Show(Page page)
        {
            if(page==null || capturing || confirming)return;
            if(current!=null && page!=current){
                current.Panel.gameObject.SetActive(false);
                if(current.Switcher && current.Switcher!=page.Switcher)current.Switcher.gameObject.SetActive(false);
            }
            if(page.Switcher)page.Switcher.gameObject.SetActive(true);
            current=page;
            MenuKit.Caption(reset).text="Reset "+(page.Section==null?page.Name:
                char.ToLowerInvariant(page.Name[0])+page.Name.Substring(1));
            page.Panel.gameObject.SetActive(true);
            filters.gameObject.SetActive(page.Module!=null);
            page.Run("Refresh");
            Changed();
        }
        private void Reset()
        {
            if(capturing || confirming)return;
            current.Run("Reset");current.Run("Refresh");Changed();
            Info(current.Dirty?"Defaults selected. Save to apply.":"Already at defaults.",false);
        }
        private void Changed()
        {
            if(!ready || saving)return;
            int count=Redraw();
            Info(count==0?"":count==1?"Unsaved changes in 1 section":"Unsaved changes in "+count+" sections",false);
        }
        private void Info(string text,bool error)
        {
            status.text=text;
            status.color=error?MenuKit.Warning:MenuKit.Accent;
        }
        private int Redraw()
        {
            if(!ready)return 0;
            int count=0;
            var dirty=new HashSet<string>();
            foreach(var page in pages){
                bool changed=page.Dirty;
                if(changed){count++;dirty.Add(page.Tab);}
                if(page.Filter){
                    MenuKit.Choose(page.Filter,current==page,!capturing);
                    MenuKit.Caption(page.Filter).text=(page.Section??page.Module)+(changed?" *":"");
                }
            }
            foreach(var pair in tabs){
                bool selected=pair.Key==ActiveTab;
                MenuKit.Choose(pair.Value.Button,selected,!capturing);
                pair.Value.Underline.SetActive(selected);
                string title=pair.Key==owner?"Settings":pair.Key;
                MenuKit.Caption(pair.Value.Button).text=title+(dirty.Contains(pair.Key)?" *":"");
            }
            reset.interactable=!capturing;
            discard.interactable=save.interactable=!capturing && count>0;
            MenuKit.Caption(save).color=save.interactable?Color.white:MenuKit.Muted;
            return count;
        }
        private bool Failure(Page page,string message)
        {
            saving=false;Show(page);
            Info(message,true);return false;
        }
        internal bool Save()
        {
            if(saving || capturing || confirming)return false;
            saving=true;
            Page active=current;
            bool committed=false;
            var savedInputs=new List<Page>();
            try{
                // Validate the entire set, including bindings on hidden tabs,
                // before the first writer touches its own configuration.
                foreach(var p in pages){
                    active=p;
                    Delegate check;
                    if(!p.Dirty || !p.Port.TryGetValue("Validate",out check))continue;
                    var error=((Func<string>)check)();
                    if(!string.IsNullOrEmpty(error))return Failure(p,error);
                }
                foreach(var p in pages){
                    active=p;
                    if(!p.Dirty)continue;
                    p.Run("Save");
                    if(p.Dirty)throw new InvalidOperationException();
                    if(p.Module!=null)savedInputs.Add(p);
                    else committed=true;
                }
            }catch(Exception){
                // The input pages may exchange a button. Keep those edits
                // together, even if a later config file could not be written.
                bool restored=true;
                for(int i=savedInputs.Count-1;i>=0;i--){
                    try{savedInputs[i].Run("UndoSave");}
                    catch(Exception){restored=false;}
                }
                if(!restored)return Failure(active,"Check your controls. Some buttons\ncouldn’t be restored.");
                return Failure(active,"Could not save "+active.Name+".\n"+(committed?"Other edits were saved. Try again.":"Try again."));
            }finally{saving=false;}
            current.Run("Refresh");
            Redraw();Info("Changes saved.",false);
            return true;
        }
        private void BuildConfirmation()
        {
            var panel=MenuKit.Node(root,"Unsaved changes",0,0,1600,974);
            MenuKit.Paint(panel,MenuKit.Ink,true);
            modal=panel.gameObject;
            MenuKit.Panel(panel,"Confirmation",217,283,1166,408);
            MenuKit.Bar(panel,"Accent",217,283,1166,5,MenuKit.Accent);
            prompt=MenuKit.Text(panel,face,"",266,327,1068,68,37,Color.white);
            detail=MenuKit.Text(panel,face,"",266,408,1068,96,26,MenuKit.Muted);
            keep=MenuKit.Button(panel,face,"Keep editing","Keep editing",266,563,293,68,Cancel);
            MenuKit.Button(panel,face,"Confirm discard","Discard all edits",637,563,323,68,()=>Resolve(false));
            saveAndLeave=MenuKit.Button(panel,face,"Save and leave","Save all and leave",973,563,361,68,()=>Resolve(true),true);
            modal.SetActive(false);
        }
        private void Confirm(Action leave)
        {
            if(confirming || capturing || !Pending)return;
            afterConfirm=leave;confirming=true;
            prompt.text=leave==null?"Discard all edits?":"Save all changes before leaving?";
            var names=new List<string>();
            foreach(var p in pages)if(p.Dirty && !names.Contains(p.Tab))names.Add(p.Tab);
            string tail=names[names.Count-1];
            names.RemoveAt(names.Count-1);
            string scope=names.Count==0?tail:string.Join(", ",names.ToArray())+" and "+tail;
            detail.text="Unsaved changes in"+(scope.Length>48?"\n":" ")+scope;
            saveAndLeave.gameObject.SetActive(leave!=null);
            body.gameObject.SetActive(false);
            modal.transform.SetAsLastSibling();modal.SetActive(true);keep.Select();
        }
        private void Cancel()
        {
            afterConfirm=null;confirming=false;
            modal.SetActive(false);body.gameObject.SetActive(true);
            current.Run("Refresh");Changed();tabs[ActiveTab].Button.Select();
        }
        private void Resolve(bool commit)
        {
            var leave=afterConfirm;Cancel();
            if(commit){if(!Save())return;}
            else{
                foreach(var page in pages)if(page.Dirty)page.Run("Discard");
                current.Run("Refresh");Changed();Info("Changes discarded.",false);
            }
            if(leave!=null)leave();
        }
        internal bool AllowExit(string next,Action leave)
        {
            if(!ready || !root || !root.gameObject.activeSelf)return true;
            if(confirming){Cancel();return false;}
            if(capturing){
                Delegate cancel;
                if(current.Port.TryGetValue("Cancel",out cancel))((Action)cancel)();
                return false;
            }
            if(!Pending)return true;
            if(next==owner+"Tab")return false;
            Confirm(leave);return false;
        }
    }
}
