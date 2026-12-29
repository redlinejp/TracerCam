using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyVersion("0.5.1.0")]
[assembly: AssemblyCompany("redline_jp")]
[assembly: AssemblyProduct("TracerCam")]

namespace TracerCam
{
    [BepInPlugin(Id, "TracerCam", "0.5.1")]
    public sealed partial class Director : BaseUnityPlugin
    {
        const string Id="redlinejp.tracercam";
        internal enum Mode { Off, Auto, Missiles, Guns, Impacts }
        internal enum Angle { Chase, Side, Overhead }
        enum Phase { Idle, Gun, Missile, Impact }
        static Director instance;
        Harmony hooks;
        Mode mode;
        Angle angle;
        Phase phase;
        Aircraft host;
        CameraBaseState source;
        Missile missile;
        BulletSim.Bullet round;
        GlobalPosition point;
        Vector3 forward, right;
        float started, next, noteUntil;
        string note;
        bool shown;
        internal FlightShortcuts Shortcuts {get;private set;}
        bool focused=true;
        ConfigEntry<bool> messages, clean;
        ConfigEntry<Mode> startMode;
        ConfigEntry<Angle> initialAngle;
        Aircraft lastPlane;
        ConfigEntry<float> hold, limit;
        readonly float[] rates={1,.5f,.25f,.1f};
        int rate;
        float originalSpeed, ownedSpeed;

        void Awake()
        {
            ConfigureInset();
            ConfigureEvents();
            Shortcuts=new FlightShortcuts(Config){Reserved=(key,button)=>ControlPeers.Find(Config,key,button)};
            startMode=Config.Bind("Camera","Start mode",Mode.Auto,"Tracking mode on taking control of a new aircraft in single-player.");
            initialAngle=Config.Bind("Camera","Angle",Angle.Chase,"Starting camera angle for each new aircraft.");
            clean=Config.Bind("Camera","Clean view",true,"Hide native flight overlays during full-screen shots.");
            messages=Config.Bind("Camera","Show shortcuts feedback",true,"Brief status on keypress only.");
            hold=Config.Bind("Camera","Impact seconds",1.65f,new ConfigDescription("Real seconds at the impact. Zero skips impacts.",new AcceptableValueRange<float>(0,6)));
            limit=Config.Bind("Camera","Missile timeout",30f,new ConfigDescription("Maximum real seconds away from the aircraft.",new AcceptableValueRange<float>(3,120)));
            hooks=new Harmony(Id);
            try {
                Hook(typeof(BulletSim),"AddBullet","Launched",false);
                Hook(typeof(GameManager),"SetGameState","Leaving",true);
                Hook(typeof(Missile),"StartMissile","Released",false);
                Hook(typeof(Missile),"Detonate","Explosion",true);
                Hook(typeof(CameraStateManager),"LateUpdate","Compose",false);
                HookWeapons();
                Hook(typeof(MushroomCloud),"Start","CloudStarted",false);
                instance=this;
            } catch(Exception ex) {
                hooks.UnpatchSelf();
                Logger.LogError("Camera unavailable on this build. "+ex);
                enabled=false;
            }
        }
        void Hook(Type type,string method,string callback,bool before)
        {
            var handler=new HarmonyMethod(typeof(Director),callback){priority=Priority.Last};
            hooks.Patch(AccessTools.Method(type,method),before?handler:null,before?null:handler);
        }
        static void Leaving(GameState __0)
        {
            if(instance && __0!=GameState.SinglePlayer) instance.Stop();
        }
        void OnDisable(){ Stop(); }
        void OnDestroy(){ DisconnectMenu(); instance=null; Stop(); if(hooks!=null)hooks.UnpatchSelf(); }
        void OnApplicationFocus(bool focus)
        {
            focused=focus;
            if(!focus){
                if(Shortcuts!=null)Shortcuts.Sample(false,Time.frameCount);
                SuspendCamera();
            }
        }
        void Fail(Exception e){ Stop(); Logger.LogError(e); enabled=false; }

        static bool Flying(out Aircraft ac)
        {
            ac=null;
            return GameManager.gameState==GameState.SinglePlayer && Time.timeScale>0 &&
                GameManager.flightControlsEnabled && !DynamicMap.mapMaximized &&
                !(CameraControlUI.i && CameraControlUI.i.isOpen) &&
                GameManager.GetLocalAircraft(out ac) && ac && !ac.disabled;
        }
        static bool Available(CameraStateManager cam,Aircraft ac)
        {
            return cam && cam.mainCamera && cam.followingUnit==ac &&
                (cam.currentState==cam.chaseState || cam.currentState==cam.cockpitState || cam.currentState==cam.orbitState);
        }
        void Update()
        {
            try {
                RestoreFrame();
                if(!enabled)return;
                bool menu=optionsOpen || (settings && settings.isActiveAndEnabled);
                bool controls=focused && !menu && !BootHandler.IsBooting && GameManager.flightControlsEnabled &&
                    !DynamicMap.mapMaximized && Time.timeScale>0 && !(CameraControlUI.i && CameraControlUI.i.isOpen);
                Shortcuts.Sample(controls,Time.frameCount);
                if(menu)return;
                if(rate!=0 && !Mathf.Approximately(Time.timeScale,ownedSpeed))rate=0;
                if((mode!=Mode.Off || rate!=0) && Shortcuts.Pressed(Command.Stop)){ Run(Command.Stop);return; }
                Aircraft ac;
                if(!Flying(out ac)){
                    if(mode!=Mode.Off || rate!=0){
                        if(GameManager.gameState==GameState.SinglePlayer && lastPlane && !lastPlane.disabled)SuspendCamera();
                        else Stop();
                    }
                    return;
                }
                // Pausing keeps the selected mode. Only entering another aircraft
                // uses the startup preference. Explicit Off stays off.
                if(ac!=lastPlane && Available(CameraStateManager.i,ac)){
                    Stop();
                    lastPlane=ac;
                    mode=startMode.Value;
                    angle=initialAngle.Value;
                }
                if(Shortcuts.Pressed(Command.Display))Run(Command.Display);
                else if(Shortcuts.Pressed(Command.Cockpit))Run(Command.Cockpit);
                else if(Shortcuts.Pressed(Command.Mode))Run(Command.Mode);
                else if(Shortcuts.Pressed(Command.Angle))Run(Command.Angle);
                else if(Shortcuts.Pressed(Command.Speed))Run(Command.Speed);
                if(phase!=Phase.Idle && (ac!=host || !Available(CameraStateManager.i,ac) ||
                   CameraStateManager.i.currentState!=source))SuspendCamera();
            } catch(Exception e){ Fail(e); }
        }
        void Run(Command key)
        {
            if(key==Command.Cockpit){
                showCockpitPod.Value=!showCockpitPod.Value;
                note=showCockpitPod.Value?"Cockpit pod on":"Cockpit pod off";
            }
            else if(key==Command.Display){
                RestoreFrame(); ReleaseOverlays(); HideInset();
                shown=false; ResetPreview();
                if(eventRank==0)ResetEvents();
                carryShot=eventRank!=0 && inset.Value;
                inset.Value=!inset.Value;
                note=inset.Value?"Picture in picture":"Full screen";
            }
            else if(key==Command.Stop){Stop(); note="Off"; }
            else if(key==Command.Mode){
                Finish(false);
                ResetEvents();
                ResetPreview();
                mode=(Mode)(((int)mode+1)%5);
                note=mode.ToString()+(inset.Value && mode!=Mode.Off?"  /  PiP":"");
                if(mode==Mode.Off)DestroyInset();
            } else if(key==Command.Angle){
                angle=(Angle)(((int)angle+1)%3);
                note=angle.ToString();
            } else {
                if(rate==0)originalSpeed=Time.timeScale;
                rate=(rate+1)%rates.Length;
                ownedSpeed=originalSpeed*rates[rate];
                TimeScaleManager.Scale=ownedSpeed;
                note=(rates[rate]*100).ToString("0")+"% speed";
            }
            noteUntil=Time.unscaledTime+1.25f;
        }
        void OnGUI()
        {
            DrawInset();
            if(!messages.Value || note==null || Time.unscaledTime>=noteUntil || shown ||
               GameManager.gameState!=GameState.SinglePlayer)return;
            GUI.Box(new Rect((Screen.width-218)*.5f,Screen.height*.085f,218,26),"TracerCam   /   "+note);
        }
        void SuspendCamera()
        {
            if(rate==0 && !feed && phase==Phase.Idle && !podPicture && eventRank==0 && note==null)return;
            // A pause, map or menu releases the view, not our in-flight observations.
            EndEventView();
            ReleaseCamera();
        }
        void Stop()
        {
            ResetEvents();
            ReleaseCamera();
            mode=Mode.Off;
        }
        void ReleaseCamera()
        {
            Finish(false); ResetPreview(); DestroyInset(); note=null;
            // Pause, mission transitions and other mods may have taken over the clock.
            if(rate!=0 && Mathf.Approximately(Time.timeScale,ownedSpeed))TimeScaleManager.Scale=originalSpeed;
            rate=0;
        }
        void Finish(bool cooldown)
        {
            flights.Clear(); ClearBurst();
            RestoreFrame();
            ReleaseOverlays(); HideInset();
            phase=Phase.Idle; missile=null; round=null; host=null;source=null;shown=false;
            returnAt=0;
            next=cooldown && !LatestWins?Time.unscaledTime+.65f:0;
        }
        bool CanTake(Unit owner)
        {
            Aircraft ac;
            if(!owner || Time.unscaledTime<next || !Flying(out ac) || owner!=ac ||
               !Available(CameraStateManager.i,ac))return false;
            if(phase!=Phase.Idle && (host!=ac || source!=CameraStateManager.i.currentState))return false;
            host=ac; source=CameraStateManager.i.currentState;
            return true;
        }
        bool WaitingForTracer()
        {
            return phase==Phase.Gun && !shown && round.active && !round.impacted &&
                !round.tracer && mode!=Mode.Impacts;
        }
        // Read the newly appended native bullet once. Never rescan the scene or change a shot.
        static void Launched(BulletSim __instance,Gun ___gun,Unit ___owner,List<BulletSim.Bullet> ___bullets)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || d.mode==Mode.Off || d.mode==Mode.Missiles ||
                ___bullets.Count==0)return;
            try {
                var b=___bullets[___bullets.Count-1];
                if(b==null)return;
                if(d.PodMode && (d.optionsOpen || !d.RegisterBullet(___owner,b,__instance,___gun) || !d.launchPreview.Value))return;
                if(!b.active)return;
                if(d.mode==Mode.Auto){
                    if(d.PodMode && (!GameManager.IsLocalAircraft(___owner) || !d.AcceptRound()))return;
                    if(d.phase!=Phase.Idle && !b.tracer)return;
                    if(!d.CanTake(___owner))return;
                    if(b.tracer && (d.phase==Phase.Missile || d.phase==Phase.Gun)){
                        d.QueueTracer(b);
                        return;
                    }
                }else if((d.phase!=Phase.Idle && !(d.WaitingForTracer() && b.tracer)) || !d.CanTake(___owner))return;
                d.FollowRound(b,Time.unscaledTime);
            } catch(Exception ex){d.Fail(ex);}
        }
        static void Released(Missile __instance)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || d.mode==Mode.Off || d.mode==Mode.Guns ||
                (!d.LatestWins && d.phase!=Phase.Idle))return;
            try {
                if(!__instance || __instance.disabled)return;
                if(d.PodMode && (d.optionsOpen || !d.RegisterMissile(__instance) || !d.launchPreview.Value))return;
                if(!d.CanTake(__instance.owner))return;
                d.NewMissile(__instance);
            } catch(Exception ex){d.Fail(ex);}
        }
        static void Explosion(Missile __instance)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || !__instance)return;
            try {
                if(d.PodMode && !d.optionsOpen)d.Detonating(__instance);
                if(d.phase==Phase.Idle)return;
                d.Forget(__instance);
                if(d.phase==Phase.Missile && d.missile==__instance && !__instance.disabled){
                    if(!d.Resume()){
                        if(d.PodMode)d.Finish(false);
                        else d.Impact(__instance.transform.GlobalPosition());
                    }
                }
            } catch(Exception ex){d.Fail(ex);}
        }
        void Impact(GlobalPosition where)
        {
            if(hold.Value<=0){Finish(true);return;}
            point=where;phase=Phase.Impact;started=Time.unscaledTime;
        }
        static void Compose(CameraStateManager __instance)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || d.optionsOpen || __instance!=CameraStateManager.i ||
                (d.phase==Phase.Idle && !d.PodMode))return;
            try{
                if(d.PodMode && d.DirectEvents(__instance))return;
                if(d.phase!=Phase.Idle)d.Shoot(__instance);
                if(d.PodMode){
                    if(d.lastFeed!=Time.frameCount)d.ShowPod(__instance);
                    else if(d.returnAt==0 && d.preview.Value>0)d.returnAt=Time.unscaledTime+d.preview.Value;
                }
                if(!d.shown && d.transparent.Count>0)d.ReleaseOverlays();
            }catch(Exception e){d.Fail(e);}
        }
        void Shoot(CameraStateManager cam)
        {
            Aircraft ac;
            if(!Flying(out ac)||ac!=host||!Available(cam,ac)||cam.currentState!=source){SuspendCamera();return;}
            if(LatestWins)SelectLiveShot(ac);
            if(PodMode)CheckPreview();
            float elapsed=Time.unscaledTime-started;
            if(phase==Phase.Gun) {
                if(round.impacted){if(PodMode){Finish(false);return;} Impact(round.position);}
                else if(!round.active || elapsed>10){Finish(true);return;}
                else {
                    point=round.position;
                    if(!shown && !round.tracer && (mode==Mode.Auto || (elapsed*Time.timeScale<.32f && elapsed<.65f)))return;
                    if(round.velocity.sqrMagnitude>1)forward=round.velocity.normalized;
                }
            } else if(phase==Phase.Missile) {
                if(!missile || missile.disabled || !missile.isActiveAndEnabled || elapsed>limit.Value){Finish(true);return;}
                point=missile.transform.GlobalPosition();
                forward=Vector3.Slerp(forward,missile.transform.forward,1-Mathf.Exp(-16*Time.deltaTime)).normalized;
            }
            if(phase==Phase.Idle)return;
            if(phase==Phase.Impact){
                elapsed=Time.unscaledTime-started;
                if(elapsed>=hold.Value){Finish(true);return;}
            } else if(mode==Mode.Impacts)return;
            var center=point.ToLocalPosition();
            if(phase==Phase.Gun){
                // Follow the rendered tracer between physics ticks if one is attached.
                if(round.tracer && (round.tracer.transform.position-center).sqrMagnitude<2500)
                    center=round.tracer.transform.position;
                else center+=round.velocity*Mathf.Clamp(Time.time-Time.fixedTime,0,Time.fixedDeltaTime);
            }
            if(phase!=Phase.Impact && (center-ac.transform.position).sqrMagnitude < (phase==Phase.Gun?2500:324)){
                // Keep filming from the last safe position while the next
                // tracer clears the aircraft. Never move the feed to the muzzle.
                if(phase==Phase.Gun && PodMode && shown && feed && feed.enabled && lastFeed==Time.frameCount-1){
                    feed.transform.position=gunEye.ToLocalPosition();
                    lastFeed=Time.frameCount;
                }
                return;
            }
            Place(cam,center,elapsed);
        }
    }
}
