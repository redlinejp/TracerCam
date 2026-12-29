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
        ConfigEntry<bool> launchPreview, showGuns, showMissiles, showBombs, showNuclear, showObjectives;
        ConfigEntry<float> leadSeconds, afterSeconds, nuclearLead, nuclearAfter, objectiveSeconds;

        ConfigEntry<float> Seconds(string name,float initial,float min,float max,string description)
        {
            return Config.Bind("Events",name,initial,new ConfigDescription(description,
                new AcceptableValueRange<float>(min,max)));
        }
        void ConfigureEvents()
        {
            launchPreview=Config.Bind("Events","Launch preview",false,"In Auto PIP, add a launch shot before the final approach.");
            showGuns=Config.Bind("Events","Guns",true,"Your guns and cannons, including automatic fire at lower priority.");
            showMissiles=Config.Bind("Events","Missiles and rockets",true,"Your conventional missiles and rockets.");
            showBombs=Config.Bind("Events","Bombs",true,"Your conventional bombs and their submunitions.");
            showNuclear=Config.Bind("Events","Nuclear weapons",true,"Nuclear detonations from any side.");
            showObjectives=Config.Bind("Events","Objectives",true,"Introduce newly marked mission subjects and route steps.");
            leadSeconds=Seconds("Impact lead",2,0,6,"Desired game seconds before a conventional impact. Zero waits for impact.");
            afterSeconds=Seconds("Impact hold",3,0,12,"Game seconds after the last impact in a group.");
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
            internal bool gun;
        }
        readonly List<Candidate> inbound=new List<Candidate>(48);
        struct Hold
        {
            internal object id;
            internal int rank;
            internal GlobalPosition origin;
            internal Vector3 min,max,axis;
            internal float first,last,scale;
            internal bool gun;
        }
        Hold scene;
        int eventRank;
        bool eventLens,carryShot;
        object tracking;
        float zoom, widening;
        GlobalPosition previousEye, previousLook;
        Vector3 axisHint;
        int renderedAt=-10;
        float previousFov;

        void EndEventView()
        {
            activeObjective=null;
            inbound.Clear();scene=default(Hold);
            cloudCap=null;tracking=null;carryShot=false;eventRank=0;renderedAt=-10;
        }
        void ResetEvents()
        {
            EndEventView();ResetWeapons();ResetObjectives();
        }
        void Approach(object id,Vector3 position,Vector3 direction,float eta,bool nuclear,bool gun,bool automatic,Vector3 forecast)
        {
            float leadTime=nuclear?nuclearLead.Value:leadSeconds.Value;
            if(leadTime<=0 || !(eta>=0 && eta<=leadTime))return;
            inbound.Add(new Candidate{id=id,position=position,direction=direction,forecast=forecast,eta=eta,
                rank=nuclear?4:automatic?1:3,gun=gun});
        }
        static Vector3 Horizontal(Vector3 axis)
        {
            axis.y=0;
            return axis.sqrMagnitude>.001f?axis.normalized:Vector3.forward;
        }
        void Expire()
        {
            if(scene.rank!=0 && Time.time-scene.last>=(scene.rank==4?nuclearAfter.Value:afterSeconds.Value))
                scene=default(Hold);
        }
        void Arrived(object id,Vector3 position,Vector3 direction,bool nuclear,bool gun,bool automatic)
        {
            if(!PodMode || optionsOpen || !GameManager.flightControlsEnabled || DynamicMap.mapMaximized || GameManager.gameState!=GameState.SinglePlayer ||
               (nuclear?nuclearAfter.Value:afterSeconds.Value)<=0)return;
            Expire();
            int rank=nuclear?4:automatic?1:3;
            if(scene.rank>rank || (rank==1 && eventRank>1))return;
            if(!nuclear && scene.rank==rank && Time.time-scene.last<1.1f){
                var offset=position-scene.origin.ToLocalPosition();
                if(offset.sqrMagnitude<180*180){
                    scene.min=Vector3.Min(scene.min,offset);scene.max=Vector3.Max(scene.max,offset);
                    scene.last=Time.time;
                    return;
                }
            }
            cloudCap=null;
            scene=new Hold{id=id,scale=nuclear?BlastSize(id):1,rank=rank,origin=position.ToGlobalPosition(),axis=Horizontal(direction),
                first=Time.time,last=Time.time,gun=gun};
        }
        void ShowEvent(CameraStateManager cam,Vector3 eye,Vector3 look,float fov)
        {
            if(phase!=Phase.Idle)Finish(false);
            var aim=look-eye;
            if(aim.sqrMagnitude<.01f)return;
            eventLens=true;
            try{
                DisplayShot(cam,eye,Quaternion.LookRotation(aim,Mathf.Abs(aim.normalized.y)>.998f?Vector3.forward:Vector3.up),fov);
            }finally{eventLens=false;}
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
                // A second site can take the next approach after the first
                // blast is visible. Stay with nearby impacts in the same shot.
                if(c.rank==scene.rank && (Time.time-scene.last<.55f ||
                    (c.forecast-scene.origin.ToLocalPosition()).sqrMagnitude<180*180))continue;
                if(c.rank==best.rank && c.eta>=best.eta)continue;
                best=c;
            }
            int rank=Mathf.Max(scene.rank,best.rank);
            if(rank<4 && phase!=Phase.Idle && rank<3)rank=0; // pilot launch preview
            else if(rank<3 && showObjectives.Value && ShowObjective(cam)){
                if(scene.rank==1)scene=default(Hold);
                eventRank=2;tracking=null;return true;
            }
            if(rank>0){
                bool impact=best.rank==0;
                if(!impact && scene.rank!=0)scene=default(Hold);
                FrameWeapon(cam,ac,best,impact);
                eventRank=rank;return true;
            }
            if(eventRank!=0){
                if(phase==Phase.Idle){shown=false;HideInset();}
                eventRank=0;tracking=null;
                if(carryShot){ReleaseOverlays();ResetEvents();}
            }
            return false;
        }

        void FrameWeapon(CameraStateManager cam,Aircraft ac,Candidate c,bool impact)
        {
            object subject=impact?scene.id:c.id;
            bool atomic=(impact?scene.rank:c.rank)==4;
            bool gun=impact?scene.gun:c.gun;
            bool continuous=ReferenceEquals(subject,tracking) && renderedAt+1>=Time.frameCount;
            Vector3 origin=impact?scene.origin.ToLocalPosition():c.position;
            Vector3 target=impact?origin:c.forecast;
            float age=impact?Mathf.Max(0,Time.time-scene.first):0;
            Vector3 axis=impact?scene.axis:Horizontal(c.direction);
            if(!continuous){
                axisHint=axis;zoom=widening=0;
            }else axisHint=Vector3.Slerp(axisHint,axis,1-Mathf.Exp(-3*Time.deltaTime));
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
                bool group=false;
                for(int n=0;n<inbound.Count;n++){
                    var other=inbound[n];
                    if(other.rank!=(impact?scene.rank:c.rank) || ReferenceEquals(other.id,subject) ||
                       Mathf.Abs(other.eta-(impact?0:c.eta))>1.1f)continue;
                    Vector3 delta=other.forecast-target;
                    if(delta.sqrMagnitude>180*180)continue;
                    min=Vector3.Min(min,delta);max=Vector3.Max(max,delta);group=true;
                }
                float radius=.5f*(max-min).magnitude;
                zoom=Mathf.Max(radius,zoom*Mathf.Exp(-1.8f*Time.deltaTime));
                float close=impact?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.08f,c.eta));
                if(group || gun || (!impact && (origin-ac.transform.position).sqrMagnitude<2500))close=1;
                if(!impact && !gun && close<1){
                    Vector3 trail=c.direction.normalized;
                    Vector3 chase=origin-trail*(angle==Angle.Side?4:16)+sideAxis*(angle==Angle.Side?15:4)+Vector3.up*(angle==Angle.Overhead?20:4);
                    chase.y=Mathf.Max(origin.y+2,chase.y);
                    eye=chase;
                }else eye=origin;
                Vector3 site=target+.5f*(min+max)+Vector3.up*(gun?1.4f:4f);
                Vector3 offset=angle==Angle.Overhead?new Vector3(.06f,1,-.16f):
                    angle==Angle.Side?sideAxis-axisHint*.2f+Vector3.up*.45f:sideAxis*.5f-axisHint+Vector3.up*.54f;
                float distance=(gun?32:58)+3.3f*zoom+Mathf.Min(age,3)*3;
                look=Vector3.Lerp(origin+c.direction.normalized*3,site,close);
                eye=Vector3.Lerp(eye,site+offset.normalized*distance,close);
                fov=35+8*close;
            }
            if(continuous){
                float t=1-Mathf.Exp(-(atomic?9:18)*Time.deltaTime);
                Vector3 oldLook=previousLook.ToLocalPosition();
                Vector3 oldEye=previousEye.ToLocalPosition();
                // Follow a fast projectile without damping its forward travel.
                Vector3 along=impact || gun?Vector3.zero:(look-oldLook)*(atomic?1-widening:1);
                eye=Vector3.Lerp(oldEye+along,eye,t);
                look=Vector3.Lerp(oldLook+along,look,t);
                fov=Mathf.Lerp(previousFov,fov,t);
            }
            // Avoid looking through a ridge. An elevated fallback is safer
            // than pushing the eye into a vehicle at the center of a group.
            var safe=Clear(look,eye);
            if((safe-look).sqrMagnitude<(eye-look).sqrMagnitude*.64f){
                var lifted=look+Vector3.up*Vector3.Distance(eye,look)*.85f+(eye-look)*.45f;
                var alternate=Clear(look,lifted);
                if((alternate-look).sqrMagnitude>(safe-look).sqrMagnitude)safe=alternate;
            }
            if((safe-look).sqrMagnitude>(eye-look).sqrMagnitude*.09f)eye=safe;
            previousEye=eye.ToGlobalPosition();previousLook=look.ToGlobalPosition();previousFov=fov;
            renderedAt=Time.frameCount;tracking=subject;
            ShowEvent(cam,eye,look,fov);
        }
    }
}
