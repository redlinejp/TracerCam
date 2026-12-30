using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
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
        void ConnectMenu()
        {
            if(!enabled)return;
            ConnectNative();
            PluginInfo plugin;
            if(!Chainloader.PluginInfos.TryGetValue("local.flightview",out plugin) || !plugin.Instance)return;
            try{
                flightview=plugin.Instance;
                bool modern=flightview.GetType().GetMethod("ConnectSettingsV2")!=null;
                BindHud(modern);
                var register=flightview.GetType().GetMethod("ConnectControlPageV1");
                if(register!=null){
                    var draw=new Action<RectTransform,TMP_FontAsset,Action<bool>>(
                        (r,f,lockPage)=>ControlSheet.Build(r,f,lockPage,Shortcuts));
                    var active=new Func<bool>(()=>this && isActiveAndEnabled && HasGrid);
                    hub=(Action<RectTransform,TMP_FontAsset,Button,Action>)register.Invoke(flightview,new object[]{"TracerCam",active,draw});
                    if(modern && !OptionsHub.Register(flightview,BuildCamera,Shortcuts))hub=null;
                }
            }catch(Exception e){Logger.LogWarning("Flightview integration limited. "+e.Message);}
        }
        private void BuildCamera(RectTransform root,TMP_FontAsset font,IDictionary<string,Delegate> port)
        {
            settingsPage=CameraOptions.Embed(this,new MenuSection(root,font,port));
        }
        void DisconnectMenu()
        {
            hub=null;settings=null;hideHud=null;
            gridFrame=null;gridEnabled=null;flightview=null;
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
        public bool ManagesPodInset
        {
            get{return this && isActiveAndEnabled && mode==Mode.Auto && inset.Value &&
                focused && !optionsOpen && !(settings && settings.isActiveAndEnabled) &&
                GameManager.gameState==GameState.SinglePlayer;}
        }
        internal ConfigEntryBase[] Options()
        {
            return new ConfigEntryBase[]{startMode,initialAngle,inset,showCockpitPod,clean,messages,
                launchSeconds,width,top,hold,limit,
                showLaunch,showGuns,showMissiles,showBombs,showNuclear,showObjectives,
                leadSeconds,afterSeconds,nuclearLead,nuclearAfter,objectiveSeconds,
                targetSeconds,verticalLanding,otherLanding,cockpitLanding,
                showTarget,showFlight,showImpact,releaseSide};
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
