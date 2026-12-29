# TracerCam 0.5.1

**[Download TracerCam ZIP](https://github.com/redlinejp/TracerCam/releases/latest/download/TracerCam.zip)** · [All releases](https://github.com/redlinejp/TracerCam/releases) · [Build from source](BUILD.md)

A live, single-player cinematic camera for Nuclear Option on Windows.

## Screenshots

In-game screenshots of TracerCam 0.5.0 with the optional Flightview HUD. The camera also works with the stock HUD. [Jump to installation](#installation-and-upgrades).

**Follow the shot**

The inset tracks the missile from the side while the main view stays in the cockpit.

[![A launched missile leaves the cockpit view while the upper-right camera follows it from the side](screenshots/missile-tracking.png)](screenshots/missile-tracking.png)

**Watch the impact**

The camera holds on the splash so you can see where the round landed without turning the aircraft.

[![The cockpit faces the coastline as the inset shows a splash at sea](screenshots/water-impact.png)](screenshots/water-impact.png)

## First flight

Take control of an aircraft. On a fresh setup, TracerCam starts in **Auto** with **Impact only** selected. The PIP window stays hidden in the cockpit until an event begins. In chase and HUD-only views it shows the targeting pod between events when available.

Fire at a distant target. The camera tracks your shot in the background, opens the window on the final approach, then holds on the impact. You keep control of your aircraft throughout. **Right Ctrl + F9** stops the camera and restores normal speed. Press **Right Ctrl + F6** once from Off to rearm Auto.

## Settings

Open **Options → TracerCam**. With Flightview 0.4.6 installed, open **Options → Flightview → TracerCam**. The camera keeps its own settings in either setup.

- **Camera** controls startup mode, starting angle, PIP or full screen, cockpit pod visibility, window size, launch preview length and feedback.
- **Events** controls the Auto PIP window. Choose **Impact only** or **Launch and impact**. Toggle guns and cannons, missiles and rockets, bombs, nuclear weapons and objectives independently. All five switches start on.
- **Save settings** applies changes. **Back** discards unsaved edits. **Reset defaults** lets you review the defaults before saving. A change to Start mode takes effect on your next aircraft.
- **Use Flightview grid** is available inside the Flightview layout editor. Save the camera settings, position the window, then choose **Save layout** in Flightview. TracerCam fits the complete 3:2 picture inside the panel. With the grid off, the default width is 20% of the screen. Height is capped at 40%.

### Rebind buttons

Open **Options → TracerCam → Controls** or, with Flightview installed, **Options → Flightview → Controls → TracerCam**. You can also open Controls from the camera settings. All six commands in the table below are rebindable. Saving controls leaves pending camera and event edits intact.

Each action accepts **Keyboard or mouse** plus two **Gamepad or joystick** buttons. To use both an Xbox controller and a flight stick, select slot **1** and press the Xbox button you want, then select slot **2** and press the stick button. Either slot accepts either device. The numbers identify alternatives for the action, independent of USB port or connection order.

- Use a device assigned to your pilot in Nuclear Option. Select a digital button the game recognizes. Set axes, triggers reported as axes, calibration and native flight actions in the game's own Controls menu.
- Press **Esc** or wait 12 seconds to cancel capture. **Clear** removes one slot. **Reset defaults** previews this page's original bindings. **Revert changes** discards edits. Choose **Save controls** before switching pages. Other settings have separate Save buttons.
- The editor checks for duplicate shortcuts across Flightview, AceTargeting and TracerCam. A warning about a native control means both actions could run. Check other mods separately. Changing shortcuts leaves the game's bindings alone.
- If you see **Check device**, reconnect the controller or select the slot and press a button on the replacement. When no persistent device ID is available, the model must be unique. Two indistinguishable devices cannot share this fallback.

## When the PIP window opens

| Event | Before | After | What the camera shows |
| --- | ---: | ---: | --- |
| Nuclear detonation | 2 s | 8 s | A continuous pullback from the incoming weapon to the blast site and rising cloud, from any side. |
| Your weapons | 2 s | 3 s | A final approach and impact, including misses. Nearby impacts share one view. |
| Mission marker | — | 5 s | A new visible objective, newly revealed target or next waypoint. |
| Your automatic guns | 2 s | 3 s | The same timing as your other weapons, at lower priority. |

The table lists the default priority from highest to lowest. Adjust the before and after times for conventional and nuclear weapons separately. A zero lead starts the shot on impact. A zero hold skips the aftermath. The Events timers follow game speed.

This is live footage. A short flight, interception or unexpected course change can leave less warning. The camera may briefly show an expected impact that never happens. Only an actual impact or detonation starts the hold. A view of an impact does not confirm a hit. Scenery can block a shot.

Mission views wait for a marker visible to your side. Existing markers at aircraft entry and text-only objectives do not open the window. TracerCam frames units, groups, airbases and route locations. A moving target keeps the same introduction. While a higher priority view plays, up to four introductions can wait for up to 30 seconds of game time. Completed, hidden or replaced markers are skipped.

**Launch and impact** adds a brief view after a missile or visible tracer clears your aircraft. The default preview lasts three real seconds, even in slow motion. Zero lets the shot continue. Automatic gunfire only gets an impact view.

## Display and controls

In Auto, **Pod in cockpit** duplicates the physical screen between shots if you want a closer look. The live feed includes the targeting display’s markings. With no lock and the camera powered down, the view looks ahead from the pod mount when available. Aircraft without a working mount can still show events. TracerCam does not change your target selection.

| Shortcut | Action |
| --- | --- |
| Right Ctrl + F5 | Switch PIP and full screen. The selection is saved. |
| Right Ctrl + F6 | Cycle Off → Auto → Missiles → Guns → Impacts → Off. |
| Right Ctrl + F7 | Cycle Chase → Side → Overhead. |
| Right Ctrl + F8 | Cycle 100% → 50% → 25% → 10% → 100% of the starting game speed. |
| Right Ctrl + F9 | Cancel, disarm and release slow motion. |
| Right Ctrl + F10 | Show or hide the idle cockpit pod. The selection is saved. |

PIP keeps your flight view and HUD. Full screen replaces the flight view during a shot. **Clean full screen** hides native overlays. **Manual impact hold** applies to the dedicated tracking modes and ordinary full-screen shots. **Missile timeout** limits launch tracking. The automatic PIP impact tracker continues independently of the launch preview.

The dedicated modes retain the earlier controls. **Missiles** follows shots using the game’s missile system, **Guns** follows rounds, and **Impacts** waits for the tracked shot to land. Slow motion affects the whole game. Rendering a second view can reduce frame rate.

## Installation and upgrades

Built for Nuclear Option 0.35.4 and BepInEx 5.4.23.6 x64. No aircraft, weapon or HUD mod is required.

1. Close Nuclear Option. Extract the ZIP.
2. With Nuclear Option Mod Manager, choose **Library → Add from File**, select **TracerCam.dll** and enable it. For a manual installation, put the DLL in the game’s `BepInEx\plugins` folder.
3. Keep only one copy installed. When updating through the manager, disable the old version and close the manager. Back up the disabled DLL outside the game folder, replace it, then re-enable it. Refresh any saved mod packs before reapplying them.
4. Start the game. TracerCam keeps existing settings in `BepInEx\config\redlinejp.tracercam.cfg`. If a previous setup starts in Off, select Auto and save, or reset to the new defaults.

To remove TracerCam, disable and uninstall it through your manager or remove the manually installed DLL with the game closed. Flightview may have its own basic camera when TracerCam is absent.

## Source and compatibility

[Plugin source](src/) · [Build instructions](BUILD.md)

This mod can be installed on its own. The five standalone plugins passed offline loader checks individually and together on Nuclear Option 0.35.4. Controls were checked offline using simulated controller inputs. Physical controllers, gameplay and Steam Deck operation still need in-game verification.

Other Nuclear Option mods — [CI-22B](https://github.com/redlinejp/CI-22B) · [GP-06-Crossfire](https://github.com/redlinejp/GP-06-Crossfire) · [Flightview](https://github.com/redlinejp/Flightview) · [AceTargeting](https://github.com/redlinejp/AceTargeting)
