using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        // These are observations of the player's game. A forecast may request a
        // camera angle, but only the native hit or detonation can confirm it.
        struct Watch
        {
            public Missile store;
            public BulletSim.Bullet bullet;
            public WeaponInfo info;
            public bool nuclear, bomb, gun, automatic;
            public float height, timer, armDelay;
            public Vector3 direction;
            public bool pilot,hasPrediction,checkingJump,approaching;
            public float checkAt, expected, predictedAt;
            public float group, side;
            public GlobalPosition forecast,possible;
        }

        readonly List<Watch> stores=new List<Watch>(32);
        readonly List<Watch> rounds=new List<Watch>(128);
        Aircraft watching;
        bool scannedNuclear;
        float linkedUntil;
        struct ReleaseGroup
        {
            public float first,last,side,realStart;
            public bool impact,leftLaunch;
        }
        ReleaseGroup gunBurst,salvo;
        void BeginGroup(ref Watch w,ref ReleaseGroup group,Vector3 position)
        {
            if(!w.pilot)return;
            float now=Time.time;
            // A short pause on the trigger plus the cannon's firing interval
            // still belongs to one burst. A deliberate second burst can cut in.
            float gap=w.gun?.5f:.68f;
            if(group.side==0 || now-group.last>gap){
                var rig=watching.transform;
                group.side=Vector3.Dot(position-rig.position,rig.right)<0?-1:1;
                group.first=now;
                group.realStart=Time.unscaledTime;
                group.impact=group.leftLaunch=false;
                // The target feed belongs to the pick, never the post-hit view.
                pod.Close();
            }
            group.last=now;
            w.group=group.first;
            w.side=group.side;
        }
        static readonly FieldInfo turretManual=AccessTools.Field(typeof(Turret),"manual");
        static readonly FieldInfo bombHeight=AccessTools.Field(typeof(OpticalSeekerBomb),"altitudeFuseHeight");
        static readonly FieldInfo bombDelay=AccessTools.Field(typeof(OpticalSeekerBomb),"armDelay");
        static readonly FieldInfo ballisticHeight=AccessTools.Field(typeof(BallisticMissileGuidance),"airburstHeight");
        static readonly FieldInfo opticalTimer=AccessTools.Field(typeof(OpticalSeeker),"timeFuse");

        void HookWeapons()
        {
            Hook(typeof(WeaponManager),"FireGuns","LinkedFire",true);
            Hook(typeof(BulletSim),"FixedUpdate","BulletsAdvanced",false);
        }
        void ResetWeapons()
        {
            stores.Clear(); rounds.Clear();
            watching=null; scannedNuclear=false; linkedUntil=0;
            gunBurst=salvo=default(ReleaseGroup);
        }
        void WatchPilot(Aircraft ac)
        {
            if(watching==ac)return;
            ResetWeapons();
            watching=ac;
        }
        static void LinkedFire(Aircraft ___aircraft)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || !d.PodMode || d.optionsOpen ||
               GameManager.gameState!=GameState.SinglePlayer || !___aircraft ||
               !GameManager.IsLocalAircraft(___aircraft))return;
            d.WatchPilot(___aircraft);
            // The gun creates the actual bullet in a subsequent physics step.
            d.linkedUntil=Time.time+.12f;
        }
        bool Automatic(Aircraft ac,BulletSim sim,Gun gun)
        {
            if(sim && sim.turret && turretManual!=null)return !(bool)turretManual.GetValue(sim.turret);
            var selected=ac.weaponManager?ac.weaponManager.currentWeaponStation:null;
            // Some articulated pods use an ordinary gun station. A linked pilot
            // trigger can fire an unselected gun too. Snapshot this at launch.
            return gun && selected!=null && !selected.Weapons.Contains(gun) &&
                Time.time>=linkedUntil && CombatHUD.i && CombatHUD.i.turretAutoControl;
        }
        void RegisterBullet(Unit owner,BulletSim.Bullet b,BulletSim sim,Gun gun)
        {
            var ac=owner as Aircraft;
            if(!ac || !showGuns.Value || GameManager.gameState!=GameState.SinglePlayer ||
               !GameManager.IsLocalAircraft(ac))return;
            WatchPilot(ac);
            var w=new Watch{bullet=b,gun=true,info=gun?gun.info:null,
                automatic=Automatic(ac,sim,gun),direction=b.velocity.normalized};
            w.pilot=!w.automatic;
            BeginGroup(ref w,ref gunBurst,b.position.ToLocalPosition());
            if(BulletEnded(w))return; // AddBullet already traced the first tick.
            rounds.Add(w);
        }
        bool BulletEnded(Watch w)
        {
            var b=w.bullet;
            if(b.active && !b.impacted)return false;
            // A proximity burst clears active without setting impacted. Reject
            // ordinary lifetime or low-speed expiry, including a spent tracer.
            bool proximity=b.proximityFuse && b.destructTimer>0 && w.info &&
                b.velocity.sqrMagnitude>=.02f*w.info.muzzleVelocity*w.info.muzzleVelocity;
            if(showGuns.Value && (b.impacted || proximity)){
                if(w.pilot && w.group==gunBurst.first && showImpact.Value && afterSeconds.Value>0)
                    gunBurst.impact=true;
                Arrived(b,b.position.ToLocalPosition(),w.direction,false,true,w.automatic,false,w.group);
            }
            return true;
        }
        static void BulletsAdvanced(Unit ___owner)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || d.rounds.Count==0 || d.watching!=___owner ||
               !d.PodMode || d.optionsOpen)return;
            // A ricochet may keep moving on the very next physics tick. Capture
            // the first contact before another tick or tracer recycling.
            try{
                for(int i=d.rounds.Count-1;i>=0;i--)
                    if(d.BulletEnded(d.rounds[i]))RemoveWatch(d.rounds,i);
            }catch(System.Exception e){d.Fail(e);}
        }
        static void RemoveWatch(List<Watch> list,int index)
        {
            int last=list.Count-1;
            if(index!=last)list[index]=list[last];
            list.RemoveAt(last);
        }
        bool EnabledFor(Watch w)
        {
            return w.nuclear?showNuclear.Value:w.gun?showGuns.Value:w.bomb?showBombs.Value:showMissiles.Value;
        }
        int StoreIndex(Missile m)
        {
            for(int i=stores.Count-1;i>=0;i--)if(stores[i].store==m)return i;
            return -1;
        }
        void RegisterMissile(Missile m,bool existing=false)
        {
            if(!m || m.disabled || GameManager.gameState!=GameState.SinglePlayer)return;
            var info=m.GetWeaponInfo();
            if(!info)return;
            // The parent dispenser is still the owner here. The game reparents
            // submunitions to the launching aircraft on the next fixed update.
            var parent=m.owner as Missile;
            Unit owner=parent?parent.owner:m.owner;
            Aircraft ac;
            if(!GameManager.GetLocalAircraft(out ac) || !ac || ac.disabled ||
               (!info.nuclear && owner!=ac))return;
            var w=new Watch{store=m,info=info,nuclear=info.nuclear,gun=info.gun,
                bomb=info.bomb || info.glideBomb || parent,direction=m.transform.forward};
            if(!EnabledFor(w))return;
            WatchPilot(ac);
            if(StoreIndex(m)>=0)return;
            // The sight's aim height and the actual fuse can differ. Read the
            // native seeker settings once, leaving all arming decisions to it.
            if(w.bomb){
                var bomb=m.GetComponent<OpticalSeekerBomb>();
                if(bomb){
                    w.height=bombHeight==null?info.airburstHeight:(float)bombHeight.GetValue(bomb);
                    if(bombDelay!=null)w.armDelay=(float)bombDelay.GetValue(bomb);
                }
            }else if(w.nuclear){
                var ballistic=m.GetComponent<BallisticMissileGuidance>();
                if(ballistic && ballisticHeight!=null)w.height=(float)ballisticHeight.GetValue(ballistic);
                var optical=m.GetComponent<OpticalSeeker>();
                if(optical && opticalTimer!=null)w.timer=(float)opticalTimer.GetValue(optical);
            }
            w.pilot=owner==ac && !parent && !existing;
            BeginGroup(ref w,ref salvo,m.transform.position);
            stores.Add(w);
        }
        void Detonating(Missile m)
        {
            if(!m || m.disabled || GameManager.gameState!=GameState.SinglePlayer)return;
            int i=StoreIndex(m);
            if(i<0){
                // A pre-existing nuclear weapon may burst before our first scan.
                var info=m.GetWeaponInfo();
                if(!info || !info.nuclear || !showNuclear.Value || !m.IsArmed())return;
                Arrived(m,m.transform.position,m.transform.forward,true,false,false);
                return;
            }
            var w=stores[i];
            RemoveWatch(stores,i);
            if(!EnabledFor(w) || !m.IsArmed() || !watching || !GameManager.IsLocalAircraft(watching))return;
            Arrived(m,m.transform.position,w.direction,w.nuclear,w.gun,w.automatic,w.bomb);
        }
        void TrackWeapons(Aircraft ac)
        {
            WatchPilot(ac);
            // One pass on entering Auto covers weapons already airborne on
            // either side. Subsequent launches arrive through StartMissile.
            if(showNuclear.Value && !scannedNuclear){
                var units=UnitRegistry.allUnits;
                for(int i=0;i<units.Count;i++){
                    var m=units[i] as Missile;
                    if(!m || m.disabled || !m.isActiveAndEnabled)continue;
                    var info=m.GetWeaponInfo();
                    if(info && info.nuclear)RegisterMissile(m,true);
                }
            }
            scannedNuclear=showNuclear.Value;
            for(int i=stores.Count-1;i>=0;i--){
                var w=stores[i];var m=w.store;
                if(!m || m.disabled || !m.isActiveAndEnabled || !m.rb || !EnabledFor(w)){
                    RemoveWatch(stores,i);continue;
                }
                Track(ref w,m.transform.position,m.rb.linearVelocity);
                stores[i]=w;
            }
            for(int i=rounds.Count-1;i>=0;i--){
                var w=rounds[i];var b=w.bullet;
                if(!showGuns.Value || BulletEnded(w)){RemoveWatch(rounds,i);continue;}
                Track(ref w,b.position.ToLocalPosition(),b.velocity);
                rounds[i]=w;
            }
        }
        // A single hit on a passing collider or a missed terrain tile must
        // not move an established shot. Accept a real change of course after
        // two consistent predictions. A native detonation bypasses this filter.
        static bool Plausible(ref Watch w,Vector3 hit,float now)
        {
            if(hit.y<Datum.LocalSeaY-1 || (w.store && hit.y<SurfaceY(hit)-1))return false;
            float tolerance=12+Mathf.Clamp(now-w.predictedAt,0,.2f)*120;
            if(w.hasPrediction && (hit-w.forecast.ToLocalPosition()).sqrMagnitude>tolerance*tolerance &&
               (!w.checkingJump || (hit-w.possible.ToLocalPosition()).sqrMagnitude>tolerance*tolerance)){
                w.checkingJump=true;
                w.possible=hit.ToGlobalPosition();
                return false;
            }
            w.checkingJump=false;
            return true;
        }
        void Track(ref Watch w,Vector3 p,Vector3 v)
        {
            if(v.sqrMagnitude>1)w.direction=v.normalized;
            float lead=w.nuclear?nuclearLead.Value:showImpact.Value?leadSeconds.Value:0;
            float now=Time.time;
            // A round can still overlap the pylon, muzzle or a sibling store
            // during separation. Do not cut to an impact beside the aircraft.
            // Real hit notifications still take effect on the very first tick.
            if(lead>0 && now>=w.checkAt && (!w.store || !w.pilot || w.store.timeSinceSpawn>=.18f)){
                Vector3 hit;
                float time=Forecast(w,p,v,lead,out hit);
                if(time>=0 && time<=lead && Plausible(ref w,hit,now)){
                    w.hasPrediction=true;
                    w.predictedAt=now;
                    w.expected=now+time;
                    w.forecast=hit.ToGlobalPosition();
                }
                // A missed ray on a ridge or a steering correction must not
                // close the panel. Only a live round can use this short grace.
                else if(w.hasPrediction && now-w.predictedAt>.36f && (w.expected-now>.45f || now-w.expected>.30f)){
                    w.hasPrediction=w.checkingJump=false;
                    // A sustained miss returns to tracking the projectile.
                    // Don't bounce straight back on the next physics tick.
                    w.checkAt=now+.32f;
                }
                if(w.checkAt<=now)w.checkAt=now+Mathf.Min(lead*.25f,w.hasPrediction?.035f:.10f);
            }
            float eta=w.hasPrediction && lead>0?Mathf.Max(0,w.expected-now):float.PositiveInfinity;
            float elapsed=w.pilot?now-w.group:0;
            // Once this burst has hit, stay with the impact. A stray tracer
            // cannot rewind the same sequence or take over the next burst.
            // Other approaching hits still contribute to the impact framing.
            bool follow=w.pilot && (!w.gun || (w.group==gunBurst.first && !gunBurst.impact));
            // The ETA can lengthen or disappear. Never replay the launch of
            // a group that has already advanced to the weapon or its approach.
            var group=w.gun?gunBurst:salvo;
            bool allowLaunch=follow && showLaunch.Value && w.group==group.first && !group.leftLaunch;
            float pace=elapsed>.01f?Mathf.Clamp01((Time.unscaledTime-group.realStart)/elapsed):1;
            var stage=w.approaching && w.hasPrediction && lead>0?CameraScene.Approach:
                ShotPlan.Choose(elapsed,eta,allowLaunch,follow && showFlight.Value,
                    w.nuclear || showImpact.Value,launchSeconds.Value,lead,pace);
            w.approaching=stage==CameraScene.Approach;
            if(allowLaunch && (stage==CameraScene.Flight || stage==CameraScene.Approach)){
                if(w.gun)gunBurst.leftLaunch=true;
                else salvo.leftLaunch=true;
            }
            if(stage==CameraScene.None)return;
            bool tracer=w.bullet!=null && w.bullet.tracer;
            if(w.bullet!=null && stage==CameraScene.Flight){
                if(tracer && (w.bullet.tracer.transform.position-p).sqrMagnitude<2500)
                    p=w.bullet.tracer.transform.position;
                else p+=v*Mathf.Clamp(Time.time-Time.fixedTime,0,Time.fixedDeltaTime);
            }
            bool atomic=w.nuclear && stage==CameraScene.Approach;
            inbound.Add(new Candidate{
                id=w.store?(object)w.store:w.bullet,position=p,direction=w.direction,gun=w.gun,tracer=tracer,
                eta=eta,forecast=stage==CameraScene.Approach?w.forecast.ToLocalPosition():p,
                step=stage,rank=atomic?4:w.automatic?1:3,started=w.group,elapsed=elapsed,side=w.side
            });
        }
        // A following rocket's camera ray can intersect the rocket ahead
        // in the same salvo. Only the game decides actual collisions.
        bool SameRelease(float group,Rigidbody body)
        {
            for(int i=0;i<stores.Count;i++){
                var other=stores[i];
                if(other.pilot && other.group==group && other.store && other.store.rb==body)return true;
            }
            return false;
        }
        float Forecast(Watch w,Vector3 p,Vector3 v,float horizon,out Vector3 hit)
        {
            hit=p;
            float best=float.PositiveInfinity;
            var m=w.store;
            if(w.timer>0){
                float remaining=w.timer-m.timeSinceSpawn;
                if(remaining>=0 && remaining<=horizon){hit=p+v*remaining;best=remaining;}
            }
            Unit target=null;
            if(m)UnitRegistry.TryGetUnit(m.targetID,out target);
            else if(w.bullet.proximityFuse)target=w.bullet.target;
            // A moving target can cross the flight path after a world ray has
            // passed. Accept a close approach only while closing on that unit.
            if(target && !target.disabled){
                Vector3 relative=v-(target.rb?target.rb.linearVelocity:Vector3.zero);
                Vector3 delta=target.transform.position+Vector3.up*w.height-p;
                float t=Vector3.Dot(delta,relative)/Mathf.Max(1,relative.sqrMagnitude);
                float tolerance=Mathf.Max(8,target.maxRadius)+Mathf.Min(35,v.magnitude*.04f);
                if(t>=0 && t<=horizon && t<best && (delta-relative*t).sqrMagnitude<tolerance*tolerance){
                    best=t; hit=p+v*t;
                }
            }
            if(!m)horizon=Mathf.Min(horizon,w.bullet.destructTimer);
            float drag=!m && w.info && w.info.muzzleVelocity>0 ?
                w.info.dragCoef*v.magnitude/w.info.muzzleVelocity:0;
            float gravity=m?(w.bomb && !w.info.glideBomb?1:0):(w.info?w.info.gravMult:1);
            float step=horizon/Mathf.Clamp(Mathf.CeilToInt(horizon/.4f),1,8);
            Vector3 offset=Vector3.up*w.height;
            Vector3 from=p-offset;
            int mask=w.height>0?PhysicsLayers.StaticsMask.value|PhysicsLayers.ShipsMask.value:
                PhysicsLayers.OnlySolid.value;
            for(float start=0;step>0 && start<horizon && start<best;start+=step){
                float t=Mathf.Min(start+step,horizon);
                Vector3 to=p+v*(t/(1+.5f*drag*t))+Physics.gravity*(.5f*gravity*t*t)-offset;
                float distance=(to-from).magnitude;
                float fraction=float.PositiveInfinity;
                if(distance>.001f){
                    // A single linecast can stop at the store itself. Search the
                    // whole segment for the nearest independent contact.
                    int count=Physics.RaycastNonAlloc(from,(to-from)/distance,hits,distance,mask,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<count;i++){
                        var contact=hits[i];
                        if(m){
                            var body=contact.rigidbody;
                            if(body==m.rb || (body && w.pilot && SameRelease(w.group,body)))continue;
                        }
                        fraction=Mathf.Min(fraction,contact.distance/distance);
                    }
                }
                if(from.y>=Datum.LocalSeaY && to.y<Datum.LocalSeaY){
                    float sea=(from.y-Datum.LocalSeaY)/(from.y-to.y);
                    if(sea<fraction && SurfaceY(Vector3.Lerp(from,to,sea))<=Datum.LocalSeaY+.05f)fraction=sea;
                }
                if(fraction<=1){
                    float arrival=start+fraction*(t-start);
                    if(arrival<best){best=arrival;hit=Vector3.Lerp(from,to,fraction)+offset;}
                    break;
                }
                from=to;
            }
            if(m && m.timeSinceSpawn+best<w.armDelay)return float.PositiveInfinity;
            return best;
        }
    }
}
