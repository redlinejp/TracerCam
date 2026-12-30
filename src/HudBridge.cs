using System;
using System.Collections.Generic;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        Action hideHud;
        Func<bool> gridEnabled;
        Func<Rect,Rect> gridFrame;

        private void BindHud(bool modern)
        {
            var api=flightview.GetType().GetMethod("GetTracerHudV1",Type.EmptyTypes);
            if(api!=null){
                var view=(IDictionary<string,Delegate>)api.Invoke(flightview,null);
                // Validate the whole interface before using any of it.
                var frame=(Func<Rect,Rect>)view["Frame"];
                var active=(Func<bool>)view["GridEnabled"];
                var hide=(Action)view["HideHud"];
                if(frame==null || active==null || hide==null)throw new InvalidOperationException("Incomplete camera interface.");
                gridFrame=frame;
                gridEnabled=active;
                hideHud=hide;
            }else BindLegacyLayout(modern);
        }

        internal bool HasGrid {get{return flightview && flightview.isActiveAndEnabled && gridEnabled!=null && gridFrame!=null;}}
        internal bool OnGrid
        {
            get{
                if(!HasGrid)return false;
                try{return gridEnabled();}
                catch(Exception error){ReleaseGrid(error);return false;}
            }
        }
        void ReleaseGrid(Exception error)
        {
            gridFrame=null;
            gridEnabled=null;
            Logger.LogWarning("Using TracerCam placement. "+error.Message);
        }
        bool TryGrid(out Rect box)
        {
            box=default(Rect);
            if(!OnGrid)return false;
            try{box=gridFrame(new Rect(0,0,Screen.width,Screen.height));}
            catch(Exception error){ReleaseGrid(error);return false;}
            return box.width>=3 && box.height>=2;
        }

        // Flightview uses this separately from the per-frame layout reservation.
        public bool HasInsetFrameV1
        {
            get{return this && isActiveAndEnabled && inset.Value &&
                (lastPod==Time.frameCount || (lastFeed==Time.frameCount && shown));}
        }
    }
}
