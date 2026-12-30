using HarmonyLib;

namespace TracerCam
{
    // The game's sidebar replaces its current prefab and Back destroys the
    // menu. Intercept only our active instance, before either operation.
    internal static class MenuGuard
    {
        internal static void Install(Harmony owner)
        {
            owner.Patch(AccessTools.Method(typeof(SettingsMenu),"OpenMenu"),
                prefix:new HarmonyMethod(typeof(MenuGuard),"Switch"));
            owner.Patch(AccessTools.Method(typeof(SettingsMenu),"CloseSettingsMenu"),
                prefix:new HarmonyMethod(typeof(MenuGuard),"Close"));
        }
        private static bool Switch(SettingsMenu __instance,SettingsMenuButton __0)
        {
            if(!__instance || !__0)return true;
            var menu=__instance;
            var button=__0;
            var hub=menu.GetComponentInChildren<OptionsHub>(false);
            return !hub || hub.AllowExit(button.name,()=>{if(menu && button)menu.OpenMenu(button);});
        }
        private static bool Close(SettingsMenu __instance)
        {
            if(!__instance)return true;
            var menu=__instance;
            var hub=menu.GetComponentInChildren<OptionsHub>(false);
            return !hub || hub.AllowExit(null,()=>{if(menu)menu.CloseSettingsMenu();});
        }
    }
}
