using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        MeshRenderer cloudCap;
        static float BlastSize(object id)
        {
            var incoming=id as Missile;
            return incoming?Mathf.Clamp(Mathf.Pow(Mathf.Max(1,incoming.GetYield())/1500000f,1f/3),.72f,5):1;
        }
        // Measure the game's live cloud. The horizontal size and rise over time
        // vary between tactical and strategic effects, even at the same altitude.
        static void CloudStarted(MushroomCloud __instance)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || !d.PodMode || d.scene.rank!=4 || !__instance)return;
            if((__instance.transform.position-d.scene.origin.ToLocalPosition()).sqrMagnitude>250*250)return;
            foreach(var mesh in __instance.GetComponentsInChildren<MeshRenderer>()){
                if(!mesh.sharedMaterial || mesh.sharedMaterial.shader.name!="Shader Graphs/mushroomCloud")continue;
                if(!mesh.enabled)continue;
                d.cloudCap=mesh;break;
            }
        }
        ConfigEntry<bool> showTarget,showLaunch,showFlight,showImpact;
        ConfigEntry<ReleaseSide> releaseSide;
        ConfigEntry<float> launchSeconds;
        ConfigEntry<bool> showGuns, showMissiles, showBombs, showNuclear, showObjectives;
        ConfigEntry<float> leadSeconds, afterSeconds, nuclearLead, nuclearAfter, objectiveSeconds;

        ConfigEntry<float> Seconds(string name,float initial,float min,float max,string description)
        {
            return Config.Bind("Events",name,initial,new ConfigDescription(description,
                new AcceptableValueRange<float>(min,max)));
        }
        void ConfigureEvents()
        {
            showTarget=Config.Bind("Timeline","Target",true,"Briefly show a fresh manual selection before firing.");
            showLaunch=Config.Bind("Timeline","Launch",true,"Look back at your aircraft as a burst or salvo starts.");
            showFlight=Config.Bind("Timeline","Flight",true,"Follow a pilot-fired weapon until its approach or impact.");
            showImpact=Config.Bind("Timeline","Impact",true,"Frame the approach and hit independently of the targeting pod.");
            releaseSide=Config.Bind("Timeline","Launch side",ReleaseSide.Auto,"Which side to view the aircraft from. Auto uses the launch side.");
            launchSeconds=Config.Bind("Timeline","Launch seconds",.85f,new ConfigDescription(
                "Maximum game seconds for the look back. Short shots cut early.",new AcceptableValueRange<float>(.25f,2.5f)));
            showGuns=Config.Bind("Events","Guns",true,"Your guns and cannons, including automatic fire at lower priority.");
            showMissiles=Config.Bind("Events","Missiles and rockets",true,"Your conventional missiles and rockets.");
            showBombs=Config.Bind("Events","Bombs",true,"Your conventional bombs and their submunitions.");
            showNuclear=Config.Bind("Events","Nuclear weapons",true,"Nuclear detonations from any side.");
            showObjectives=Config.Bind("Events","Objectives",true,"Introduce newly marked mission subjects and route steps.");
            leadSeconds=Seconds("Impact lead",1,0,6,"Game seconds to frame a predicted impact. Zero waits for the actual hit.");
            afterSeconds=Seconds("Impact hold",2.5f,0,12,"Game seconds after the last impact in a group.");
            nuclearLead=Seconds("Nuclear lead",2,0,10,"Desired game seconds before a nuclear detonation.");
            nuclearAfter=Seconds("Nuclear hold",8,0,30,"Game seconds to follow a nuclear cloud.");
            objectiveSeconds=Seconds("Objective duration",5,1,20,"Game seconds per mission introduction.");
        }

        // Forecasts are rebuilt every frame. A prediction never creates an explosion
        // or starts a hold. Only the game's impact notifications can do that.
        struct Candidate
        {
            internal object id;
            internal Vector3 position, direction, forecast;
            internal float eta;
            internal int rank;
            internal bool gun,tracer;
            internal CameraScene step;
            internal float started,elapsed,side;
        }
        readonly List<Candidate> inbound=new List<Candidate>(48);
        struct Hold
        {
            internal object id;
            internal int rank;
            internal GlobalPosition origin;
            internal Vector3 min,max,axis;
            internal float first,last,scale,burst;
            internal bool gun,bomb;
        }
        Hold scene;
        int eventRank;
        bool eventLens,carryShot;
        object tracking;
        float zoom, widening;
        GlobalPosition previousEye, previousLook;
        Vector3 axisHint;
        CameraScene step;
        int renderedAt=-10;
        float previousFov;

        void EndEventView()
        {
            step=CameraScene.None;
            activeObjective=null;
            inbound.Clear();scene=default(Hold);
            cloudCap=null;tracking=null;carryShot=false;eventRank=0;renderedAt=-10;
        }
        void ResetEvents()
        {
            EndEventView();ResetWeapons();ResetObjectives();
        }
        static Vector3 Horizontal(Vector3 axis)
        {
            axis.y=0;
            return axis.sqrMagnitude>.001f?axis.normalized:Vector3.forward;
        }
        void Expire()
        {
            if(scene.rank!=0 && ((scene.rank!=4 && !showImpact.Value) || Time.time-scene.last>=(scene.rank==4?nuclearAfter.Value:afterSeconds.Value)))
                scene=default(Hold);
        }
        void Arrived(object id,Vector3 position,Vector3 direction,bool nuclear,bool gun,bool automatic,bool bomb=false,float burst=0)
        {
            if(!PodMode || (!nuclear && !showImpact.Value) || optionsOpen || !GameManager.flightControlsEnabled || DynamicMap.mapMaximized || GameManager.gameState!=GameState.SinglePlayer ||
               (nuclear?nuclearAfter.Value:afterSeconds.Value)<=0)return;
            Expire();
            int rank=nuclear?4:automatic?1:3;
            if(scene.rank>rank || (rank==1 && eventRank>1))return;
            if(!nuclear && scene.rank==rank && Time.time-scene.last<1.1f){
                var offset=position-scene.origin.ToLocalPosition();
                // A single stray round far from the group must not redirect
                // the camera away from the impact it is already showing.
                if(gun && scene.gun && !automatic && burst==scene.burst && offset.sqrMagnitude>=180*180)return;
                if(offset.sqrMagnitude<180*180){
                    scene.min=Vector3.Min(scene.min,offset);scene.max=Vector3.Max(scene.max,offset);
                    scene.last=Time.time;
                    scene.gun&=gun;
                    scene.bomb|=bomb;
                    return;
                }
            }
            cloudCap=null;
            scene=new Hold{id=id,scale=nuclear?BlastSize(id):1,rank=rank,origin=position.ToGlobalPosition(),axis=Horizontal(direction),
                first=Time.time,last=Time.time,gun=gun,bomb=bomb,burst=burst};
        }
        void ShowEvent(CameraStateManager cam,Vector3 eye,Vector3 look,float fov,bool limitTurn=false)
        {
            if(phase!=Phase.Idle)Finish(false);
            var aim=look-eye;
            if(aim.sqrMagnitude<.01f)return;
            eventLens=true;
            try{
                var rotation=Quaternion.LookRotation(aim,Mathf.Abs(aim.normalized.y)>.998f?Vector3.forward:Vector3.up);
                if(limitTurn && feed && inset.Value)
                    rotation=Quaternion.RotateTowards(feed.transform.rotation,rotation,75*CameraDelta);
                DisplayShot(cam,eye,rotation,fov);
            }finally{eventLens=false;}
        }
        bool Prefer(Candidate next,Candidate current)
        {
            if(next.rank!=current.rank)return next.rank>current.rank;
            // The first close arrival can take the view. Otherwise hold a
            // single leader through a ripple rather than cutting on each shot.
            bool close=next.step==CameraScene.Approach;
            if(close!=(current.step==CameraScene.Approach))return close;
            if(next.gun!=current.gun)return !next.gun;
            // A tracer left over from a previous burst must not pull the
            // picture straight back off the new launch on its second frame.
            if(!close && next.gun && next.started!=current.started)return next.started>current.started;
            if(!close && next.gun && next.tracer!=current.tracer)return next.tracer;
            if(ReferenceEquals(current.id,tracking))return false;
            if(ReferenceEquals(next.id,tracking))return true;
            return close?next.eta<current.eta:next.started<current.started;
        }
        bool DirectEvents(CameraStateManager cam)
        {
            Aircraft ac;
            if(!Flying(out ac) || !Available(cam,ac) || ac!=lastPlane){
                HideInset();return true;
            }
            // Give the live filters a chance to invalidate a predicted shot
            // before scoring it. Keep the final path even after a launch cut.
            inbound.Clear();
            TrackWeapons(ac);
            ScanObjectives(ac);
            Expire();
            Candidate best=default(Candidate);
            for(int i=0;i<inbound.Count;i++){
                Candidate c=inbound[i];
                if(c.rank<best.rank || c.rank<scene.rank)continue;
                if(scene.gun && c.gun && c.rank==3 && c.started==scene.burst)continue;
                // A second site can take the next approach after the first
                // blast is visible. Stay with nearby impacts in the same shot.
                if(c.rank==scene.rank && c.started<=scene.last &&
                   (Time.time-scene.last<.55f || (c.step==CameraScene.Approach &&
                    (c.forecast-scene.origin.ToLocalPosition()).sqrMagnitude<180*180)))continue;
                if(Prefer(c,best))best=c;
            }
            int rank=Mathf.Max(scene.rank,best.rank);
            if(phase==Phase.Idle && rank<3 && showObjectives.Value && ShowObjective(cam)){
                if(scene.rank==1)scene=default(Hold);
                eventRank=2;tracking=null;step=CameraScene.None;return true;
            }
            if(rank>0){
                bool impact=best.rank==0;
                if(!impact && scene.rank!=0)scene=default(Hold);
                FrameWeapon(cam,ac,best,impact);
                eventRank=rank;return true;
            }
            if(eventRank!=0){
                if(phase==Phase.Idle){shown=false;HideInset();}
                eventRank=0;tracking=null;step=CameraScene.None;
                if(carryShot){ReleaseOverlays();ResetEvents();}
            }
            return false;
        }

        void FrameWeapon(CameraStateManager cam,Aircraft ac,Candidate c,bool impact)
        {
            object subject=impact?scene.id:c.id;
            bool atomic=(impact?scene.rank:c.rank)==4;
            bool gun=impact?scene.gun:c.gun;
            var next=impact?CameraScene.Impact:c.step;
            float burst=gun?(impact?scene.burst:c.started):-1;
            // The launch shot follows the aircraft even when a different
            // tracer or store becomes the leader of the same burst.
            bool same=ReferenceEquals(subject,tracking) || (step==CameraScene.Launch && next==CameraScene.Launch);
            bool continuous=same && renderedAt+1>=Time.frameCount &&
                (next==step || (next==CameraScene.Impact && step==CameraScene.Approach));
            // Stay on one site when a neighbouring round in the same burst
            // hits first. A distant hit is a new shot, never a high-speed pan.
            if(!atomic && renderedAt+1==Time.frameCount && eventRank==(impact?scene.rank:c.rank) &&
               (next==CameraScene.Impact || next==CameraScene.Approach) &&
               (step==CameraScene.Approach || step==CameraScene.Impact)){
                float distance=Vector3.Distance(previousEye.ToLocalPosition(),previousLook.ToLocalPosition());
                Vector3 point=impact?scene.origin.ToLocalPosition():c.forecast;
                float gap=Vector3.Distance(previousLook.ToLocalPosition(),point);
                if(gun && eventRank==3 && viewedBurst==burst && gap<180)continuous=true;
                else if(gap<distance*.55f)continuous=true;
                else if(impact && step==CameraScene.Approach && gap>distance*.90f)continuous=false;
            }
            if(HoldForCut(continuous)){
                // While a cut is pending, keep following the live subject
                // whenever possible. Freeze only if that subject is gone.
                if(!impact && ReferenceEquals(subject,tracking) &&
                   (step==CameraScene.Launch || step==CameraScene.Flight)){
                    c.step=step;
                    FrameLive(cam,ac,c,true);
                }else if(step==CameraScene.Approach || step==CameraScene.Impact){
                    // Ground cameras can stay live through a pending switch,
                    // including the first explosion at the previous site.
                    ShowEvent(cam,previousEye.ToLocalPosition(),previousLook.ToLocalPosition(),previousFov);
                }
                return;
            }
            viewedBurst=burst;
            step=next;
            if(step==CameraScene.Launch || step==CameraScene.Flight){
                FrameLive(cam,ac,c,continuous);
                return;
            }
            Vector3 origin=impact?scene.origin.ToLocalPosition():c.position;
            Vector3 target=impact?origin:c.forecast;
            float age=impact?Mathf.Max(0,Time.time-scene.first):0;
            Vector3 axis=impact?scene.axis:Horizontal(c.direction);
            if(!continuous){
                axisHint=axis;zoom=widening=0;
            }else if(atomic)axisHint=Vector3.Slerp(axisHint,axis,1-Mathf.Exp(-3*CameraDelta));
            Vector3 sideAxis=Vector3.Cross(Vector3.up,axisHint).normalized;
            Vector3 eye,look;
            float fov;
            if(atomic){
                // Anchor on the site before the flash. Use the previous actual pose
                // as the start of the pullback even on an early interception.
                float progress=impact?1:Mathf.Clamp01(1-c.eta/Mathf.Max(.01f,nuclearLead.Value));
                widening=Mathf.Max(widening,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.9f,progress)));
                float scale=impact?scene.scale:BlastSize(c.id);
                float growth=1-Mathf.Exp(-.35f*age);
                float topEdge=scale*(170+155*growth),span=0;
                if(impact && cloudCap && cloudCap.enabled){
                    var bounds=cloudCap.bounds;
                    topEdge=Mathf.Max(topEdge,bounds.max.y-target.y);
                    span=Mathf.Max(bounds.size.x,bounds.size.z);
                }
                float bottom=scale*160;
                float wide=Mathf.Max(scale*510,Mathf.Max(1.43f*(topEdge+bottom),span*1.33f));
                float distance=Mathf.Lerp(21,wide,widening);
                look=Vector3.Lerp(origin,target,widening)+Vector3.up*((topEdge-bottom)*.5f*widening);
                eye=look+(-axisHint+.48f*sideAxis+Vector3.up*.32f).normalized*distance;
                fov=35+16*widening;
            }else{
                // Fit the entire cluster, but never let a distant, unrelated shot
                // pull the view away from the current site.
                Vector3 min=impact?scene.min:Vector3.zero,max=impact?scene.max:Vector3.zero;
                for(int n=0;n<inbound.Count;n++){
                    var other=inbound[n];
                    if(other.step!=CameraScene.Approach || other.rank!=(impact?scene.rank:c.rank) || ReferenceEquals(other.id,subject) ||
                       Mathf.Abs(other.eta-(impact?0:c.eta))>1.1f)continue;
                    Vector3 delta=other.forecast-target;
                    if(delta.sqrMagnitude>180*180)continue;
                    min=Vector3.Min(min,delta);max=Vector3.Max(max,delta);
                }
                float radius=.5f*(max-min).magnitude;
                zoom=Mathf.Max(radius,zoom*Mathf.Exp(-1.8f*Time.deltaTime));
                Vector3 site=target+.5f*(min+max)+Vector3.up*(gun?1.4f:4f);
                Vector3 offset=angle==Angle.Overhead?new Vector3(.06f,1,-.16f):
                    angle==Angle.Side?sideAxis-axisHint*.2f+Vector3.up*.45f:sideAxis*.5f-axisHint+Vector3.up*.54f;
                float distance=(gun?31:46)+3.15f*zoom;
                if(impact){
                    // Hold the hit close, then make room for the rising smoke.
                    // Keep a wide salvo in frame without doubling its distance.
                    float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,1.25f,age));
                    float wide=gun?62:scene.bomb?128:94;
                    distance+=Mathf.Max(0,wide-distance)*reveal+Mathf.Min(age,3)*2.5f;
                    site.y+=reveal*(gun?3:scene.bomb?10:6);
                }
                look=site;
                eye=site+offset.normalized*distance;
                fov=43;
            }
            if(!atomic)SettleSite(ref eye,ref look,continuous);
            else if(continuous){
                float t=1-Mathf.Exp(-9*CameraDelta);
                Vector3 oldLook=previousLook.ToLocalPosition();
                Vector3 oldEye=previousEye.ToLocalPosition();
                // Follow a fast projectile without damping its forward travel.
                Vector3 along=impact?Vector3.zero:(look-oldLook)*(1-widening);
                eye=Vector3.Lerp(oldEye+along,eye,t);
                look=Vector3.Lerp(oldLook+along,look,t);
                fov=Mathf.Lerp(previousFov,fov,t);
            }
            if(atomic)eye=EstablishEye(look,eye);
            previousEye=eye.ToGlobalPosition();previousLook=look.ToGlobalPosition();previousFov=fov;
            renderedAt=Time.frameCount;tracking=subject;
            ShowEvent(cam,eye,look,fov);
        }
    }
}
