using BepInEx.Configuration;
using UnityEngine;

namespace TracerCam
{
    internal enum Command { Display, Mode, Angle, Speed, Stop, Cockpit, Count }

    internal sealed partial class FlightShortcuts
    {
        internal const string Module="TracerCam";
        internal const int Count=(int)Command.Count;
        internal static readonly string[] Titles={
            "Switch display","Cycle mode","Camera angle","Slow motion","Stop camera","Cockpit pod"
        };
        internal static readonly string[] Also={
            "Inset or full screen","Off, Auto or manual","Chase, side, overhead",
            "Cycle playback speed","Restore normal speed","Toggle idle inset"
        };
        private static readonly string[] Names={"Display","Mode","Angle","Speed","Stop","Cockpit pod"};
        private static readonly KeyCode[] Keys={KeyCode.F5,KeyCode.F6,KeyCode.F7,KeyCode.F8,KeyCode.F9,KeyCode.F10};
        internal static KeyboardShortcut Default(int i){return new KeyboardShortcut(Keys[i],KeyCode.RightControl);}
        private static bool Continuous(int i){return false;}
    }
}
