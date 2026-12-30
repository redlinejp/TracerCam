using UnityEngine;

namespace TracerCam
{
    internal enum CameraScene { None, Launch, Flight, Approach, Impact }
    internal enum ReleaseSide { Auto, Left, Right }

    // Wall-clock spacing protects the viewer at any game speed. Only an
    // adjacent, live inset can enter this clock. Hiding it clears the history.
    internal struct CutClock
    {
        internal const float Spacing=.34f, Blend=.18f;
        bool mixing;
        float start;

        internal bool TryCut(float now)
        {
            if(mixing && now-start<Spacing)return false;
            start=now;
            mixing=true;
            return true;
        }

        internal float Opacity(float now)
        {
            if(!mixing)return 0;
            float t=Mathf.Clamp01((now-start)/Blend);
            return 1-t*t*(3-2*t);
        }
    }

    // The editor supplies the duration of a sample shot. In the air we only
    // know the elapsed time and, occasionally, a prediction of time to go.
    internal struct ShotPlan
    {
        internal float releaseEnd,approachAt;

        internal static ShotPlan For(float duration,bool launch,bool flight,bool impact,float lookBack,float lead)
        {
            float first=launch?Mathf.Min(duration,lookBack):0;
            float last=impact?Mathf.Min(duration,lead):0;
            // Reserve a readable middle shot on a close pass. For a point-blank
            // hit there's only time for a launch and the strike.
            if(flight && duration>=.9f){
                first=Mathf.Min(first,duration*.31f);
                last=Mathf.Min(Mathf.Min(last,duration*.34f),duration-first-CutClock.Spacing);
            }else if(launch && last>0){
                first=Mathf.Min(first,duration*.55f);
                last=Mathf.Min(last,duration-first);
                // A brief gap after a short, user-set launch must not
                // insert a few frames from a third point of view.
                if(flight && duration-last-first<CutClock.Spacing)first=duration-last;
            }else if(flight)last=Mathf.Min(last,duration*.5f);
            return new ShotPlan{releaseEnd=first,approachAt=duration-last};
        }
        internal static CameraScene Choose(float elapsed,float remaining,bool launch,bool flight,bool impact,
            float lookBack,float lead,float wallTimeRatio=1)
        {
            var plan=For(elapsed+remaining,launch,flight,impact,lookBack,lead);
            if(impact && lead>0 && remaining<=lead){
                if(elapsed>=plan.approachAt)return CameraScene.Approach;
                // If the middle view cannot finish a cut before the last view
                // is due, go directly to the strike while it is still live.
                if(launch && flight && elapsed>=plan.releaseEnd &&
                   (plan.approachAt-plan.releaseEnd)*wallTimeRatio<CutClock.Spacing)return CameraScene.Approach;
            }
            if(elapsed<plan.releaseEnd)return CameraScene.Launch;
            if(flight)return CameraScene.Flight;
            return CameraScene.None;
        }
    }
}
