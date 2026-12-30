using UnityEngine;

namespace TracerCam
{
    // Shared by the camera and the Options diagram. Always use pixels from
    // the pilot's viewport first, then scale the diagram uniformly.
    internal static class InsetLayout
    {
        internal const int Width=3,Height=2;
        internal static int Fit(int screenWidth,int screenHeight,float width,float top,Rect slot,out Rect frame)
        {
            int units;
            if(slot.width>=Width && slot.height>=Height){
                units=Mathf.Max(1,Mathf.FloorToInt(Mathf.Min(slot.width/Width,slot.height/Height)));
                int w=units*Width,h=units*Height;
                frame=new Rect(Mathf.Round(slot.center.x-w*.5f),Mathf.Round(slot.center.y-h*.5f),w,h);
            }else{
                units=Mathf.Clamp(Mathf.RoundToInt(screenWidth*width/Width),1,
                    Mathf.Max(1,Mathf.FloorToInt(screenHeight*.4f/Height)));
                int border=Mathf.Max(6,Mathf.RoundToInt(screenHeight*.018f));
                frame=new Rect(screenWidth-border-Width*units,Mathf.Round(screenHeight*top),Width*units,Height*units);
            }
            return Mathf.Min(540/Height,units);
        }
    }
}
