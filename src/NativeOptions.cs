using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TracerCam
{
    // The menu clones this page when a pilot selects the tab. No live camera
    // state or draft values are stored on the inactive template.
    internal sealed class NativeOptions : MonoBehaviour
    {
        [SerializeField] internal TMP_FontAsset Face;
        void Start(){Director.OpenNativePage(this);}
    }

    public sealed partial class Director
    {
        const string NativeTab="TracerCamTab";
        SettingsMenu settings;
        SettingsMenuButton tab;
        CameraOptions nativePage;

        void ConnectNative()
        {
            try {
                MenuGuard.Install(hooks);
                Hook(typeof(SettingsMenu),"Start","AddNativeTab",false);
                Hook(typeof(SettingsMenu),"OpenMenu","RouteCameraTab",true);
            } catch(Exception e) {
                Logger.LogWarning("Native camera settings unavailable. "+e.Message);
            }
        }
        static void AddNativeTab(SettingsMenu __instance)
        {
            if(!instance || !instance.isActiveAndEnabled || !__instance)return;
            try {instance.InsertTab(__instance);}
            catch(Exception e){instance.Logger.LogWarning("Could not add the TracerCam tab. "+e.Message);}
        }
        void InsertTab(SettingsMenu menu)
        {
            settings=menu;
            SettingsMenuButton hud=null,flight=null;
            foreach(var b in menu.GetComponentsInChildren<SettingsMenuButton>(true)){
                if(b.name==NativeTab)return;
                if(b.name=="FlightviewTab")flight=b;
                if(b.MenuPrefab && b.MenuPrefab.GetComponent<HUDSettings>())hud=b;
            }
            if(!hud || (flight && Hosted))return;
            var holder=new GameObject("TracerCam template");
            holder.SetActive(false);
            holder.transform.SetParent(menu.transform,false);
            var template=new GameObject("TracerCam",typeof(RectTransform));
            var rect=(RectTransform)template.transform;
            rect.SetParent(holder.transform,false);
            rect.anchorMin=Vector2.zero;
            rect.anchorMax=Vector2.one;
            rect.sizeDelta=rect.anchoredPosition=Vector2.zero;
            var label=hud.GetComponentInChildren<TMP_Text>(true);
            template.AddComponent<NativeOptions>().Face=label?label.font:TMP_Settings.defaultFontAsset;
            var list=(RectTransform)hud.transform.parent;
            tab=UnityEngine.Object.Instantiate(hud,list,false);
            tab.name=NativeTab;
            tab.MenuPrefab=template;
            tab.transform.SetSiblingIndex((flight?flight:hud).transform.GetSiblingIndex()+1);
            var caption=tab.GetComponentInChildren<TMP_Text>(true);
            if(caption)caption.text="TracerCam";
            var column=list.GetComponent<VerticalLayoutGroup>();
            if(column){
                column.childAlignment=TextAnchor.MiddleCenter;
                float height=column.padding.vertical+(list.childCount-1)*column.spacing;
                foreach(RectTransform child in list)height+=child.rect.height;
                list.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
        }

        // OpenMenu normally destroys the previous editor. When a Flightview
        // layout is already open, keep it alive behind its own camera subpage.
        static bool RouteCameraTab(SettingsMenu __instance,SettingsMenuButton __0)
        {
            var d=instance;
            if(!d || !d.isActiveAndEnabled || !__0 || !d.settingsPage ||
                d.settingsPage.GetComponentInParent<SettingsMenu>()!=__instance)return true;
            try {
                if(__0==d.tab)return !d.settingsPage.OpenFromTab();
                if(__0.name=="FlightviewTab")d.settingsPage.ReturnToLayout();
            }catch(Exception e){d.Logger.LogWarning("Could not switch camera pages. "+e.Message);}
            return true;
        }
        internal static void OpenNativePage(NativeOptions host)
        {
            if(!instance || !instance.isActiveAndEnabled || !host)return;
            try{
                instance.nativePage=CameraOptions.Create(instance,host,null);
                instance.nativePage.OpenFromTab();
            }catch(Exception e){instance.Logger.LogWarning("Could not open TracerCam settings. "+e.Message);}
        }
    }
}
