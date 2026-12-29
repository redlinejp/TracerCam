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
            public float checkAt, expected;
            public GlobalPosition forecast;
        }

        readonly List<Watch> stores=new List<Watch>(32);
        readonly List<Watch> rounds=new List<Watch>(128);
        Aircraft watching;
        bool scannedNuclear;
        float linkedUntil;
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
        bool RegisterBullet(Unit owner,BulletSim.Bullet b,BulletSim sim,Gun gun)
        {
            var ac=owner as Aircraft;
            if(!ac || !showGuns.Value || GameManager.gameState!=GameState.SinglePlayer ||
               !GameManager.IsLocalAircraft(ac))return false;
            WatchPilot(ac);
            var w=new Watch{bullet=b,gun=true,info=gun?gun.info:null,
                automatic=Automatic(ac,sim,gun),direction=b.velocity.normalized};
            if(BulletEnded(w))return false; // AddBullet already traced the first tick.
            rounds.Add(w);
            return !w.automatic;
        }
        bool BulletEnded(Watch w)
        {
            var b=w.bullet;
            if(b.active && !b.impacted)return false;
            // A proximity burst clears active without setting impacted. Reject
            // ordinary lifetime or low-speed expiry, including a spent tracer.
            bool proximity=b.proximityFuse && b.destructTimer>0 && w.info &&
                b.velocity.sqrMagnitude>=.02f*w.info.muzzleVelocity*w.info.muzzleVelocity;
            if(showGuns.Value && (b.impacted || proximity))
                Arrived(b,b.position.ToLocalPosition(),w.direction,false,true,w.automatic);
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
        bool RegisterMissile(Missile m)
        {
            if(!m || m.disabled || GameManager.gameState!=GameState.SinglePlayer)return false;
            var info=m.GetWeaponInfo();
            if(!info)return false;
            // The parent dispenser is still the owner here. The game reparents
            // submunitions to the launching aircraft on the next fixed update.
            var parent=m.owner as Missile;
            Unit owner=parent?parent.owner:m.owner;
            Aircraft ac;
            if(!GameManager.GetLocalAircraft(out ac) || !ac || ac.disabled ||
               (!info.nuclear && owner!=ac))return false;
            var w=new Watch{store=m,info=info,nuclear=info.nuclear,gun=info.gun,
                bomb=info.bomb || info.glideBomb || parent,direction=m.transform.forward};
            if(!EnabledFor(w))return false;
            WatchPilot(ac);
            if(StoreIndex(m)>=0)return false;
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
            stores.Add(w);
            return !w.nuclear && !parent && owner==ac;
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
            Arrived(m,m.transform.position,w.direction,w.nuclear,w.gun,w.automatic);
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
                    if(info && info.nuclear)RegisterMissile(m);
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
        void Track(ref Watch w,Vector3 p,Vector3 v)
        {
            if(v.sqrMagnitude>1)w.direction=v.normalized;
            float lead=w.nuclear?nuclearLead.Value:leadSeconds.Value;
            if(lead<=0)return;
            float now=Time.time;
            if(now>=w.checkAt){
                Vector3 hit;
                float time=Forecast(w,p,v,lead,out hit);
                w.expected=now+time;
                w.forecast=hit.ToGlobalPosition();
                // Limit physics queries during long bursts. Keep passing the
                // live projectile to the director every render frame.
                w.checkAt=now+Mathf.Min(lead*.25f,time<=lead?.04f:.1f);
            }
            float eta=w.expected-now;
            if(eta<=lead)
                Approach(w.store?(object)w.store:w.bullet,p,w.direction,Mathf.Max(0,eta),
                    w.nuclear,w.gun,w.automatic,w.forecast.ToLocalPosition());
        }
        static float Forecast(Watch w,Vector3 p,Vector3 v,float horizon,out Vector3 hit)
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
                RaycastHit contact;
                float fraction=float.PositiveInfinity;
                if(distance>.001f && Physics.Linecast(from,to,out contact,mask,QueryTriggerInteraction.Ignore) &&
                   (!m || contact.rigidbody!=m.rb))fraction=contact.distance/distance;
                if(from.y>=Datum.LocalSeaY && to.y<Datum.LocalSeaY)
                    fraction=Mathf.Min(fraction,(from.y-Datum.LocalSeaY)/(from.y-to.y));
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
