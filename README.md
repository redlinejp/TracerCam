# TracerCam 0.6.5

**[Download TracerCam ZIP](https://github.com/redlinejp/TracerCam/releases/latest/download/TracerCam.zip)** · [All releases](https://github.com/redlinejp/TracerCam/releases) · [Build from source](BUILD.md)

A live, single-player cinematic camera for Nuclear Option on Windows.

## Screenshots

The timeline is from TracerCam 0.6.5 running on its own. The two flight captures show 0.5.0 with the optional Flightview HUD. The camera also works with the stock HUD. [Jump to installation](#installation-and-upgrades).

**Arrange the camera sequence**

[![Target, Launch, Flight and Impact clips with the launch angle controls](screenshots/timeline.jpg)](screenshots/timeline.jpg)

**Follow the shot**

The inset tracks the missile from the side while the main view stays in the cockpit.

[![A launched missile leaves the cockpit view while the upper-right camera follows it from the side](screenshots/missile-tracking.png)](screenshots/missile-tracking.png)

**Watch the impact**

The camera holds on the splash so you can see where the round landed without turning the aircraft.

[![The cockpit faces the coastline as the inset shows a splash at sea](screenshots/water-impact.png)](screenshots/water-impact.png)

## First flight

On a fresh setup, TracerCam starts in **Auto** with all four scenes on. In chase or HUD-only view, pick an enemy to briefly see the targeting camera. If you are using Nuclear Option’s chase view on its own, turn on its HUD so the game can select targets and run the pod. In the modeled cockpit, the targeting screen is already visible and its duplicate stays off by default.

Fire a missile. The inset looks back at your aircraft for up to 0.85 game seconds, follows the missile and dissolves to a view of the impact site. The camera frames the hit even if terrain blocks your targeting pod, then pulls back to show the area around the blast. The window closes between events. **Right Ctrl + F9** turns TracerCam off. **Right Ctrl + F6** from Off rearms Auto.

### Steadier viewing

In **Auto** the inset blends between weapon shots over 0.18 seconds. Angle changes are spaced at least 0.34 real seconds apart. If several rounds compete for the view, the inset can briefly hold the current frame and skip an intermediate angle. It closes when the event ends. During a salvo, the camera ignores other rounds from the same release when estimating the impact point. An actual collision still comes from Nuclear Option.

The conventional impact camera holds one direction, checks ground clearance and limits how quickly it can pan or pull back. It ignores isolated jumps in the estimated impact point. The game's explosion effects remain visible. For fewer changes, turn off **Launch** and **Flight** on **Timeline**. Turn off **Impact** to skip the impact camera.

## Settings

Open **Options → TracerCam**. With Flightview 0.5.6 installed, open **Options → Flightview → TracerCam**. The camera keeps its own settings in either setup.

- In **Camera**, choose **Startup mode**, **Weapon camera angle** and the display type. **Cockpit target preview** controls the extra pod view in the modeled cockpit. Use **Landing camera** to choose which aircraft can show an approach.
- Open **Timeline** to turn **Target**, **Launch**, **Flight** and **Impact** on or off separately. Choose a scene to edit it. For example, **Launch camera side** and **Launch view duration** change the first shot after release. Choose a sample weapon and drag the slider or select **Play sequence**. If needed, **Start Auto in a window** sets up the display for this sequence.
- **Events → When to show the camera** lets you select guns and tracers, missiles and rockets, bombs, nuclear detonations and new objectives. All five start on.
- **Timing** sets the target preview, launch duration and times before and after impact. The labels show whether each timer uses real time or game time. Choose **Weapons**, **Nuclear** or **Objective**, then **Play sample**. A white tick marks impact. The yellow line shows elapsed time.
- With Flightview, choose **Position on HUD** to move or resize the inset. TracerCam fits its 3:2 picture inside the grid frame. **Use corner position** restores the size and margin controls. Corner width defaults to 20% of the screen. Height is capped at 40%.
- **Reset TracerCam** restores this tab. **Discard all edits** asks before dropping changes across tabs. **Save all changes** writes every edited tab. A startup mode change applies to your next aircraft.

### Rebind buttons

Open **Options → TracerCam → Controls** or, with Flightview installed, **Options → Flightview → Controls → TracerCam**. You can rebind each action. Switch between camera settings and shortcuts, then save both together.

Each action has a **Keyboard or mouse** slot and two controller slots. For example, bind an Xbox button in **Controller slot 1** and a joystick button in **Controller slot 2**. Press any one of the assigned buttons or keys to use the action. The slots are independent of connection order.

- Use a device assigned to your pilot in Nuclear Option. Select a digital button the game recognizes. Set axes, triggers reported as axes, calibration and native flight actions in the game's own Controls menu.
- Click a slot, then press your key, mouse button or controller button. Choose **Clear binding** to remove only that slot. Cancel with **Esc**, **Cancel**, or a 12-second timeout.
- An asterisk marks unsaved changes. The reset button names the controls it affects. **Discard all edits** asks before dropping changes across tabs. **Save all changes** writes every edited tab.
- The editor checks for duplicate shortcuts across Flightview, AceTargeting and TracerCam. If a modifier already operates a control on its own, clear or change it before using it in a combination. For example, use Right Alt in a new shortcut if Left Alt controls the camera. A warning about a native control means both actions could run. Check other mods separately. Changing shortcuts leaves the game's bindings alone.
- If you see **Offline**, reconnect the controller or bind a replacement. For **Unassigned**, assign the device to your pilot in the game’s Controls menu. When no persistent device ID is available, the model must be unique. Two indistinguishable devices cannot share this fallback.

## When the PIP window opens

| Event | Before | After | What the camera shows |
| --- | ---: | ---: | --- |
| Nuclear detonation | 2 s | 8 s | A continuous pullback from the incoming weapon to the blast site and rising cloud, from any side. |
| Your weapons | 1 s | 2.5 s | The impact camera takes over on approach. Nearby hits can share one view. |
| Mission marker | — | 5 s | A new visible objective, newly revealed target or next waypoint. |
| Your automatic guns | 1 s | 2.5 s | Approach and impact at lower priority. |

The table lists the default priority from highest to lowest. Adjust the before and after times for conventional and nuclear weapons separately. A zero lead starts the shot on impact. A zero hold skips the aftermath. The impact and objective timers in Auto follow game time.

This is live footage. A short flight, interception or unexpected course change can leave less warning. The camera may briefly show an expected impact that never happens. Only an actual impact or detonation starts the hold. A view of an impact does not confirm a hit. Scenery can block a shot.

Mission views wait for a marker visible to your side. Existing markers at aircraft entry and text-only objectives do not open the window. TracerCam frames units, groups, airbases and route locations. A moving target keeps the same introduction. While a higher priority view plays, up to four introductions can wait for up to 30 seconds of game time. Completed, hidden or replaced markers are skipped.

**Launch** looks back from ahead of the aircraft. **Auto** chooses the firing side. Pick **Left** or **Right** to set it yourself. **Flight** stays with a weapon or tracer. A short burst or salvo shares a launch shot. Short flights compress the cuts and very short ones can skip the middle view. The impact view never switches back to the pod.

To get just the final approach and hit, turn **Launch** and **Flight** off. Turn **Target** off as well to hide selection previews. The four scene switches replace the old launch-preview choice. Existing lead and hold times are kept when updating.

## Display and controls

**Target preview.** In Auto with the inset enabled, select, add or switch to a different target. The preview lasts two real seconds from the first live frame. Another deliberate selection restarts it. A new map selection can open one preview when you return to flight. Automatic fills, target promotion and holding a lock leave the timer alone. Set **Timing → Target preview** to zero to turn these previews off. Launch timing is independent.

The view uses the aircraft’s targeting camera, which can frame the whole group. Losing the target or feed closes the preview. If a shot takes over, the old preview ends. Use **Camera → Cockpit target preview** to show the same timed view alongside the aircraft’s physical instrument. This defaults to off. TracerCam leaves all targeting decisions with the game or your targeting mod.

**Landing camera.** Under **Camera → Landing camera**, VTOLs and helicopters start enabled. Other aircraft and the duplicate cockpit view start disabled. The game must also allow a live landing feed for your aircraft. The inset closes on touchdown, gear retraction or loss of video. An event can interrupt the picture, which returns only if the approach is still active.

| Shortcut | Action |
| --- | --- |
| Right Ctrl + F5 | Switch PIP and full screen. The selection is saved. |
| Right Ctrl + F6 | Cycle Off → Auto → Missiles → Guns → Impacts → Off. |
| Right Ctrl + F7 | Cycle Chase → Side → Overhead. |
| Right Ctrl + F9 | Close the camera and set TracerCam to Off. |
| Right Ctrl + F10 | Toggle timed target previews in the modeled cockpit. This setting is saved. |

PIP keeps your flight view and HUD. **Hide HUD in full screen** hides native overlays and Flightview instruments during full-screen shots. **Time after impact** applies to dedicated tracking modes and ordinary full-screen shots. **Max missile tracking time** limits dedicated missile tracking. Auto follows the live shot for its flight time.

The dedicated modes retain the earlier controls. **Missiles** follows shots using the game’s missile system, **Guns** follows rounds, and **Impacts** waits for the tracked shot to land. TracerCam leaves game speed alone. If you upgraded from an older version, any saved speed shortcut is ignored. Rendering a second view can reduce frame rate.

## Installation and upgrades

Built for Nuclear Option 0.35.4 and BepInEx 5.4.23.6 x64. No aircraft, weapon or HUD mod is required.

1. Close Nuclear Option. Extract the ZIP.
2. With Nuclear Option Mod Manager, choose **Library → Add from File**, select **TracerCam.dll** and enable it. For a manual installation, put the DLL in the game’s `BepInEx\plugins` folder.
3. Keep only one copy installed. When updating through the manager, disable the old version and close the manager. Back up the disabled DLL outside the game folder, replace it, then re-enable it. Refresh any saved mod packs before reapplying them.
4. Start the game. TracerCam keeps existing settings in `BepInEx\config\redlinejp.tracercam.cfg`. If a previous setup starts in Off, select Auto and save, or reset to the new defaults.

To remove TracerCam, disable and uninstall it through your manager or remove the manually installed DLL with the game closed. Flightview may have its own basic camera when TracerCam is absent.

## Source and compatibility

[Plugin source](src/) · [Build instructions](BUILD.md)

The plugin works alone or with the other four mods. We checked the plugins together and separately on Nuclear Option 0.35.4. The flight trials used an isolated single-player game and simulated inputs. Physical controllers, Steam Deck and multiplayer still need separate testing.

Other Nuclear Option mods — [CI-22B](https://github.com/redlinejp/CI-22B) · [GP-06-Crossfire](https://github.com/redlinejp/GP-06-Crossfire) · [Flightview](https://github.com/redlinejp/Flightview) · [AceTargeting](https://github.com/redlinejp/AceTargeting)
