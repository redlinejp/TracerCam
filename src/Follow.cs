using System.Collections.Generic;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        // Store launch time even while a shot is out of view. A handoff must
        // never give an old missile a new timeout or revive a pooled object.
        struct Flight
        {
            public Missile weapon;
            public float time;
        }
        readonly List<Flight> flights=new List<Flight>(8);
        bool LatestWins { get { return mode==Mode.Auto || mode==Mode.Missiles; } }

        struct Tracer
        {
            public BulletSim.Bullet bullet;
            public float time;
            public bool Live {
                get { return bullet!=null && bullet.active && !bullet.impacted && bullet.tracer &&
                    Time.unscaledTime-time<10; }
            }
        }
        Tracer lead, tail;
        Missile pendingLaunch;
        bool lit;
        void ClearBurst(){lead=tail=default(Tracer);lit=false;pendingLaunch=null;}
        void QueueTracer(BulletSim.Bullet b)
        {
            // Hold a steady shot on the leader. Keep just the newest trailing
            // round so a sustained burst can outlast its first impact.
            pendingLaunch=null;
            tail=new Tracer{bullet=b,time=Time.unscaledTime};
            if((phase!=Phase.Gun || !lit) && !lead.Live)lead=tail;
        }
        void Cut(float time)
        {
            started=time;right=Vector3.zero;
            // Preserve the same HUD groups across a full-screen cut. Unity
            // defers destruction, so releasing and reacquiring would lose them.
            if(shown){RestoreFrame();HideInset();shown=false;}
        }
        void FollowRound(BulletSim.Bullet b,float time)
        {
            // An impact can leave only a very recent trailing tracer. Preserve
            // the live inset through that handoff within the same burst.
            if(PodMode && phase==Phase.Gun && lit && b.tracer && shown && burstVisible)
                started=time;
            else Cut(time);
            missile=null;round=b;lit=b.tracer;
            phase=Phase.Gun;forward=b.velocity.normalized;
        }
        void Forget(Missile m)
        {
            if(pendingLaunch==m)pendingLaunch=null;
            for(int i=flights.Count-1;i>=0;i--)
                if(flights[i].weapon==m)flights.RemoveAt(i);
        }
        void Prune()
        {
            for(int i=flights.Count-1;i>=0;i--){
                var f=flights[i];var m=f.weapon;
                if(!m || m.disabled || !m.isActiveAndEnabled || m.owner!=host ||
                   Time.unscaledTime-f.time>limit.Value){
                    if(m==pendingLaunch)pendingLaunch=null;
                    flights.RemoveAt(i);
                }
            }
        }
        void NewMissile(Missile m)
        {
            var f=new Flight{weapon=m,time=Time.unscaledTime};
            lead=tail=default(Tracer);
            if(LatestWins){
                Forget(m);
                flights.Add(f);
                // The new missile can still be inside the camera's clearance
                // radius. Hold the previous framing until the new shot is ready.
                if(shown && (phase==Phase.Missile || phase==Phase.Gun)){pendingLaunch=m;return;}
            }
            returnAt=0;
            FollowMissile(f);
        }
        void FollowMissile(Flight f)
        {
            if(f.weapon==pendingLaunch)returnAt=0;
            Cut(f.time);
            round=null;lit=false;missile=f.weapon;pendingLaunch=null;
            phase=Phase.Missile;forward=missile.transform.forward;
        }
        bool Resume()
        {
            Prune();
            if(flights.Count==0)return false;
            FollowMissile(flights[flights.Count-1]);
            return true;
        }
        void SelectLiveShot(Aircraft ac)
        {
            Prune();
            bool ended=phase==Phase.Gun && (round.impacted || !round.active ||
                Time.unscaledTime-started>10 || (lit && !round.tracer));
            if(phase!=Phase.Gun || !lit || ended){
                if(!lead.Live)lead=tail;
                // Keep showing the missile until the first tracer clears the aircraft.
                if(lead.Live && (phase!=Phase.Missile || (lead.bullet.position.ToLocalPosition()-ac.transform.position).sqrMagnitude>=2500)){
                    FollowRound(lead.bullet,lead.time);
                    if(lead.bullet==tail.bullet)tail=default(Tracer);
                    lead=default(Tracer);
                    return;
                }
            }
            if(phase==Phase.Missile){
                if(flights.Count==0){Finish(true);return;}
                var newest=flights[flights.Count-1];
                if(newest.weapon!=missile && (!missile || missile.disabled || !missile.isActiveAndEnabled ||
                    missile.owner!=host || Time.unscaledTime-started>limit.Value || Separated(ac,newest)))
                    FollowMissile(newest);
            }else if(ended){
                if(!Resume() && !round.impacted)Finish(true);
            }else if(phase==Phase.Gun && flights.Count>0){
                var newest=flights[flights.Count-1];
                if(newest.weapon==pendingLaunch && Separated(ac,newest))FollowMissile(newest);
            }
        }
        static bool Separated(Aircraft ac,Flight flight)
        {
            return (flight.weapon.transform.position-ac.transform.position).sqrMagnitude>=324;
        }
    }
}
