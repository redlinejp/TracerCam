using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TracerCam
{
    public sealed partial class Director
    {
        // This assembly has no Flightview reference. Resolve the optional editor
        // after BepInEx has finished loading both plugins in either order.
        BaseUnityPlugin flightview;
        CameraOptions settingsPage,activePage;
        internal bool optionsOpen;
        Action<RectTransform,TMP_FontAsset,Button,Action> hub;
        internal bool Hosted {get{return hub!=null && HasGrid;}}
        internal void OpenControls(RectTransform panel,TMP_FontAsset font,Button sender,Action closed)
        {
            if(Hosted)hub(panel,font,sender,closed);
            else ControlSheet.Standalone(panel,font,sender,Shortcuts,closed);
        }
        object layout;
        Func<bool> gridEnabled;
        Func<Rect,Rect> gridFrame;

        void ConnectMenu()
        {
            if(!enabled)return;
            ConnectNative();
            PluginInfo plugin;
            if(!Chainloader.PluginInfos.TryGetValue("local.flightview",out plugin) || !plugin.Instance)return;
            try{
                flightview=plugin.Instance;
                var assembly=flightview.GetType().Assembly;
                var page=assembly.GetType("Flightview.FlightviewPage");
                if(page==null || AccessTools.Method(page,"Build")==null)return;
                Hook(page,"Build","AddSettings",false);
                var feedType=assembly.GetType("Flightview.TracerFeed");
                if(feedType==null)return;
                // When the standalone mod is loaded there is only one camera.
                // In particular Stop and Hide must not expose the older built-in feed.
                var other=AccessTools.Method(feedType,"OtherCamera");
                if(other!=null && other.ReturnType==typeof(bool))Hook(feedType,"OtherCamera","OwnFeed",false);
                var data=AccessTools.Property(flightview.GetType(),"Data").GetValue(flightview,null);
                layout=AccessTools.Field(data.GetType(),"Layout").GetValue(data);
                var frameMethod=AccessTools.Method(layout.GetType(),"VideoFrame",new[]{typeof(Rect)});
                var enabledMethod=AccessTools.PropertyGetter(layout.GetType(),"TraceEnabled");
                gridFrame=(Func<Rect,Rect>)Delegate.CreateDelegate(typeof(Func<Rect,Rect>),layout,frameMethod);
                gridEnabled=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),layout,enabledMethod);
                var register=flightview.GetType().GetMethod("ConnectControlPageV1");
                if(register!=null){
                    var draw=new Action<RectTransform,TMP_FontAsset,Action<bool>>(
                        (r,f,lockPage)=>ControlSheet.Build(r,f,lockPage,Shortcuts));
                    var active=new Func<bool>(()=>this && isActiveAndEnabled && HasGrid);
                    hub=(Action<RectTransform,TMP_FontAsset,Button,Action>)register.Invoke(flightview,new object[]{"TracerCam",active,draw});
                }
            }catch(Exception e){Logger.LogWarning("Flightview integration limited. "+e.Message);}
        }
        static void OwnFeed(ref bool __result)
        {
            if(instance && instance.isActiveAndEnabled)__result=true;
        }
        static void AddSettings(MonoBehaviour __instance)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || !__instance)return;
            try{
                var sheet=__instance.transform.Find("Layout editor") as RectTransform;
                if(!sheet || sheet.Find("TracerCam settings"))return;
                if(sheet.Find("TracerCam") && !d.HasGrid)return;
                var options=CameraOptions.Create(d,__instance,sheet);
                d.settingsPage=options;
            }catch(Exception e){d.Logger.LogWarning("Could not add TracerCam settings. "+e.Message);}
        }
        void DisconnectMenu()
        {
            hub=null;settings=null;
            if(settingsPage)settingsPage.Detach();
            if(nativePage)nativePage.Detach();
            if(tab)Destroy(tab.gameObject);
        }
        internal void BeginOptions(CameraOptions sourcePage)
        {
            SuspendCamera();
            activePage=sourcePage;
            optionsOpen=true;
        }
        internal void EndOptions(CameraOptions sourcePage)
        {
            if(activePage!=sourcePage)return;
            activePage=null;
            optionsOpen=false;
        }
        internal bool HasGrid {get{return flightview && flightview.isActiveAndEnabled && gridEnabled!=null && gridFrame!=null;}}
        internal bool OnGrid {get{return HasGrid && gridEnabled();}}
        bool TryGrid(out Rect box)
        {
            box=default(Rect);
            if(!HasGrid || !gridEnabled())return false;
            box=gridFrame(new Rect(0,0,Screen.width,Screen.height));
            return box.width>=3 && box.height>=2;
        }

        internal ConfigEntryBase[] Options()
        {
            return new ConfigEntryBase[]{startMode,initialAngle,inset,showCockpitPod,clean,messages,
                preview,width,top,hold,limit,
                launchPreview,showGuns,showMissiles,showBombs,showNuclear,showObjectives,
                leadSeconds,afterSeconds,nuclearLead,nuclearAfter,objectiveSeconds};
        }
        internal bool Apply(ConfigEntryBase[] entries, object[] values)
        {
            bool auto=Config.SaveOnConfigSet;
            var original=Array.ConvertAll(entries,e=>e.BoxedValue);
            try{
                Config.SaveOnConfigSet=false;
                for(int i=0;i<entries.Length;i++)entries[i].BoxedValue=values[i];
                Config.Save();
                if(!original[1].Equals(initialAngle.Value))angle=initialAngle.Value;
                return true;
            }catch(Exception e){
                for(int i=0;i<entries.Length;i++)entries[i].BoxedValue=original[i];
                Logger.LogWarning("Could not save TracerCam settings. "+e.Message);
                return false;
            }finally{Config.SaveOnConfigSet=auto;}
        }
    }
}
