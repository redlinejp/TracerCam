using System;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace TracerCam
{
    // Observe the pilot's selection paths. Background scans, weapon guidance
    // and promotion of an existing contact never enter these callbacks.
    internal static class PilotSelections
    {
        static Func<bool> enabled;
        static Action<Aircraft,Unit,bool> accept;
        static Action<string> warn;
        static Action disconnect;

        internal static void Install(Harmony h,Func<bool> active,Action<Aircraft,Unit,bool> selected,Action<string> log)
        {
            Remove();
            enabled=active;accept=selected;warn=log;
            Observe(h,typeof(CombatHUD),"TargetSelect","BeforeFlight","AfterFlight");
            Observe(h,typeof(CombatHUD),"SelectUnit","BeforeMap","AfterMap");

            PluginInfo info;
            if(!Chainloader.PluginInfos.TryGetValue("local.acetargeting",out info) || !info.Instance)return;
            try{
                var api=info.Instance.GetType().GetMethod("SubscribeTargetPicksV1",new[]{typeof(Action<Aircraft,Unit>)});
                if(api==null || api.ReturnType!=typeof(Action)){
                    log("Update AceTargeting for assisted target previews.");
                    return;
                }
                var connect=(Func<Action<Aircraft,Unit>,Action>)Delegate.CreateDelegate(
                    typeof(Func<Action<Aircraft,Unit>,Action>),info.Instance,api);
                disconnect=connect(AfterChoice);
            }catch(Exception error){log("Companion target preview unavailable. "+error.Message);}
        }

        static void Observe(Harmony h,Type type,string name,string before,string after)
        {
            try{
                var prefix=before==null?null:new HarmonyMethod(typeof(PilotSelections),before){priority=Priority.Last};
                var postfix=new HarmonyMethod(typeof(PilotSelections),after){priority=Priority.Last};
                h.Patch(AccessTools.Method(type,name),prefix,postfix);
            }catch(Exception e){warn("Target preview unavailable for "+name+". "+e.Message);}
        }

        internal static void Remove()
        {
            var remove=disconnect;
            disconnect=null;enabled=null;accept=null;warn=null;
            if(remove!=null)remove();
        }

        static Aircraft Pilot(bool map)
        {
            Aircraft ac;
            if(enabled==null || !enabled() || GameManager.gameState!=GameState.SinglePlayer ||
               DynamicMap.mapMaximized!=map || BootHandler.IsBooting ||
               (!map && (!GameManager.flightControlsEnabled || Time.timeScale<=0)) ||
               !GameManager.GetLocalAircraft(out ac) || !ac || ac.disabled || !ac.weaponManager)return null;
            return ac;
        }

        // Native tap and paint insert new units at the front. One paint
        // action produces a single preview of the live group, regardless of size.
        // A different prefix can replace the native action. Its postfix may
        // still run even when no native snapshot was taken.
        struct FlightPick
        {
            internal WeaponManager Manager;
            internal int Count;
        }
        static void BeforeFlight(out FlightPick __state)
        {
            __state=default(FlightPick);
            var ac=Pilot(false);
            if(!ac)return;
            __state.Manager=ac.weaponManager;
            __state.Count=__state.Manager.GetTargetList().Count;
        }
        static void AfterFlight(FlightPick __state)
        {
            if(!__state.Manager)return;
            var ac=Pilot(false);
            if(!ac || ac.weaponManager!=__state.Manager)return;
            var list=ac.weaponManager.GetTargetList();
            if(list.Count>__state.Count)accept(ac,list[0],false);
        }

        static void BeforeMap(Unit __0,out bool __state)
        {
            var ac=Pilot(true);
            __state=ac && __0 && !ac.weaponManager.CheckIsTarget(__0);
        }
        static void AfterMap(Unit __0,bool __state)
        {
            if(!__state)return;
            var ac=Pilot(true);
            if(ac && __0 && ac.weaponManager.CheckIsTarget(__0))accept(ac,__0,true);
        }

        static void AfterChoice(Aircraft plane,Unit choice)
        {
            if(plane && Pilot(false)==plane && choice && !choice.disabled && plane.weaponManager.CheckIsTarget(choice))
                accept(plane,choice,false);
        }
    }
}
