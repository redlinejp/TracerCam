using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        readonly PodWindow pod=new PodWindow();
        RenderTexture podPicture;
        int lastPod=-1;
        bool PodMode { get { return mode==Mode.Auto && (inset.Value || carryShot); } }

        void PresentPod(RenderTexture image)
        {
            podPicture=image;
            lastPod=Time.frameCount;
        }
        void ShowPod(CameraStateManager cam)
        {
            HideInset();
            if(!focused || !inset.Value || BootHandler.IsBooting || !cam.mainCamera.enabled){
                pod.Close();return;
            }
            pod.Prepare(lastPlane,cam,showTarget.Value?targetSeconds.Value:0,showCockpitPod.Value,
                verticalLanding.Value,otherLanding.Value,cockpitLanding.Value);
            if(pod.Watching)LayoutInset();
        }
    }
}
