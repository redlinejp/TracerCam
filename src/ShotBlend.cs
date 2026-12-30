using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        RenderTexture previousImage;
        CutClock cuts;
        int mixingFrame=-1;

        void ReleasePrevious()
        {
            if(previousImage){
                previousImage.Release();
                Destroy(previousImage);
                previousImage=null;
            }
            mixingFrame=-1;
        }

        // Copy only at a cut. Flying the lens from the plane to a distant
        // impact would sweep it through kilometres of scenery in a few frames.
        void Snapshot(RenderTexture source)
        {
            if(!previousImage || !previousImage.IsCreated() ||
               previousImage.width!=source.width || previousImage.height!=source.height){
                ReleasePrevious();
                // The game writes arbitrary alpha into some camera textures.
                // Keep only RGB so the mix is controlled solely by elapsed time.
                var format=RenderTextureFormat.RGB111110Float;
                if(!SystemInfo.SupportsRenderTextureFormat(format))format=RenderTextureFormat.RGB565;
                previousImage=new RenderTexture(source.width,source.height,0,format);
                previousImage.name="TracerCam transition";
                if(!previousImage.Create()){
                    ReleasePrevious();
                    return;
                }
            }
            var old=RenderTexture.active;
            try{Graphics.Blit(source,previousImage);}
            finally{RenderTexture.active=old;}
        }

        bool HoldForCut(bool continuous)
        {
            int frameNumber=Time.frameCount;
            bool feedReady=lastFeed==frameNumber-1 && shown && feed && picture && picture.IsCreated();
            bool podReady=lastPod==frameNumber-1 && podPicture && podPicture.IsCreated();
            if(!inset.Value || !(feedReady || podReady)){
                cuts=default(CutClock);
                return false;
            }
            bool switchView=podReady || !continuous;
            float now=Time.unscaledTime;
            if(podReady)cuts=default(CutClock);
            if(switchView && !cuts.TryCut(now)){
                // Reevaluate the live candidates each frame. A short-lived
                // request disappears without ever becoming a separate shot.
                feed.enabled=false;
                lastFeed=renderedAt=mixingFrame=frameNumber;
                return true;
            }
            if(switchView)Snapshot(podReady?podPicture:picture);
            mixingFrame=frameNumber;
            return false;
        }

        void DrawDissolve()
        {
            if(mixingFrame!=Time.frameCount || !previousImage || !previousImage.IsCreated())return;
            float alpha=cuts.Opacity(Time.unscaledTime);
            if(alpha<=0)return;
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTexture(frame,previousImage,ScaleMode.ScaleToFit,true);
        }
    }
}
