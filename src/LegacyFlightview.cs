using System;
using HarmonyLib;
using UnityEngine;

namespace TracerCam
{
    public sealed partial class Director
    {
        // Only earlier Flightview releases need this layout adapter. Current
        // builds own camera arbitration and publish a versioned HUD interface.
        void BindLegacyLayout(bool modern)
        {
            var assembly=flightview.GetType().Assembly;
            var page=assembly.GetType("Flightview.FlightviewPage");
            if(!modern && page!=null && AccessTools.Method(page,"Build")!=null)Hook(page,"Build","AddSettings",false);
            var feedType=assembly.GetType("Flightview.TracerFeed");
            var other=feedType==null?null:AccessTools.Method(feedType,"OtherCamera");
            if(other!=null && other.ReturnType==typeof(bool))Hook(feedType,"OtherCamera","OwnFeed",false);
            var data=AccessTools.Property(flightview.GetType(),"Data").GetValue(flightview,null);
            var layout=AccessTools.Field(data.GetType(),"Layout").GetValue(data);
            var frameMethod=AccessTools.Method(layout.GetType(),"VideoFrame",new[]{typeof(Rect)});
            var enabledMethod=AccessTools.PropertyGetter(layout.GetType(),"TraceEnabled");
            gridFrame=(Func<Rect,Rect>)Delegate.CreateDelegate(typeof(Func<Rect,Rect>),layout,frameMethod);
            gridEnabled=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),layout,enabledMethod);
        }

        static void OwnFeed(ref bool __result)
        {
            if(instance && instance.isActiveAndEnabled)__result=true;
        }
        static void AddSettings(MonoBehaviour __instance)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || !__instance)return;
            try{
                var sheet=__instance.transform.Find("Layout editor") as RectTransform;
                if(!sheet || sheet.Find("TracerCam settings"))return;
                if(sheet.Find("TracerCam") && !d.HasGrid)return;
                var options=CameraOptions.Create(d,__instance,sheet);
                d.settingsPage=options;
            }catch(Exception e){d.Logger.LogWarning("Could not add TracerCam settings. "+e.Message);}
        }
    }
}
