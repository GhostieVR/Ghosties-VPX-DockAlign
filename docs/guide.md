# DockAlign user guide

[Back to the project page](../README.md)

- [What you'll need](#what-youll-need)
- [Updating](#updating)
- [VPX setup](#vpx-setup)
- [Choosing your cabinet](#choosing-your-cabinet)
- [Setup wizard and plugin updates](#setup-wizard-and-plugin-updates)
- [Getting started with the Arcade2TV-XR](#getting-started-with-the-arcade2tv-xr)
- [Using the built-in VPX 10.9 games list](#using-the-built-in-vpx-109-games-list)
- [VR cabinet preview](#vr-cabinet-preview)
- [Returning to the games list](#returning-to-the-games-list)
- [Keep the position you found in VR](#keep-the-position-you-found-in-vr)
- [Fine-tune the fit](#fine-tune-the-fit)
- [Table profiles](#table-profiles)
- [Cabinet controls](#cabinet-controls)
- [Cabinet tuning](#cabinet-tuning)
- [Status and backups](#status-and-backups)
- [Troubleshooting](#troubleshooting)
- [Settings, backups and removal](#settings-backups-and-removal)
- [Reporting an issue](#reporting-an-issue)
- [Building from source](#building-from-source)

## What you'll need

- Windows x64 and a working PC VR setup that can already play a VPX table through OpenXR.
- **Visual Pinball X 10.8.1 BGFX x64** with matching scripts (builds **5436** and **6935**), or the **10.9.0 beta 7267** editions described under [VPX setup](#vpx-setup).
- Two tracked VR controllers and fixed holders on the cabinet.
- Alignment works with other cabinets that can hold the two controllers in a repeatable position. For the included control layout, the original **X-Arcade Arcade2TV-XR** connected by USB in **purple Pinball/Solo mode**. The physical plunger accessory is optional.

Verified executables allow alignment automatically. Other eligible builds require approval the first time you use alignment. VPX 10.8.0 is unsupported for alignment. The original XR is the only cabinet with a built-in control layout in this release.

## Updating

1. Close **VPX** and **DockAlign**.
2. Extract the ZIP. Copy the **contents** of the extracted DockAlign folder into your existing DockAlign folder.
3. Replace matching files when prompted. **Keep your settings folder** to preserve your calibration, controls and tuning.

### If you use automatic alignment

Before launching a table, reopen DockAlign and select **Automatic alignment → Install or refresh**. This updates the plugin inside VPX.

If you use the plugin in several VPX folders, repeat this step for each one. Then select your usual player at the top of the main window.

On your first table after updating, wait until the table is visible in VR. Wake and dock both controllers, then press alignment immediately.

## VPX setup

The official Windows BGFX x64 standalone build 7267 is verified for alignment.
Extract the full VPX package, including its assets. Start VPX once and check your table library. Close VPX. In Automatic alignment,
browse to that copy of VPinballX_BGFX64.exe and select Install or refresh.
The Windows editor edition still requires a trial under Compatibility settings.
Refresh each VPX installation you use after updating DockAlign.

The 10.9 installation uses its own roaming profile. Refresh preserves its sensor
tuning and table folders. It enables custom lockbar width, zeros the controller
width and Y offsets, and adds the left stick alignment binding. Save controls
explicitly after installation if you want to apply cabinet mappings. Save buttons
only preserves analog calibration. Close VPX before saving.

### Choosing a VPX installation

Use Add VPX to remember a BGFX executable. The list also finds nearby
installations already linked to this DockAlign folder. Select a player to
switch versions. The selection persists and applies to Controls, Automatic
alignment and both launch buttons. Install or refresh once for each copy.

Launch VPX opens the selected executable with its normal settings and no
table argument. The 10.9 standalone player opens its games list. Save and
play in VR still uses the selected table and private settings. Save cabinet
edits separately before using Launch VPX. Finish one session before starting
another so VPX can write the final position.

## Choosing your cabinet

**Random table** picks another .vpx file in the selected table's folder. Click again to shuffle or use **Save and play in VR** when ready.

**Setup wizard** opens on a fresh normal launch. Reopen it from the main window to select your cabinet, check VPX and set up controls. Next on the first page saves your cabinet choice. For a new Arcade2TV-XR setup, open controls in step 3 and select the main cabinet controller. DockAlign fills in the button assignments. Choose Save all or Save buttons only to apply them. If your controls already work, click Next to keep them.

![Cabinet selection](images/wizard.png)

**Generic cabinet** gives you 40 learnable rows without the XR button layout. Choose a device in **Controls and nudge**, select a row, click **Learn selected input**, release controls and press the desired button. Use **Change actions** to assign it. Include VR controller calibration. Repeat for the other buttons. Choose **Save buttons only** for a cabinet without a plunger. You can save nudging separately in **Tune nudge** if axes 1 and 2 are cabinet X and Y. For a plunger, detect or select its axis, check direction and choose **Save all**. Generic mode supports SDL joystick inputs. Alignment still needs two tracked VR controllers. The illustrated cabinet map belongs to the XR preset.

## Setup wizard and plugin updates

The setup wizard shows when to install the automatic alignment plugin. If your controls work, skip the button setup. Finish returns you to the main window. Launch a table as usual and wait until you see it in VR before docking both controllers and pressing alignment.

The tested builds of 5436 and 6935 appear as **Verified**. An amber warning means the installed plugin needs an update. Close VPX and choose **Automatic alignment → Install or refresh**.

![Setup wizard showing direct VPX launch options and an available plugin update](images/wizard-vpx.png)

VPX 10.8.1 build 6935 saves room coordinates. DockAlign now records the starting room height at alignment and uses the change when you exit. Build 5436 keeps its original position format. After upgrading, start a table, wake and dock both controllers, then press alignment before using your height buttons. Exit without aligning again. Older captures lack the starting room height.

## Getting started with the Arcade2TV-XR

1. Extract the DockAlign package. Keep DockAlign inside your own vPinball folder, for example `C:\vPinball\DockAlign`. Another permanent writable location works too. Keep the `layer` and `plugin` folders beside `DockAlign.exe`.
2. Close VPX, connect the cabinet in purple mode, and run **DockAlign.exe**.
3. On the main screen, leave **Table scale (%)** at **100** and select **Save alignment**. You can fine-tune the fit after playing a table.
4. Open **Controls and nudge**. Select the cabinet's main port. Windows may call it an Xbox 360 Controller. Press both side flippers and check that the correct positions light up in **View live cabinet map**.
5. Save the preset to apply it. Choose **Save all** for buttons and plunger. Leave **Include nudge in Save all** checked to set up nudging too. Choose **Save buttons only** if you already have analog controls you want to keep.
6. For 10.9, follow the instructions for your edition above and save your desired mappings after installation. Open **Automatic alignment**, browse to the exact `VPinballX_BGFX64.exe` you use, and choose **Install or refresh**. This installs the VPX plugin and updates your standard VPX profile. DockAlign backs up the profile before changing it.

If you have several VPX installations, repeat step 6 for each supported copy. Use the setup wizard to select your preferred launch folder afterward.

### Align your first table

1. Start PC VR and open a table in VPX. Wait until the table is visible in VR and close any in-game menus.
2. Wake both controllers. Place the left controller in the left holder and the right controller in the right holder. Look toward the holders so both controllers are visible to the headset.
3. With both controllers docked, immediately tap and release **L5**, the middle button in the middle row of the left bank. You can also click the **left VR thumbstick** once.
4. Keep the controllers still. By default you'll hear a soft tap followed by a rising chime when the alignment locks. Check the virtual flipper positions against your hands.

You can pick up the controllers after the chime. Repeat the alignment whenever you change tables or reset your VR room origin.

**If a controller falls asleep**, DockAlign cancels the request when it loses tracking and keeps the previous alignment. Wake both controllers, put them back in the holders, and press alignment again. This prevents a cancelled request from aligning the table while you're holding the controllers. Quest 3 controllers can fall asleep within seconds of docking.

<details>
<summary>Change or mute the alignment sounds</summary>

Open **Alignment sounds** to preview or change each cue independently. Missing tracking and timeouts have spoken reminders by default. The voice clips are included with the app and play offline. Choose **Off** for any cue you want to silence.

![Alignment sound choices and preview buttons](images/sounds.png)

</details>

## Using the built-in VPX 10.9 games list

Connect the headset and open standalone VPX without a table. If the wheel is
on the desktop, select the goggles at the top center to enter VR. With VPX
focused, face the cabinet and tap Align VR view (normally Numpad 5). On the
wheel this centers the menu. During play with menus closed it moves the room.

On standalone build 7267, the cabinet alignment button and left stick click
can now place the games list with one press. Wake both controllers, hold
them steady or dock them, tap once and wait for the lock cue. VPX uses the
grip spacing for panel width. DockAlign starts at 140% of that width and
raises the center 36 cm above its usual position. Resizing keeps the center
in place. Previously saved wheel settings take priority.

Open VR wheel on the main screen to adjust height and size independently.
Use 0 cm and 100% for the usual placement with one press. Clear the
checkbox to restore native two-press
positioning. Save and reopen the wheel. Numpad 5 still centers from the
headset. Wheel placement does not change table calibration. Once a table
loads, align it separately. Refresh the automatic plugin after updating.

To save adjustments between games, choose Auto-save position → Current table
only before aligning. On the verified Windows x64 standalone 10.9 build
7267, align each table once, adjust X, Y or Z and close the game normally.
Return to the wheel and start the next table. Align again when you revisit
a table to apply its saved position. The wheel and cabinet preview keep
their own settings. All tables updates shared defaults instead. Existing
table overrides still take priority.

With saving Off, review the change in DockAlign before opening another
game. Starting another table clears the pending review. A saved profile
stays available. Avoid recentering after making your adjustments.

This preview uses VPX's game-end event. The public plugin API does not
expose the final room coordinates, so DockAlign reads those four values
inside the exact supported player using its matching debug layout. It
does not write to VPX memory or require a patched player or PDB. Refresh
the automatic plugin after upgrading. For other builds or if the live
room is unavailable, exit VPX normally before switching games. Custom
INI launches still require manual entry. Check settings/alignment.log
if a save is skipped.

## VR cabinet preview

On Windows x64 standalone VPX 10.9 BGFX build 7267 with D3D11, select
the purple X-Arcade Arcade2TV-XR profile. In VR wheel, leave one-press
alignment and Show my cabinet enabled. Dock both controllers, hold them
steady and press alignment in the games list. Look down to see the
24 by 17 inch cabinet. Mapped menu actions appear above the buttons.
DockAlign reads normal VPX bindings and keeps exported labels as a fallback.
Check your device selection if multiple controllers share a layout.

Use Cabinet trim to move or turn the model independently of wheel size
and table alignment. Save both dialogs. You can also toggle visibility
in VPX under Settings → Plugins → DockAlign. The model hides in play.
Align again after a tracking reset or new VR session. Generic cabinets
and VPX 10.8.1 keep their existing alignment without this model.

The preview uses a separate stereo layer. Check physical fit, readability,
menu overlap and frame rate in your headset before relying on it.

![Simulated left eye with sample menu bindings](images/vr-cabinet.png)

![VR wheel settings](images/wheel.png)

## Returning to the games list

By default, Save and play in VR can reopen the same standalone 10.9
player at its games list after a clean exit from a confirmed VR session.
Keep DockAlign open. If another player is running or a position still
needs review, the list may stay closed. Review the position before
launching again. Turn automatic reopening off in VR wheel if preferred.
Games launched inside the wheel already return there through VPX.

## Keep the position you found in VR

Align once on a familiar table. Use **Room Offset** on build 6935 or **View Offset** on build 5436 in Virtual Reality Settings to adjust X, Y and Z. Your existing height buttons work too. Close the table on standalone 7267 or exit VPX on other builds. Review before starting another table.

Choose **Cabinet defaults** or **Current table only**, then click **Keep position**. The table name beside the changes identifies the captured game. Ignore the offer if you only wanted a temporary adjustment.

![Example showing changes to Table right, Table away and Raise player](images/position.png)

**Auto-save position** is off on a fresh installation. Choose a save destination before aligning to skip the review. A windowless helper saves at table close on supported standalone 7267 sessions and on VPX exit otherwise. DockAlign's main window can stay closed. The helper skips automatic saving if it cannot calculate all three directions.

DockAlign accounts for the table's starting position. The raw VPX offsets can differ from the numbers shown here. Your chosen percentage stays fixed. Leave rotation and scale alone while adjusting. For manual entry while playing, choose **Enter VPX offsets** and copy only the axes you changed.

To undo a change, restore the previous measurements in **Table profile** or use **Save alignment** for cabinet defaults. Each capture also backs up the previous measurements in `settings/before-alignment-*.txt`.


## Fine-tune the fit

Cabinet defaults apply wherever a table has no position override. The defaults fit my setup. Start with a familiar table, then check a few others before settling on your measurements. Table authors sometimes model cabinets and playfields at slightly different heights.

| Setting | Default | What increasing it does |
| --- | ---: | --- |
| Table scale (%) | 100 | Enlarges each table proportionally |
| Table right | 0 cm | Moves the table to your right |
| Table away | −25 cm | Moves the table farther from you |
| Raise player | −3 cm | Makes you feel taller by lowering the table |

At 100%, DockAlign uses the dimensions saved by the table author. A widebody stays wider than a standard game. The midpoint stays aligned, so the virtual side rails can sit inside or outside your physical cabinet. The result depends on the accuracy of the table model.

To resize every table proportionally, change **Table scale (%)**, click **Save alignment** and align again. Try 95 for smaller or 105 for larger. Return to 100 for native size. The percentage is shared and accepts 10 to 200. Position auto-save leaves it alone.

With a direct VPX launch, the previous VPX size may appear until you align. **Save and play in VR** also sets the initial width in the private table profile. DockAlign reads the saved playfield bounds, adds the same 2.25 inches of cabinet allowance as VPX and applies your percentage. It leaves the table file untouched. If the saved bounds are unavailable, alignment stops and records the problem in settings/alignment.log. Save editor changes and reload before aligning. Use the standard VPX profiles or the supported INI arguments. If you change the VPX controller width ratio during play, save and reload before aligning.

If the virtual buttons are 4 cm too far away, subtract 4 from **Table away**. If the playfield feels too high, increase **Raise player**. Choose **Save alignment**, return to the table, and tap alignment again. You can make these adjustments while a table is running.

## Table profiles

Set up your cabinet once. If Corvette needs a different height or a softer plunger, save just those changes for Corvette.

### Save a position after playing

Choose **Auto-save position** before aligning.

- **Off** lets you review the change before opening another table. Choose a destination and click **Keep position** if you want it.
- **Current table only** saves right, away and player height for the table running in VPX. Other tables keep their positions.
- **All tables** updates the cabinet defaults for the axes you changed. Existing table overrides still take priority.

Upgrading keeps your previous choice. A checked auto-save box becomes **All tables**. An unchecked box stays **Off**. To keep adjustments separate, select **Current table only** before your next alignment.

Launch the table, wait until it appears in VR, wake and dock both controllers, then immediately press alignment. Adjust position without aligning again. Close the table on standalone 7267 or exit VPX on other builds. DockAlign skips a table-only save if it cannot identify the table.

### Customize one table

Choose a table on the main window and open **Table profile**. Select a group, check its box, adjust the values and click **Save profile**. A dot marks each customized group.

![Position override for Corvette](images/table-profile.png)

- **Position** replaces all three cabinet offsets for this table. Choose **Reset to global alignment** and save to follow cabinet changes again. Align again to apply.
- **Plunger** adjusts pull strength, sensitivity curve and full release time. Try 80% strength for a table that launches too hard. The table settings replace the cabinet input curve, previous maximum pull and release timing. VPX still applies the physical mapping.
- **Nudge** adjusts strength, smoothing, rebound suppression and recovery. The strength multiplier applies to both filtered axes before VPX processes them. Start at 100% to keep the usual strength. Cabinet dead zones still apply.

Reopen the VR table after changing input settings. The live graphs in **Controls and nudge** preview cabinet settings. Button assignments, physical axis calibration and table scale stay shared. Clear one group to inherit its defaults, or choose **Use all cabinet defaults** and save to clear all three groups.

The main position fields and **Save alignment** always edit cabinet defaults. Check the summary below the selected table for overrides. Direct VPX and frontend launches use the running table's path when the automatic plugin identifies it. Moving or renaming a table gives it a new profile. Two files with the same name in different folders stay independent.

### Recent tables and favorites

Click **Add favorite** for the selected table. Open **Recent and favorites** to return to one of the 20 most recent VR tables, manage favorites or pick a **Random favorite**. Selecting a table lets you review its profile before launching. **Random table** still picks from the current folder.

Recent entries are recorded when the DockAlign VR layer sees the table. Missing favorites stay listed so you can remove them. Random selection skips missing files and avoids the current favorite when another is available. History and favorite paths stay on this computer.

## Cabinet controls

![Live Arcade2TV-XR cabinet map with labeled sticks, linked buttons, nudge readings and plunger travel](images/cabinet.png)

Read the map from the player's side. **L** and **R** identify the two button banks. Each bank is numbered left to right, starting at the top.

| Physical control | Default action |
| --- | --- |
| Left and right side buttons | Left and right flippers |
| Top left Menu button | Coin 1 |
| Top right button | Start game |
| L1 / R1 | Left / right MagnaSave |
| L5 | DockAlign |
| L4 or R4 | Table up |
| L7 | Table down |
| L8 | VPX tweak menu |
| R2 | Launch ball |
| Right stick left / right | Exit game / toggle coin door |
| R5 / R8 | Coin-door volume up / down on supported ROMs |
| L2, R3, R6, R7 | Unassigned |

Click a position on the live map or double-click a row in setup to change its VPX actions. Use **Learn selected input** if a physical button sends a different signal than expected. Hover over the setup controls for help.

### Why some controls are linked

In purple mode, several physical controls send identical signals to the PC. Each linked pair has a matching letter and color on the map. Changing either position changes both.

- **Link A** pairs the left side flipper with L3.
- **Link B** pairs the right side flipper with L6.
- **Link C** pairs L4 with R4.

The two Coin 1 buttons send independent signals. You can reassign either one separately.

The sticks also share inputs with the cabinet hardware.

- **Left stick and physical nudge** share the same X/Y axes. Nudge tuning affects both.
- **Right stick up/down and the physical plunger** share Axis 5. Pulling down on the stick mimics pulling the plunger. Cabinet nudging pauses while the plunger is pulled.

## Cabinet tuning

Open **Controls and nudge** and choose **Tune nudge** or **Tune plunger**. Each window now contains its own filters and live preview. Hover over a setting, its value or the arrows for help.

In step 2 of the setup wizard, **Browse** selects the VPX folder for DockAlign launches, even if automatic alignment is already installed. DockAlign remembers a valid selection. Installing or refreshing the plugin also selects that folder. You can switch back in the wizard.

### Compare the graphs

Use DockAlign to check raw axes, direction, resting noise and filter response.
In a VR game, open VPX settings with F12. Check nudge acceleration and cabinet
travel, then plunger position and hit velocity. DockAlign filters run before VPX
processes those SDL events. A filtered signal can already appear in VPX input
graphs. Change one gain or filter at a time. Extra strength or smoothing in both
places can amplify a tap or soften a fast release. Check table overrides too.

When automatic alignment is linked, reopen Controls after saving tuning in VPX.
The next private launch can also pick up changed input mappings. Review conflicts
if you edited both copies. Private 10.9 profiles and device presets live under
`settings/10.9`. Cabinet measurements, DockAlign motion filters and per-table
adjustments are shared. Keep a backup before tuning across versions.

### Taming cabinet shake

![Nudge tuning with simulated side and front motion](images/filters.png)

Watch purple for raw motion and green for the result after the dead zone and DockAlign filters. The graphs show the last three seconds. The mapped estimate includes direction, scale, limit and strength. VPX sensor processing and table physics can change what you feel.

- **Dead zone** ignores movement near rest. Raising it can cost you small nudges.
- **Anti-Jiggy smoothing** softens fast vibration. Longer times can delay short taps.
- **Rebound suppression** targets the rocking after a hard push. It starts off. If the cabinet bounces back, keep your dead zone and smoothing unchanged and try **60%** with **200 ms** recovery. Choose **Save nudge** and reopen the table.
- With suppression enabled, a push reaching 45% of the range beyond the dead zone passes immediately. Smaller reversals on that axis are reduced. The reduction fades over the recovery time measured from the push. A comparable counter-push can start a new stroke. Shorten recovery if quick follow-up taps feel weak.

### Tuning a physical plunger

![Plunger tuning with an example travel cap](images/plunger.png)

The line shows how far the virtual plunger travels for each physical pull. The dot follows the live release. Try one change at a time.

- Lower **Travel scale** if every shot is too strong. At 0.75× with other settings at defaults, half a pull gives 37.5% travel.
- Lower **Travel limit** to cap deep pulls. A 75% limit leaves a half pull unchanged at default scale. Scale applies after the cap.
- Raise **Sensitivity curve** for finer skill shots. At 100%, half a pull gives 25% travel while full pull still reaches 100% with other settings at defaults.
- Increase **Full release time** to slow a fast return. Try 80 ms. A slow physical release may already take longer.
- Older profiles with reduced **Maximum virtual pull** retain it as **Previous maximum pull**. It applies before the dead zone and limit. Set it to 100% and save to retire it.

Choose **Use settings**, then **Save all** in cabinet controls. **Save buttons only** leaves plunger changes unsaved.

Connect the cabinet before launching. The DockAlign OpenXR layer reads the first SDL acceleration and plunger position mappings at startup. Reopen the VR table after saving or reconnecting. Shared stick axes receive the same changes. Scripted launches and separate velocity sensors can behave differently. Check settings/alignment.log for connection messages. Settings backups include these adjustments when you restore controls.

### Nudge and plunger tuning

| Control | Starting settings |
| --- | --- |
| Nudge | Intent Sensor, 60% strength, 15% dead zone on both axes |
| Nudge axes | 9.80665 m/s² unit scale, 0.85 limit, X normal, Y reversed |
| Plunger | Axis 5, 0% dead zone, 1.00× travel scale, 100% travel limit |

**Filter defaults** is available on every profile. It sets Anti-Jiggy smoothing,
rebound suppression and recovery time to zero. These are the starting
values for a fresh setup. Generic profiles show only this preset. Existing
saved values stay in place until you choose **Save nudge**. Sensor calibration,
strength, axis direction and plunger settings stay as shown. Table overrides
still take priority. To use rebound suppression, set both its percentage and
recovery time above zero.

**Ghostie’s defaults** appears in Nudge tuning for the X-Arcade XR profile only. It loads
Intent Sensor at 60%, 18% dead zones, 9.80665 m/s² scale, 1.00 limits,
normal X and reversed Y. Smoothing is 60 ms, rebound suppression is 60%
and recovery is 200 ms. Choose **Save nudge** to apply or **Cancel** to
discard. Updating DockAlign leaves existing tuning intact.

**Tune nudge** shows live input and recent peaks. Release the plunger, center the left stick, and tap the cabinet. If the ball moves too much, lower strength in small steps. **Save nudge** applies those changes independently.

**Tune plunger** compares raw pull with the travel sent to VPX. If the meter moves backward, check **Reverse pull**. For a separate plunger device, use **Detect plunger** with the plunger at rest, then pull and release it. Choose **Use settings**, then **Save all**. Launch behavior also depends on the table.

To save plunger changes while keeping your current nudge setup, clear **Include nudge in Save all**. Clearing that box preserves your current nudge settings.

## Status and backups

Choose **Refresh** after connecting a controller or aligning a table.

![VPX compatibility, cabinet, plunger mappings and last alignment](images/status.png)

- **Copy diagnostics** copies the displayed report to your clipboard. Review it before posting. It includes the last recorded alignment time and scale. It omits table names, paths, hardware IDs and raw logs.
- **Export settings** writes saved offsets, table overrides, scale, auto-save, sounds, learned inputs and controller mappings to JSON. Save edits first. Review the file before sharing because it contains device IDs and may include other controllers.
- **Import settings** works with VPX closed. By default it restores alignment, auto-save and sounds. It replaces unsaved edits and clears pending position adjustments. Align again afterward.
- Select **Restore table overrides** to merge saved position, plunger and nudge groups for matching table paths. Groups absent from the backup stay unchanged. This option works independently of controller import.
- Select **Include controller mappings** for matching hardware IDs. This replaces matching input entries, including other controllers, nudge and plunger settings. When DockAlign manages direct VPX launches it also updates that profile, using separate direct mappings if present. Check **Controls and nudge** after changing hardware.
- Each import saves a dated folder under `settings/import-backups`. Import `previous.json` to reapply previous values. For manual recovery, close both programs and copy the original affected files back to their matching locations under `settings` (including `settings/10.9` for 10.9 private profiles and device presets). If present, `direct.ini` belongs at `%APPDATA%/VPinballX/<version>/VPinballX.ini`. Whole-file recovery reverses later edits. Remove newly imported presets you no longer want when rolling back manually.

Favorites, recent paths, installation paths, private VPX INIs, plugin installation and graphics settings stay local. Keep a full installation backup for those.

The plunger rows show mapped axes on connected controllers. The Arcade2TV-XR shares its pull axis with the right stick. Try partial and full releases in a game to check launch strength. Build 6935 includes the [VPX mechanical plunger fix](https://github.com/vpinball/vpinball/issues/3632).

## Troubleshooting

<details>
<summary>Do I have to launch tables through DockAlign?</summary>

No. With automatic alignment installed, the plugin loads inside VPX. DockAlign can stay closed and nothing needs to start with Windows. You still choose when to align by pressing the button.

The optional **Save and play in VR** button uses private copies of VPX settings in DockAlign's `settings` folder. Normal launches use the standard VPX profile. A frontend that supplies a different executable or custom INI may bypass your setup.

</details>

<details>
<summary>Buttons work on the map but do nothing in VPX</summary>

Close VPX and verify the executable under **Automatic alignment**. Choose **Install or refresh**, save your controls again, and reopen the table. Check for custom INI files or table overrides.

If only **Coin 1** fails, check that VPX is loading the matching VPX PinMAME scripts. An older `VPMKeys.vbs` can still expect fixed keyboard codes. If you keep 10.8.0 for another launcher, keep its scripts in its own installation.

</details>

<details>
<summary>How do I adjust backglass volume?</summary>

On Williams WPC tables, push the right stick right to open the coin door. Outside the service menu, press R5 to raise ROM volume or R8 to lower it. Push right again to close the door.

These are service buttons. Inside a menu they can change the selected setting. Other ROMs may behave differently. ROM volume can affect music, speech, and effects together. VPX master volume is available separately in the action editor.

</details>

<details>
<summary>Alignment stopped working after an update</summary>

Check **Automatic alignment** and `settings/alignment.log`. If you moved DockAlign or the VPX update removed its plugin, choose **Install or refresh** again.

DockAlign recognizes the tested 5436 and 6935 executables by file fingerprint. Verified copies ignore older per-build Skip choices. **Disable** still turns off automatic alignment across the shared VPX profile. For an unverified copy, open **Automatic alignment → Compatibility settings** to allow or skip a trial. DockAlign remembers your choice for that exact executable. If tracking behaves incorrectly, disable the trial and return to a working build.

</details>

## Settings, backups and removal

Automatic alignment installs files under `plugins/DockAlign` in the selected VPX folder. It updates `%APPDATA%\VPinballX\<version>\VPinballX.ini`. Other VPX installations sharing that file can see those control settings. Gamepad input remains active while the table runs, even if another window has focus.

To turn off automatic alignment, close VPX and choose **Automatic alignment → Disable**. This keeps your controls. You can then remove the dedicated `plugins/DockAlign` folder from each installation.

To roll back the shared settings, close VPX and DockAlign, back up the current INI, and restore the appropriate `settings/before-normal-*.ini` backup as `VPinballX.ini`. Restoring a whole file also reverses later edits. Keep DockAlign's `settings` folder if you want to retain your calibration and custom mappings.

### How launcher settings follow VPX

**Save and play in VR** launches VPX with private global and table INIs. On each launch DockAlign compares normal VPX settings with the last copy it saw. A newly added table plugin setting can now reach a table you have already played.

- Changes to shared preferences follow normal VPX when the private value still matches the previous normal value. Changes made only in the private profile stay there.
- If both copies disagree about a changed value, check the rows you want from normal VPX. Leave rows unchecked to keep your private choices. Cancel stops the launch before the profiles are written.
- On the first upgrade there is no history. DockAlign imports new keys, keeps private-only values and asks about differing existing values and private plugin overrides. Some numbers may simply use different decimal formatting.
- On linked 10.9 installs, global input mappings participate in this review. On 10.8, cabinet controls stay private during launch. Alignment position and scale, DockAlign activation, editor preferences and recent history stay separate. Direct VPX launches continue to use their usual settings.

The launcher reads the selected version’s global INI (falling back to the selected installation) and the table's matching INI (falling back to the folder INI). It cannot discover arbitrary custom profiles passed by other frontends. If a whole source file is missing, the private copy stays available. Removing a key inside an available file can clear an inherited override.

DockAlign stores comparison copies beside its private INIs with the suffix `.upstream`. Keep these files private along with your settings. Before migration or a merge that changes an existing profile, DockAlign saves the prior INI in `profile-backups` beside that private INI. To undo, close both programs, restore the matching private INI and its saved comparison copy if present. To review an older profile again, move its `.upstream` file aside. Your cabinet measurements live separately in `cabinet.txt`.

### Checking for updates

Click **Check for updates** in the main window. DockAlign contacts the public GitHub Releases API only when you click. It compares versions locally and offers to open the release page. It sends no table names or settings. GitHub receives normal connection information and the DockAlign version. Downloads and installation remain manual. If GitHub is unavailable, alignment still works offline.

## Reporting an issue

Start with **Status and backups → Copy diagnostics**.

Please include your VPX build, headset and OpenXR runtime, cabinet mode, table name, and whether you launched directly or through DockAlign. For alignment issues, include the relevant lines from `settings/alignment.log`. Remove personal paths before posting.

The download includes an offline copy of the instructions in `Start here.txt` and build and test notes in `source/Verification.txt`.

## Building from source

For a ready-to-run Windows copy, use the ZIP attached to the [latest release](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/latest).

To build on Windows x64, install LLVM-MinGW x64 UCRT and the .NET Framework 4 compiler. Use the OpenXR headers in `third-party/include` from [VPX revision af26b2d93](https://github.com/vpinball/vpinball/tree/af26b2d9392b4c9ec3e3edff4bbd69562085a44c). Run this from the repository root in PowerShell, adjusting both paths.

```powershell
.\source\Build.ps1 -Compiler C:\llvm-mingw\bin\clang.exe -OpenXRInclude C:\vpinball-src\third-party\include
```

This creates `DockAlign.exe`, `layer/DockAlign.dll` and `plugin/DockAlignPlugin.dll`. Keep the supplied manifest, sounds and plugin configuration alongside them. See [verification notes](../source/Verification.txt) for the Windows integration tests and their local VPX dependencies.
