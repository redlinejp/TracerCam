using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace TracerCam
{
    // A selection is a short request, not a property of the target list.
    // The native camera owns its aim, its overlay and its texture.
    internal sealed class PodWindow
    {
        const float StartLimit=.75f;
        static readonly FieldInfo CameraField=AccessTools.Field(typeof(TargetCam),"cam");
        static readonly FieldInfo ModeField=AccessTools.Field(typeof(TargetCam),"currentMode");
        static readonly FieldInfo VerticalField=AccessTools.Field(typeof(TargetCam),"vtolLandingCam");

        Aircraft owner;
        Unit requested;
        bool fromMap,landing,watching;
        float startBy,until,seconds;
        int armedFrame=-1,lastImage=-1;
        TargetCam sensor;
        Camera optics;
        bool vertical;
        internal Action<RenderTexture> Present;
        internal bool Watching { get { return watching; } }

        internal static bool InCockpit(CameraStateManager view)
        {
            return view.currentState==view.cockpitState &&
                (!view.cockpitCamRender || view.cockpitCamRender.isActiveAndEnabled);
        }

        internal void Selected(Aircraft plane,Unit target,bool map)
        {
            if(!plane || !target || target.disabled)return;
            owner=plane;
            requested=target;
            fromMap=map;
            startBy=Time.unscaledTime+StartLimit;
            until=0;
            lastImage=-1;
        }

        // Only a new map pick may survive the map being open.
        internal void Close(bool keepMap=false)
        {
            if(!keepMap || !fromMap)ClearRequest();
            if(watching)RenderPipelineManager.endCameraRendering-=Rendered;
            watching=false;
            sensor=null;
            optics=null;
            armedFrame=lastImage=-1;
        }

        void ClearRequest()
        {
            owner=null;
            requested=null;
            fromMap=false;
            until=0;
        }

        internal void Prepare(Aircraft ac,CameraStateManager view,float duration,bool cockpitPod,
            bool verticalLanding,bool otherLanding,bool cockpitLanding)
        {
            bool cockpit=InCockpit(view);
            bool approach=ac.radarAlt>.2f && PlayerSettings.landingCam!=0 &&
                (ac.gearState==LandingGear.GearState.Extending || ac.gearState==LandingGear.GearState.LockedExtended);
            if(!ReferenceEquals(requested,null)){
                if(fromMap)startBy=Time.unscaledTime+StartLimit;
                fromMap=false;
                if(owner!=ac || !requested || requested.disabled || !ac.weaponManager ||
                   !ac.weaponManager.CheckIsTarget(requested) || duration<=0 || (cockpit && !cockpitPod) ||
                   (until==0 ? Time.unscaledTime>=startBy : Time.unscaledTime>=until || lastImage<Time.frameCount-1))
                    ClearRequest();
            }
            if((!requested && !approach) || !ac.targetCam || !ac.targetCam.gameObject.activeInHierarchy ||
               CameraField==null || ModeField==null){Close();return;}
            if(sensor!=ac.targetCam || !optics){
                sensor=ac.targetCam;
                optics=CameraField.GetValue(sensor) as Camera;
                vertical=VerticalField!=null && (bool)VerticalField.GetValue(sensor);
            }
            landing=(TargetCam.CamMode)ModeField.GetValue(sensor)==TargetCam.CamMode.landingMode;
            if(landing){
                ClearRequest();
                if(!approach || (cockpit && !cockpitLanding) || VerticalField==null ||
                    !(vertical ? verticalLanding : otherLanding && PlayerSettings.landingCam!=1)){
                    Close();return;
                }
            }else if(!requested){Close();return;}

            // The next HUD update may power up a cold pod. Bound this wait
            // before the first image and end an interrupted feed immediately.
            if(!optics || !optics.isActiveAndEnabled || !optics.targetTexture){
                if(landing || until!=0)Close();
                return;
            }
            seconds=duration;
            armedFrame=Time.frameCount;
            if(!watching){
                RenderPipelineManager.endCameraRendering+=Rendered;
                watching=true;
            }
        }

        // An allocated texture can still contain a previous frame. Stamp the
        // inset only after the actual native camera rendered on this frame.
        void Rendered(ScriptableRenderContext context,Camera camera)
        {
            if(camera!=optics || armedFrame!=Time.frameCount || lastImage==armedFrame ||
               !camera || !camera.isActiveAndEnabled || !sensor)return;
            var image=camera.targetTexture;
            if(!image || !image.IsCreated())return;
            if(!landing){
                if(!requested || requested.disabled || !owner || !owner.weaponManager ||
                   !owner.weaponManager.CheckIsTarget(requested))return;
                if(until==0)until=Time.unscaledTime+seconds;
            }
            lastImage=armedFrame;
            Present(image);
        }
    }
}
