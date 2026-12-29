using HarmonyLib;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        static readonly System.Reflection.FieldInfo sensorCamera=AccessTools.Field(typeof(TargetCam),"cam");
        static readonly System.Reflection.FieldInfo sensorForward=AccessTools.Field(typeof(TargetCam),"camMountForward");
        TargetCam sensor;
        Camera optics;
        Transform forwardMount;
        RenderTexture podPicture;
        int lastPod=-1;
        float returnAt, burstStart, lastRoundTime=float.NegativeInfinity;
        bool waitForRelease, burstVisible;
        bool PodMode { get { return mode==Mode.Auto && (inset.Value || carryShot); } }

        void ResetPreview()
        {
            returnAt=0;
            lastRoundTime=float.NegativeInfinity;
            waitForRelease=burstVisible=false;
        }

        // Measure the gap in simulation time so slow motion doesn't turn a
        // single burst into a series of cuts. Only the first tracer renews it.
        bool AcceptRound()
        {
            if(Time.time-lastRoundTime>.3f){
                burstStart=Time.unscaledTime;
                waitForRelease=burstVisible=false;
            }
            lastRoundTime=Time.time;
            return !waitForRelease;
        }

        void CheckPreview()
        {
            // Renew only when we pick up the new burst, never for each trailing
            // round or for a missile returning from the background.
            if(phase==Phase.Gun && lit && !burstVisible && started>=burstStart){
                burstVisible=true;
                returnAt=0;
            }
            if(returnAt==0 || Time.unscaledTime<returnAt)return;

            // At low time scales the next weapon may still be inside the
            // clearance radius. Bridge that gap with the pod and start its
            // clock only after the new camera actually renders.
            if(pendingLaunch && flights.Count>0){
                FollowMissile(flights[flights.Count-1]);
                return;
            }
            var nextTracer=lead.Live?lead:tail;
            if(!burstVisible && nextTracer.Live && nextTracer.time>=burstStart){
                if(nextTracer.bullet==tail.bullet)tail=default(Tracer);
                lead=default(Tracer);
                FollowRound(nextTracer.bullet,nextTracer.time);
                burstVisible=true;
                returnAt=0;
                return;
            }
            waitForRelease=burstVisible;
            Finish(true);
        }

        void ShowPod(CameraStateManager cam)
        {
            Aircraft ac;
            // A HUD-only view can keep the cockpit state but turn its render
            // camera off. Suppress only the duplicate panel, never a weapon cut.
            if(!Flying(out ac) || !Available(cam,ac) || !ac.targetCam || !ac.targetCam.gameObject.activeInHierarchy ||
                (!showCockpitPod.Value && cam.currentState==cam.cockpitState && cam.cockpitCamRender &&
                 cam.cockpitCamRender.isActiveAndEnabled)){
                HideInset();
                return;
            }
            if(sensor!=ac.targetCam || !optics){
                sensor=ac.targetCam;
                optics=sensorCamera==null?null:sensorCamera.GetValue(sensor) as Camera;
                forwardMount=sensorForward==null?null:sensorForward.GetValue(sensor) as Transform;
            }
            if(!optics){HideInset();return;}
            // Borrow the final cockpit image, including the game's own camera
            // overlays. Only 'picture' belongs to TracerCam and can be released.
            if(optics.isActiveAndEnabled && optics.targetTexture){
                HideInset();
                LayoutInset();
                podPicture=optics.targetTexture;
            }else{
                // With no lock the game powers down the camera. Look through
                // its forward mount without disturbing the gimbal or target list.
                if(!forwardMount){HideInset();return;}
                ShowInset(cam.mainCamera,forwardMount.position,ac.transform.rotation,10f,optics);
                podPicture=picture;
                lastFeed=-1;
            }
            lastPod=Time.frameCount;
        }
    }
}
