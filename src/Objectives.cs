using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using NuclearOption.SavedMission.Objectives;
using UnityEngine;
using RoutePoint = NuclearOption.SavedMission.Objectives.Waypoint;

namespace TracerCam
{
    public sealed partial class Director
    {
        // Positions can move every frame. The original route index survives a change
        // of step even if the next point has the same coordinates and list slot.
        struct MarkerId : IEquatable<MarkerId>
        {
            internal Objective task;
            internal object item;
            internal int step;
            public bool Equals(MarkerId other)
            {
                return task==other.task && ReferenceEquals(item,other.item) && step==other.step;
            }
            public override bool Equals(object other){return other is MarkerId && Equals((MarkerId)other);}
            public override int GetHashCode(){return task.GetHashCode()^item.GetHashCode()^step;}
        }
        struct Marker
        {
            internal MarkerId id;
            internal Unit unit;
            internal Vector3 center;
            internal float radius;
        }
        sealed class ObjectiveCue
        {
            internal readonly List<MarkerId> group=new List<MarkerId>();
            internal float expires;
        }

        static class PendingItems<T>
        {
            static readonly FieldInfo list=AccessTools.Field(typeof(CompleteOrderObjective<T>),"completeList");
            internal static IObjectiveList<T> Read(Objective task)
            {
                return list==null?null:list.GetValue(task) as IObjectiveList<T>;
            }
        }
        static readonly FieldInfo reachItems=AccessTools.Field(typeof(ReachUnitsObjective),"toCheck");
        readonly List<SavedAirbase> markedBases=new List<SavedAirbase>();
        Action<SavedAirbase> addMarkedBase;
        readonly HashSet<MarkerId> seenObjectives=new HashSet<MarkerId>();
        readonly List<Marker> visibleMarkers=new List<Marker>();
        readonly List<ObjectiveCue> pendingObjectives=new List<ObjectiveCue>();
        ObjectiveCue activeObjective;
        MissionRunner objectiveMission;
        FactionHQ objectiveFaction;
        Aircraft objectivePlane;
        float scanAt,objectiveStart,objectiveElevation;
        Vector3 objectiveBearing;
        int objectiveFrame;

        void ResetObjectives()
        {
            objectiveMission=null;objectiveFaction=null;objectivePlane=null;
            activeObjective=null;pendingObjectives.Clear();seenObjectives.Clear();
            visibleMarkers.Clear();markedBases.Clear();
            scanAt=0;objectiveFrame=-1;
        }

        void AddMarker(Objective task,object item,int step,Vector3 center,float radius,Unit unit)
        {
            if(item==null || !(center.sqrMagnitude<float.MaxValue) || !(radius>0 && radius<float.MaxValue))return;
            visibleMarkers.Add(new Marker{
                id=new MarkerId{task=task,item=item,step=step},center=center,radius=radius,unit=unit
            });
        }
        void UnitMarker(Objective task,object item,int step,SavedUnit saved,GlobalPosition published)
        {
            Unit unit;
            if(saved==null || !UnitRegistry.TryGetUnit(saved.UniqueName,out unit,false) ||
               !unit || unit.disabled || !unit.gameObject.activeInHierarchy)return;
            // Reject a missing or stale entry rather than revealing an unrelated unit.
            Vector3 center=unit.transform.position;
            if((center-published.ToLocalPosition()).sqrMagnitude>100*100)return;
            float radius=Mathf.Max(3.5f,unit.maxRadius);
            if(unit.definition){
                var def=unit.definition;
                radius=Mathf.Max(radius,.5f*Mathf.Max(def.height,Mathf.Max(def.width,def.length)));
                if(!(unit is Aircraft))center+=Vector3.up*Mathf.Max(.8f,def.height*(unit is Ship ? .24f : .42f));
            }
            AddMarker(task,item,step,center,Mathf.Clamp(radius,3.5f,450f),unit);
        }

        // Only consult the current, published markers after the local faction,
        // active status and Hidden checks. Never walk the mission's future targets.
        void ReadMarkers(Objective task)
        {
            if(task==null || task.Status!=ObjectiveStatus.Running || task.FactionHQ!=objectiveFaction ||
               task.SavedObjective==null || task.SavedObjective.Hidden)return;
            var positional=task as IObjectiveWithPosition;
            if(positional==null)return;
            var positions=positional.Positions;
            if(positions==null || positions.Count==0)return;
            if(task is ReachWaypointsObjective){
                var route=PendingItems<RoutePoint>.Read(task) as CompleteOrderList<RoutePoint>;
                if(route==null || route.ToCheck.Count!=positions.Count)return;
                for(int i=0;i<positions.Count;i++){
                    var step=route.ToCheck[i];
                    var marker=positions[i];
                    if(step.Item==null || step.Item.GlobalPosition.Value!=marker.Position)continue;
                    AddMarker(task,step.Item,step.Index,marker.Position.ToLocalPosition(),
                        Mathf.Clamp(marker.Range??90f,45f,380f),null);
                }
            }else if(task is DestroyUnitObjective){
                var targets=PendingItems<SavedUnit>.Read(task) as CompleteOrderList<SavedUnit>;
                if(targets==null)return;
                // The game omits unresolved names from Positions, but leaves them
                // in ToCheck for a later spawn. Consume one point per resolved name.
                int pos=0;
                for(int i=0;i<targets.ToCheck.Count && pos<positions.Count;i++){
                    var target=targets.ToCheck[i];
                    Unit live;
                    if(target.Item!=null && UnitRegistry.TryGetUnit(target.Item.UniqueName,out live,false))
                        UnitMarker(task,target.Item,target.Index,target.Item,positions[pos++].Position);
                }
            }else if(task is ReachUnitsObjective && reachItems!=null){
                var targets=reachItems.GetValue(task) as List<ReachUnitsObjective.TargetUnit>;
                if(targets==null || targets.Count!=positions.Count)return;
                for(int i=0;i<targets.Count;i++){
                    var target=targets[i];
                    if(target!=null)UnitMarker(task,target,0,target.Unit,positions[i].Position);
                }
            }else if(task is CaptureAirbaseObjective){
                var sites=PendingItems<SavedAirbase>.Read(task);
                if(sites==null)return;
                if(addMarkedBase==null)addMarkedBase=markedBases.Add;
                markedBases.Clear();sites.ForeachNotComplete(addMarkedBase);
                if(markedBases.Count!=positions.Count)return;
                for(int i=0;i<markedBases.Count;i++){
                    var site=markedBases[i];
                    Airbase live;
                    if(site==null || !site.TryGetAirbase(out live) || !live || live.CurrentHQ==objectiveFaction ||
                       site.Center!=positions[i].Position)continue;
                    AddMarker(task,site,0,site.Center.ToLocalPosition(),Mathf.Clamp(site.CaptureRange*.55f,90,850),null);
                }
            }
        }

        int FindMarker(MarkerId id)
        {
            for(int i=0;i<visibleMarkers.Count;i++)if(visibleMarkers[i].id.Equals(id))return i;
            return -1;
        }
        int FirstVisible(ObjectiveCue cue)
        {
            foreach(var id in cue.group){
                int n=FindMarker(id);
                if(n>=0)return n;
            }
            return -1;
        }
        static bool Nearby(Marker anchor,Marker other)
        {
            if(anchor.id.task!=other.id.task)return false;
            float reach=Mathf.Clamp(3*(anchor.radius+other.radius),65,450);
            return (anchor.center-other.center).sqrMagnitude<=reach*reach;
        }
        void RecordCue(Marker marker,float now)
        {
            for(int i=pendingObjectives.Count-1;i>=0;i--){
                var cue=pendingObjectives[i];
                int n=FirstVisible(cue);
                if(n>=0 && Nearby(visibleMarkers[n],marker)){cue.group.Add(marker.id);return;}
            }
            if(pendingObjectives.Count>=4)pendingObjectives.RemoveAt(0);
            var nextCue=new ObjectiveCue{expires=now+30};
            nextCue.group.Add(marker.id);pendingObjectives.Add(nextCue);
        }
        void ScanObjectives(Aircraft ac)
        {
            if(!showObjectives.Value || objectiveSeconds.Value<=0 || !ac || !ac.NetworkHQ ||
               MissionManager.Runner==null || GameManager.gameState!=GameState.SinglePlayer){
                if(objectiveMission!=null)ResetObjectives();
                return;
            }
            bool baseline=objectiveMission!=MissionManager.Runner || objectiveFaction!=ac.NetworkHQ || objectivePlane!=ac;
            if(baseline){
                ResetObjectives();
                objectiveMission=MissionManager.Runner;objectiveFaction=ac.NetworkHQ;objectivePlane=ac;
            }
            float now=Time.time;
            if(activeObjective!=null && (Time.frameCount>objectiveFrame+1 || now-objectiveStart>=objectiveSeconds.Value))
                activeObjective=null;
            if(!baseline && now<scanAt)return;
            scanAt=now+.10f;
            visibleMarkers.Clear();
            List<Objective> tasks;
            if(MissionPosition.TryGetActiveObjectives(objectiveFaction,out tasks) && tasks!=null)
                foreach(var task in tasks)ReadMarkers(task);
            for(int i=pendingObjectives.Count-1;i>=0;i--){
                var cue=pendingObjectives[i];
                if(now>=cue.expires || FirstVisible(cue)<0)pendingObjectives.RemoveAt(i);
            }
            foreach(var marker in visibleMarkers)
                if(seenObjectives.Add(marker.id) && !baseline)RecordCue(marker,now);
        }

        // Refresh only the selected task on drawing frames. No queued position
        // crosses a floating-origin shift, a weapon shot or a change of route.
        bool ResolveCue(ObjectiveCue cue,out Marker focus,out float radius)
        {
            focus=default(Marker);radius=0;
            List<Objective> tasks;
            var task=cue.group[0].task;
            if(!MissionPosition.TryGetActiveObjectives(objectiveFaction,out tasks) ||
               tasks==null || !tasks.Contains(task))return false;
            visibleMarkers.Clear();ReadMarkers(task);
            int first=FirstVisible(cue);
            if(first<0)return false;
            focus=visibleMarkers[first];
            Vector3 low=focus.center,high=low;
            foreach(var marker in visibleMarkers){
                if(!Nearby(focus,marker))continue;
                low=Vector3.Min(low,marker.center);high=Vector3.Max(high,marker.center);
            }
            Vector3 center=(low+high)*.5f;
            foreach(var marker in visibleMarkers)
                if(Nearby(focus,marker))radius=Mathf.Max(radius,(marker.center-center).magnitude+marker.radius);
            focus.center=center;
            return true;
        }

        bool ClearObjectiveSight(Vector3 center,Vector3 eye,Unit subject)
        {
            var delta=eye-center;
            int count=Physics.RaycastNonAlloc(center,delta.normalized,hits,delta.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var hit=hits[i];
                if(hit.distance<.55f || (subject && hit.transform.IsChildOf(subject.transform)))continue;
                return false;
            }
            return true;
        }

        bool FrameObjective(CameraStateManager cam,Marker focus,float radius,bool first)
        {
            var center=focus.center;
            if(!focus.unit){
                // A waypoint's elevation can be below the local terrain or sea.
                RaycastHit ground;
                if(Physics.Raycast(center+Vector3.up*2500,Vector3.down,out ground,2500,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))center.y=ground.point.y;
                center.y=Mathf.Max(center.y,WaterManager.GetPositionOnWater(center).y)+radius*.07f;
            }
            if(first){
                objectiveElevation=focus.unit?(focus.unit is Aircraft?17:26):48;
                Vector3 approach=objectivePlane.transform.position-center;
                if(focus.unit){
                    var body=focus.unit.transform;
                    var side=Vector3.Dot(approach,body.right)<0?-1:1;
                    approach=body.right*side-body.forward*.65f;
                }
                objectiveBearing=Vector3.ProjectOnPlane(approach,Vector3.up).normalized;
                if(objectiveBearing.sqrMagnitude<.5f)objectiveBearing=Vector3.back;
            }
            float u=Mathf.SmoothStep(0,1,(Time.time-objectiveStart)/Mathf.Max(.01f,objectiveSeconds.Value));
            Vector3 bearing=Quaternion.AngleAxis(12*u,Vector3.up)*objectiveBearing;
            // Begin wide for context. Stay outside the subject's bounding sphere
            // while drawing in, and climb above ridges instead of clipping closer.
            float distance=radius*Mathf.Lerp(4.8f,3.9f,u);
            for(float pitch=objectiveElevation;pitch<=86;pitch=Mathf.Min(86,pitch+16)){
                float tilt=pitch*Mathf.Deg2Rad;
                Vector3 eye=center+distance*(Mathf.Cos(tilt)*bearing+Mathf.Sin(tilt)*Vector3.up);
                if(ClearObjectiveSight(center,eye,focus.unit)){
                    objectiveElevation=pitch;
                    ShowEvent(cam,eye,center,Mathf.Lerp(43,35,u));
                    return true;
                }
                if(pitch>=86)break;
            }
            return false;
        }

        bool ShowObjective(CameraStateManager cam)
        {
            if(objectiveMission==null || !objectivePlane || objectiveMission!=MissionManager.Runner)return false;
            while(activeObjective!=null || pendingObjectives.Count>0){
                bool first=activeObjective==null;
                if(first){
                    activeObjective=pendingObjectives[0];pendingObjectives.RemoveAt(0);
                    objectiveStart=Time.time;
                }
                Marker focus;float radius;
                if((!first || Time.time<activeObjective.expires) && ResolveCue(activeObjective,out focus,out radius) &&
                   FrameObjective(cam,focus,radius,first)){
                    objectiveFrame=Time.frameCount;
                    return true;
                }
                activeObjective=null;
            }
            return false;
        }
    }
}
