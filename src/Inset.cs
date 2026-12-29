using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
using NuclearOption.Effects.VolumetricClouds;
using HarmonyLib;
using System.Collections.Generic;

namespace TracerCam
{
    public sealed partial class Director
    {
        ConfigEntry<bool> inset, showCockpitPod;
        ConfigEntry<float> width, top, preview;
        Camera feed;
        GlobalPosition gunEye;
        RenderTexture picture;
        Rect frame;
        int lastFeed=-1;

        UniversalAdditionalCameraData feedData;
        ScriptableRenderPass particles;

        // Smoke, exhaust and bright tracers use a separate draw pass. Keep cloud
        // simulation and its full-resolution history on the flight camera alone.
        static ScriptableRenderPass ParticlePass(ScriptableRenderer renderer)
        {
            var list=AccessTools.Field(typeof(ScriptableRenderer),"m_RendererFeatures");
            var effects=list==null?null:list.GetValue(renderer) as List<ScriptableRendererFeature>;
            if(effects!=null)foreach(var effect in effects){
                if(!(effect is VolumetricCloudFeature) || !effect.isActive)continue;
                var field=AccessTools.Field(typeof(VolumetricCloudFeature),"preCloudObjectsPass");
                if(field!=null)return field.GetValue(effect) as ScriptableRenderPass;
            }
            return null;
        }
        void BeginInset(ScriptableRenderContext context,Camera camera)
        {
            if(camera==feed && particles!=null)feedData.scriptableRenderer.EnqueuePass(particles);
        }

        void ConfigureInset()
        {
            display=Key("Display",KeyCode.F5,"Switch between picture in picture and full screen.");
            cockpitPodKey=Key("Cockpit pod",KeyCode.F10,"Toggle the idle pod inset in the modeled cockpit.");
            inset=Config.Bind("Picture in picture","Enabled",true,"Keep the pilot view during shots.");
            showCockpitPod=Config.Bind("Picture in picture","Show pod in cockpit",false,
                "Show the pod between Auto shots even when the cockpit panel is visible. Weapon shots always appear.");
            preview=Config.Bind("Picture in picture","Auto shot seconds",3f,new ConfigDescription(
                "Real seconds before Auto returns to the pod. Zero follows the full shot.",new AcceptableValueRange<float>(0,30)));
            width=Config.Bind("Picture in picture","Width",.20f,new ConfigDescription(
                "Fraction of screen width. Capped at 40% of screen height.",new AcceptableValueRange<float>(.18f,.42f)));
            top=Config.Bind("Picture in picture","Top margin",.105f,new ConfigDescription(
                "Fraction of screen height reserved above the window for instruments.",new AcceptableValueRange<float>(.01f,.35f)));
        }
        void HideInset()
        {
            if(feed && feed.enabled)feed.enabled=false;
            lastFeed=lastPod=-1;
            podPicture=null;
        }
        void ReleasePicture()
        {
            if(feed)feed.targetTexture=null;
            if(picture){picture.Release();Destroy(picture);}
            picture=null;
        }
        void DestroyInset()
        {
            RenderPipelineManager.beginCameraRendering-=BeginInset;
            particles=null;feedData=null;
            HideInset();
            ReleasePicture();
            if(feed)Destroy(feed.gameObject);
            feed=null;
            sensor=null;optics=null;forwardMount=null;
        }
        // Use the native display's 3:2 aspect for every view. A cut changes
        // the contents of the panel without shifting the frame or clipping text.
        const int PanelWidth=3, PanelHeight=2;
        int LayoutInset()
        {
            Rect box;
            if(TryGrid(out box)){
                // Use the saved grid center. Fit the complete 3:2 image inside
                // the editor's slot even if Flightview uses a wider preview.
                int steps=Mathf.Max(1,Mathf.FloorToInt(Mathf.Min(box.width/3,box.height/2)));
                int w=steps*PanelWidth,h=steps*PanelHeight;
                frame=new Rect(Mathf.Round(box.center.x-w*.5f),Mathf.Round(box.center.y-h*.5f),w,h);
                return Mathf.Min(540/PanelHeight,steps);
            }
            int units=Mathf.Clamp(Mathf.RoundToInt(Screen.width*width.Value/PanelWidth),1,
                Mathf.Max(1,Mathf.FloorToInt(Screen.height*.4f/PanelHeight)));
            int border=Mathf.Max(6,Mathf.RoundToInt(Screen.height*.018f));
            frame=new Rect(Screen.width-border-PanelWidth*units,Mathf.Round(Screen.height*top.Value),PanelWidth*units,PanelHeight*units);
            return Mathf.Min(540/PanelHeight,units);
        }
        void ShowInset(Camera world,Vector3 position,Quaternion rotation,float lens,Camera pod=null)
        {
            // One independent base camera. Do not clone the audio listener, input,
            // HUD, cockpit camera stack, or any gameplay components.
            if(!feed){
                var go=new GameObject("TracerCam inset");
                go.SetActive(false);
                feed=go.AddComponent<Camera>();
                feed.CopyFrom(world);
                feed.enabled=false;
                feed.allowHDR=true;
                feed.rect=new Rect(0,0,1,1);
                feed.allowMSAA=false;
                feed.allowDynamicResolution=false;
                feed.useOcclusionCulling=false;
                feed.depth=world.depth-2;
                var data=go.AddComponent<UniversalAdditionalCameraData>();
                feedData=data;
                data.renderType=CameraRenderType.Base;
                data.renderPostProcessing=true;
                data.requiresDepthTexture=true;
                data.requiresColorTexture=true;
                data.allowXRRendering=false;
                data.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
                var main=world.GetComponent<UniversalAdditionalCameraData>();
                if(main && main.cameraStack!=null)foreach(var layer in main.cameraStack){
                    if(!layer)continue;
                    var settings=layer.GetComponent<UniversalAdditionalCameraData>();
                    if(settings && settings.renderPostProcessing){ data.volumeLayerMask=settings.volumeLayerMask;break; }
                }
                particles=ParticlePass(data.scriptableRenderer);
                RenderPipelineManager.beginCameraRendering+=BeginInset;
                go.SetActive(true);
            }
            int units=LayoutInset();
            if(!picture || picture.width!=units*PanelWidth || !picture.IsCreated()){
                ReleasePicture();
                picture=new RenderTexture(units*PanelWidth,units*PanelHeight,24,RenderTextureFormat.ARGBHalf);
                picture.name="TracerCam live";
                picture.filterMode=FilterMode.Bilinear;
                if(!picture.Create())throw new System.InvalidOperationException("Cannot create the inset render target.");
                feed.targetTexture=picture;
            }
            feed.cullingMask=pod?pod.cullingMask:world.cullingMask;
            feed.nearClipPlane=pod?2f:.12f;
            feed.farClipPlane=pod?pod.farClipPlane:world.farClipPlane;
            feed.transform.SetPositionAndRotation(position,rotation);
            feed.fieldOfView=pod || eventLens || phase==Phase.Impact?lens:lens*.79f;
            feed.aspect=(float)PanelWidth/PanelHeight;
            feed.ResetWorldToCameraMatrix();
            feed.ResetProjectionMatrix();
            feed.ResetCullingMatrix();
            feed.enabled=true;
            if(!pod){
                if(phase==Phase.Gun)gunEye=feed.transform.GlobalPosition();
                lastFeed=Time.frameCount;
                lastPod=-1;
                podPicture=null;
            }
        }
        void DrawInset()
        {
            if(Event.current.type!=EventType.Repaint)return;
            var image=lastPod==Time.frameCount?podPicture:lastFeed==Time.frameCount && shown?picture:null;
            if(!image || !image.IsCreated())return;
            Color prev=GUI.color;
            int depth=GUI.depth;
            try{
                GUI.depth=-100;
                float edge=Mathf.Max(1,Mathf.Round(Screen.height/1080f));
                GUI.color=new Color(.025f,.04f,.05f,.88f);
                GUI.DrawTexture(new Rect(frame.x-2*edge,frame.y-2*edge,frame.width+4*edge,frame.height+4*edge),Texture2D.whiteTexture);
                GUI.color=new Color(.68f,.76f,.78f,.82f);
                GUI.DrawTexture(new Rect(frame.x-edge,frame.y-edge,frame.width+2*edge,frame.height+2*edge),Texture2D.whiteTexture);
                GUI.color=Color.white;
                GUI.DrawTexture(frame,image,ScaleMode.ScaleToFit,false);
            }finally{GUI.color=prev;GUI.depth=depth;}
        }
    }
}
