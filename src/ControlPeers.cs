using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace TracerCam
{
    // Read-only lookups on capture and save. Do not load other assemblies,
    // bind entries in another mod's file or reserve a disabled mod's buttons.
    internal static class ControlPeers
    {
        internal const string Hud="local.flightview", Target="local.acetargeting", Camera="redlinejp.tracercam";
        private static readonly string[] Ids={Hud,Target,Camera};
        internal static ConfigFile Active(string id)
        {
            PluginInfo info;
            if(Chainloader.PluginInfos.TryGetValue(id,out info) && info.Instance && info.Instance.isActiveAndEnabled)
                return info.Instance.Config;
            return null;
        }

        internal static string Find(ConfigFile self,KeyboardShortcut key,ControllerButton device)
        {
            foreach(var id in Ids){
                var file=Active(id);
                if(file==null || file==self)continue;
                bool nativeOnly=id==Hud && Active(Target)==null;
                string action=Conflict(file,key,device,id==Hud && (nativeOnly || Delegated()),nativeOnly);
                if(action!=null)return (id==Hud?"Flightview":id==Target?"AceTargeting":"TracerCam")+" / "+action;
            }
            return null;
        }

        private static bool Delegated()
        {
            var target=Active(Target);
            PluginInfo host;
            ConfigEntry<KeyboardShortcut> select;
            return target!=null && target.TryGetEntry("Controls","Cycle target",out select) &&
                Chainloader.PluginInfos.TryGetValue(Hud,out host) && host.Instance &&
                host.Instance.GetType().GetMethod("ConnectControlPageV1")!=null;
        }

        internal static string Conflict(ConfigFile file,KeyboardShortcut key,ControllerButton device,bool skipLegacy,bool nativeOnly=false)
        {
            foreach(var entry in file){
                string section=entry.Key.Section,action=entry.Key.Key;
                if(skipLegacy && (action=="Cycle target" || action=="Toggle multi-lock"))continue;
                if(nativeOnly && action=="Follow temporarily")continue;
                if(device==null){
                    if(section!="Controls" || key.MainKey==KeyCode.None)continue;
                    var k=entry.Value as ConfigEntry<KeyboardShortcut>;
                    if(k!=null && ShortcutEditor.SameChord(key,k.Value))return action;
                }else if(section==FlightShortcuts.Primary || section==FlightShortcuts.Secondary){
                    var b=entry.Value as ConfigEntry<string>;
                    if(b!=null && device.Conflicts(ControllerButton.Read(b.Value)))return action;
                }
            }
            return null;
        }
    }
}
