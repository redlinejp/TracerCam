using BepInEx.Configuration;
using UnityEngine;

namespace TracerCam
{
    internal enum Command { Display, Mode, Angle, Stop, Cockpit, Count }

    internal sealed partial class FlightShortcuts
    {
        internal const string Module="TracerCam";
        internal const int Count=(int)Command.Count;
        internal static readonly string[] Titles={
            "Switch display","Cycle camera mode","Weapon camera angle","Stop TracerCam","Cockpit target preview"
        };
        internal static readonly string[] Also={
            "Window or full screen","Next mode or Off","Chase, side, overhead",
            "Sets mode to Off","Show or hide preview"
        };
        private static readonly string[] Names={"Display","Mode","Angle","Stop","Cockpit pod"};
        private static readonly KeyCode[] Keys={KeyCode.F5,KeyCode.F6,KeyCode.F7,KeyCode.F9,KeyCode.F10};
        internal static KeyboardShortcut Default(int i){return new KeyboardShortcut(Keys[i],KeyCode.RightControl);}
        private static bool Continuous(int i){return false;}
    }
}
