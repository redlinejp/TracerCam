using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        Camera painted;
        Vector3 oldPosition;
        Quaternion oldRotation;
        float oldLens;
        Camera hiddenCockpit, overlay;
        int overlayMask;
        readonly Dictionary<CanvasGroup,float> transparent=new Dictionary<CanvasGroup,float>();

        void Fade(Component component)
        {
            if(!component)return;
            var group=component.GetComponent<CanvasGroup>();
            float previous=group?group.alpha:-1;
            if(!group)group=component.gameObject.AddComponent<CanvasGroup>();
            if(!transparent.ContainsKey(group))transparent.Add(group,previous);
            group.alpha=0;
        }
        void HideOverlays(CameraStateManager cam)
        {
            if(cam.cockpitCamRender && cam.cockpitCamRender!=cam.mainCamera && cam.cockpitCamRender.enabled){
                hiddenCockpit=cam.cockpitCamRender;hiddenCockpit.enabled=false;
            }
            if(!clean.Value)return;
            if(hideHud!=null && flightview && flightview.isActiveAndEnabled){
                try{hideHud();}
                catch(System.Exception error){
                    hideHud=null;
                    Logger.LogWarning("Flightview clean shot unavailable. "+error.Message);
                }
            }
            var display=PhysicalHUDRoot.i;
            if(display && display.HUDOverlayCamera && display.HUDOverlayCamera!=cam.mainCamera){
                overlay=display.HUDOverlayCamera;overlayMask=overlay.cullingMask;
                overlay.cullingMask=0;
            }
            if(shown){
                foreach(var pair in transparent)if(pair.Key)pair.Key.alpha=0;
                return;
            }
            // Alpha preserves the game's nested target canvases and their input state.
            if(FlightHud.i)Fade(AccessTools.Field(typeof(FlightHud),"canvas").GetValue(FlightHud.i) as Canvas);
            Fade(MessageUI.i);
            Fade(DynamicMap.i);
        }
        void ReleaseOverlays()
        {
            foreach(var pair in transparent)if(pair.Key){
                if(pair.Value<0){pair.Key.alpha=1;Destroy(pair.Key);}
                else if(pair.Key.alpha==0)pair.Key.alpha=pair.Value;
            }
            transparent.Clear();
        }
        void RestoreFrame()
        {
            if(hiddenCockpit)hiddenCockpit.enabled=true;
            hiddenCockpit=null;
            if(overlay && overlay.cullingMask==0)overlay.cullingMask=overlayMask;
            overlay=null;
            if(painted){
                painted.transform.SetPositionAndRotation(oldPosition,oldRotation);
                painted.fieldOfView=oldLens;
            }
            painted=null;
        }
        void DisplayShot(CameraStateManager mgr,Vector3 eye,Quaternion rotation,float fov)
        {
            var c=mgr.mainCamera;
            if(inset.Value){
                ShowInset(c,eye,rotation,fov);
                shown=true;
                return;
            }
            HideOverlays(mgr);
            oldPosition=c.transform.position;oldRotation=c.transform.rotation;oldLens=c.fieldOfView;
            painted=c;
            c.transform.SetPositionAndRotation(eye,rotation);
            c.fieldOfView=fov;
            shown=true;
        }
    }
}
