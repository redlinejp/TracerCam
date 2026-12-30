# Building TracerCam 0.6.5

Use a Windows x64 installation of Nuclear Option 0.35.4 with BepInEx 5.4.23.6 for Mono. The build uses Windows PowerShell 5.1 or PowerShell 7 and the 64-bit .NET Framework C# compiler. No other mod is required.

1. Download the source or clone the repository. Extract it outside the game folder.
2. Open PowerShell in the checkout. In Steam, browse Nuclear Option's local files and copy the game folder path.
3. Run these commands and paste the folder containing `NuclearOption.exe` when prompted.

```powershell
$game = Read-Host 'Nuclear Option folder'
.\Build.ps1 -GameDir $game
```

The script reads managed libraries from `NuclearOption_Data\Managed` and `BepInEx\core`. It writes [the plugin](#using-the-build) to `bin\TracerCam.dll`. No game libraries are distributed here. The build runs locally and leaves the installed game unchanged.

## Using the build

With the game closed, follow the [installation instructions](README.md) using the new DLL in place of the one in the release. Keep only one active copy. Restore the release DLL to undo local changes.

## Source guide

[Director](src/Director.cs) is the entry point. [Events](src/Events.cs), [Follow](src/Follow.cs) and [Framing](src/Framing.cs) handle tracking and composition. [Inset](src/Inset.cs) displays the camera. [Flightview](src/Flightview.cs) coordinates placement with the optional HUD plugin.

[ControlCatalog](src/ControlCatalog.cs) lists this mod's commands and defaults. [ControlSheet](src/ControlSheet.cs) draws the editor, [ShortcutEditor](src/ShortcutEditor.cs) checks pending changes and [FlightShortcuts](src/FlightShortcuts.cs) reads the saved buttons. Each plugin includes these files so it can run alone. [OptionsHub](src/OptionsHub.cs) manages tabs and saving. [MenuKit](src/MenuKit.cs) lays out the settings, and [MenuGuard](src/MenuGuard.cs) asks about unsaved changes before leaving Options. Each mod owns its data. The optional Flightview connection passes callbacks at runtime without a build dependency.

[CameraPreview](src/CameraPreview.cs) uses [InsetLayout](src/InsetLayout.cs) to draw the same frame as the camera. Its timing sample runs only in the menu.

[PilotSelections](src/PilotSelections.cs) observes native actions and subscribes to optional assisted selections. [HudBridge](src/HudBridge.cs) reads the versioned HUD interface and reports whether a picture is shown this frame. [ScreenOverlays](src/ScreenOverlays.cs) hides and restores the flight view. [LegacyFlightview](src/LegacyFlightview.cs) handles older releases separately.
