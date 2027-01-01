# DockAlign user guide

[Back to the project page](../README.md)

- [What you'll need](#what-youll-need)
- [Updating](#updating)
- [VPX setup](#vpx-setup)
- [Setup wizard](#setup-wizard)
- [Getting started with the Arcade2TV-XR](#getting-started-with-the-arcade2tv-xr)
- [Using the built-in VPX 10.9 games list](#using-the-built-in-vpx-109-games-list)
- [VR cabinet preview](#vr-cabinet-preview)
- [Returning to the games list](#returning-to-the-games-list)
- [Keep the position you found in VR](#keep-the-position-you-found-in-vr)
- [Fine-tune the fit](#fine-tune-the-fit)
- [Table profiles](#table-profiles)
- [Cabinet controls](#cabinet-controls)
- [Cabinet tuning](#cabinet-tuning)
- [X-Arcade features](#x-arcade-features)
- [Status and backups](#status-and-backups)
- [Troubleshooting](#troubleshooting)
- [Settings, backups and removal](#settings-backups-and-removal)
- [Reporting an issue](#reporting-an-issue)
- [Building from source](#building-from-source)

## What you'll need

- Windows x64 and a working PC VR setup that can already play a VPX table through OpenXR.
- **Visual Pinball X 10.8.1 BGFX x64** (builds **5436** and **6935**) with matching scripts, or **VPX 10.9.0** (beta builds **7267** and **7328**, or RC **7447**) as described under [VPX setup](#vpx-setup).
- Two tracked VR controllers and fixed holders on the cabinet. Alignment works on any cabinet that holds the two controllers in a repeatable position.
- For the included control layout, the original **X-Arcade Arcade2TV-XR**, connected by USB in **purple Pinball/Solo mode** or running [X-Arcade's VPX firmware](#x-arcades-vpx-firmware). The physical plunger accessory is optional.

Any build of VPX 10.8.1 (from 5436) or 10.9.0 allows alignment automatically. A different VPX release, such as 10.9.1, asks for approval the first time you use alignment. VPX 10.8.0 is unsupported for alignment. The original XR is the only cabinet with a built-in control layout in this release.

## Updating

The quickest way is **Check for updates → Update now** in the main window. See [Checking for updates](#checking-for-updates). To update by hand:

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
The Windows editor edition aligns tables too, without the games list features.

Standalone Beta 2 (build 7328) and the RC (build 7447) are verified too. Any other 10.9.0 standalone build works without asking. DockAlign reads that build's layout from the VPinballX_BGFX64.pdb file shipped beside the player, so the games list cabinet, one-press alignment, height buttons and saving at table close keep working without a DockAlign update. Keep the .pdb file. Without it, or if a build changes too much, those features turn off and table alignment still works. settings/alignment.log says which. A different VPX release, such as 10.9.1, starts as a trial: allow it once under Compatibility settings.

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

### Launching a table from DockAlign

**Launch a table** at the bottom of the main window starts closed, because most tables are launched from VPX's own games list. Click the heading to show the buttons for launching one table from DockAlign, and again to hide them. Dropping a .vpx file on the window opens it.

**Random table** picks another .vpx file in the selected table's folder. Click again to shuffle or use **Save and play in VR** when ready.

## Setup wizard

**Setup wizard** opens on a fresh normal launch. Reopen it from the main window to select your cabinet, check VPX and set up controls. It also shows when to install the automatic alignment plugin.

### Step 1: choose your cabinet

Choose **X-Arcade Arcade2TV-XR** for the built-in button layout and the [X-Arcade features](#x-arcade-features). Next saves your cabinet choice.

**Generic cabinet** gives you 40 learnable rows without the XR button layout. Choose a device in **Controls and nudge**, select a row, click **Learn selected input**, release controls and press the desired button. Use **Change actions** to assign it. Give one button the **DockAlign** action so you can align. Repeat for the other buttons. Choose **Save buttons only** for a cabinet without a plunger. You can save nudging separately in **Tune nudge** if axes 1 and 2 are cabinet X and Y. For a plunger, detect or select its axis, check direction and choose **Save all**. Generic mode supports SDL joystick inputs. Alignment still needs two tracked VR controllers. The illustrated cabinet map belongs to the XR preset.

### Step 2: how you start your tables

**Browse** selects the VPX folder for DockAlign launches, even if automatic alignment is already installed. DockAlign remembers a valid selection. Installing or refreshing the plugin also selects that folder. You can switch back in the wizard.

### Step 3: cabinet buttons and plunger

For a new Arcade2TV-XR setup, connect the cabinet in purple mode, close VPX and click **Use default buttons**. DockAlign finds the main port and saves the standard buttons, the plunger and the nudge sensor, with a backup. If VPX had applied its own Xbox 360 layout to the cabinet, that is removed. The button appears only while no X-Arcade profile is saved. To change what a button does, or if DockAlign cannot find the cabinet, use **Open controls**, select the main cabinet controller and choose Save all or Save buttons only. Once your buttons are saved the page says so, and you can click Next to keep them.

**Apply Ghostie's nudge defaults** starts checked once your controls are saved, unless that controller already uses them. In that case the box reads Ghostie's nudge defaults are already applied and there is nothing to do. Save your controls first. Next applies the same preset as Tune nudge, including any linked VPX profile. Clear the box to keep your tuning. Buttons, plunger and table overrides are preserved. On VPX 10.9 the preset enables simulated tilt at 2.85 degrees. On VPX 10.8 it leaves tilt as saved.

If more than one main controller is listed, the newest saved profile is selected. Older profiles are usually controller ids that VPX no longer reports, and applying the preset to one leaves your cabinet unchanged.

Check **X-Arcade plunger filter** to stop VPX 10.9 launching the ball when you bring the plunger home by hand. Save your plunger in Open controls first and close VPX. Next applies it. **Tune plunger** has the same checkbox.

![Optional X-Arcade nudge preset](images/wizard-ghostie.png)

### Step 4: tilt

This page asks how easily the game should tilt. It offers three levels on VPX 10.9 only. With a VPX 10.8 folder selected the page explains this and changes nothing. Tight is 2.85 degrees: competitive. Medium is 3.40, the level Ghostie's nudge defaults set. Loose is 4.00, where VPX 10.9 starts. A smaller angle tilts sooner. The page opens on your current level and Next saves only a change, so close VPX before changing it. Medium is recommended while you use X-Arcade Sensor. On a generic cabinet or another sensor type, start with Loose. An angle you set elsewhere appears as a fourth choice, Keep my setting. Changing tilt here keeps your nudge strength, filters and buttons.

![Tilt levels: tight, medium and loose](images/wizard-tilt.png)

### Step 5: position saving

This page asks whether to save position adjustments automatically. A new setup starts on **Automatic**, and most people can click Next.

With **Automatic**, your first adjustment sets the position for every table. Align your first table, adjust it until it feels right and quit the table. Every table you open after that lands in the same place. If one table still sits wrong, adjust it: from then on an adjustment is saved only for the table you are playing.

If your first adjustment was off, open DockAlign and click **Recalibrate** beside Auto-save position. Your next adjustment then sets every table again.

The other choices: **Current table only** saves a separate position for each table you adjust. **All tables** updates the cabinet defaults every time, for a change that applies everywhere, such as moving your chair. **Off** keeps manual review. Next saves your choice. Reopening the wizard keeps your existing selection, including Off.

![Position saving choices](images/wizard-position.png)

### Finishing and plugin updates

Finish returns you to the main window. Launch a table as usual and wait until you see it in VR before docking both controllers and pressing alignment.

VPX 10.8.1 and 10.9.0 builds appear as **Supported**. An amber warning means the installed plugin needs an update. Close VPX and choose **Automatic alignment → Install or refresh**.

### Quest and Virtual Desktop

For the most consistent games list placement, use a **room-scale boundary** if your space allows. In the headset, open **Virtual Desktop > Streaming > Advanced Options** and enable **Center to play space (Stage tracking)**. The wizard shows this recommendation on its last page. You make the change in the headset.

After changing your boundary, restart VPX and align the games list once with both controllers in their holders. Keep VPX open between tables. If you use a stationary boundary, adjusting the headset can shift the room origin. See [Returning from a table](#returning-from-a-table) for recovery steps.

![Final setup wizard page with the recommended Quest tracking settings](images/wizard-stage.png)

## Getting started with the Arcade2TV-XR

1. Extract the DockAlign package. Keep DockAlign inside your own vPinball folder, for example `C:\vPinball\DockAlign`. Another permanent writable location works too. Keep the `layer` and `plugin` folders beside `DockAlign.exe`.
2. Close VPX, connect the cabinet in purple mode, and run **DockAlign.exe**.
3. On the main screen, leave **Table scale (%)** at **100** and select **Save cabinet defaults**. You can fine-tune the fit after playing a table.
4. Open **Controls and nudge**. Select the cabinet's main port. Windows may call it an Xbox 360 Controller. Press both side flippers and check that the correct positions light up in **View live cabinet map**.
5. Save the preset to apply it. Choose **Save all** for buttons and plunger. Leave **Include nudge in Save all** checked to set up nudging too. Choose **Save buttons only** if you already have analog controls you want to keep.
6. Open **Automatic alignment**, browse to the exact `VPinballX_BGFX64.exe` you use, and choose **Install or refresh**. This installs the VPX plugin and updates your standard VPX profile. DockAlign backs up the profile before changing it. On VPX 10.9, set up the player first as described under [VPX setup](#vpx-setup). Afterwards save your controls again, because installing does not apply the cabinet mappings.

If you have several VPX installations, repeat step 6 for each supported copy. Use the setup wizard to select your preferred launch folder afterward.

[X-Arcade features](#x-arcade-features) lists everything DockAlign adds for this cabinet, with charts of the nudge and plunger fixes.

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

Connect the headset and open standalone VPX without a table. If the games list is on the desktop, select the goggles at the top center to enter VR. With VPX focused, face the cabinet and tap Align VR view (normally Numpad 5). In the games list this centers the menu. During play with menus closed it moves the room.

On VPX 10.9 standalone, the cabinet alignment button and left stick click can place the games list with one press. Wake both controllers, hold them steady or dock them, tap once and wait for the lock cue. VPX uses the grip spacing for panel width. DockAlign starts at 160% of that width and raises the center 40 cm above its usual position. Resizing keeps the center in place. Previously saved VR wheel settings take priority.

DockAlign's settings for the games list are under **VR wheel** on the main screen. Open it to adjust height and size independently. Use 0 cm and 100% for the usual placement with one press. Clear the checkbox to restore native two-press positioning. Save and reopen the games list. Numpad 5 still centers from the headset. Placing the games list does not change table calibration. Once a table loads, align it separately. Refresh the automatic plugin after updating.

![VR wheel settings](images/wheel.png)

To save adjustments between games, choose Auto-save position → Current table only before aligning. On VPX 10.9 standalone, align each table once, adjust X, Y or Z and close the game normally. Return to the games list and start the next table. Align again when you revisit a table to apply its saved position. The games list and cabinet preview keep their own settings. Cabinet defaults updates the shared position. Existing table overrides still take priority.

With saving Off, review the change in DockAlign before opening another
game. Starting another table clears the pending review. A saved profile
stays available. Avoid recentering after making your adjustments.

DockAlign uses VPX's game-end event. The public plugin API does not
expose the final room coordinates, so DockAlign reads those four values
inside the exact supported player using its matching debug layout. It
does not write to VPX memory or require a patched player or PDB. Refresh
the automatic plugin after upgrading. For other builds or if the live
room is unavailable, exit VPX normally before switching games. Custom
INI launches still require manual entry. Check settings/alignment.log
if a save is skipped.

## VR cabinet preview

On the Windows x64 VPX 10.9 standalone BGFX player with D3D11, select the purple X-Arcade Arcade2TV-XR profile. **Always show X-Arcade in the VR games list** is on by default. Look down when the list opens to see the 24 by 17 inch controller. It starts below and in front of your headset and stays in place as you look around. The model hides in play. Generic cabinet profiles and VPX 10.8.1 skip it.

![Simulated left eye with sample menu bindings](images/vr-cabinet.png)

To match the model to the physical controller, enable one-press alignment in VR wheel, dock both controllers and press alignment. Until then the model sits where its controls are visible below the list. After pressing Align, release the button before changing height. DockAlign waits until VPX has left controller positioning before it reports that height adjustments are available.

Mapped menu actions appear above the buttons. The mint DockAlign label marks the alignment button. DockAlign reads normal VPX bindings and keeps exported labels as a fallback. Check your device selection if multiple controllers share a layout.

Height up and down move the virtual cabinet by the same distance as the
games list, starting on the first launch. To keep the cabinet at its
physical height, open VPX Settings > Plugins > DockAlign and turn off
Move cabinet with games list height. Switching it off removes the temporary
height change. Align places both again. These movements leave cabinet trim,
saved table positions and calibration unchanged. The temporary adjustment
starts over when you return from a table.

Use Cabinet trim to move or turn the model independently of games list size and table alignment. Save both dialogs. You can also toggle visibility in VPX under Settings → Plugins → DockAlign.

The same dialog has two display settings. **Cabinet opacity** makes the model partly transparent, from 100% down to 15%, so more of your real cabinet shows through in passthrough. **Show pedestal stand in VR** draws the pedestal stand under the console, with its uprights, base, wheels and clear front panel. It is off when you start. **Reset** puts the trim back to 0, opacity to 100% and the stand off. Reopen the games list to see a change.

![The X-Arcade model with the pedestal stand shown](images/vr-cabinet-stand.png)

The controller model sits half an inch (1.27 cm) closer to you than its original position. The same offset applies when the list opens, when you align it and when you return from a table. It never accumulates. The model is drawn 3 cm above that position, the same as three presses of your height button. Games list placement, height and saved settings stay unchanged.

The preview uses a separate stereo layer. Check physical fit, readability, menu overlap and frame rate in your headset before relying on it.

### Quest 3 controllers on the model

From 1.13.17, with the X-Arcade model showing, a Quest 3 controller is drawn at each real controller. You can see where they are and watch them dock. The A, B, X, Y and menu buttons, the thumbsticks, the triggers and the grips move with the real ones and turn amber while pressed. The Meta button is drawn but does not move, because the headset keeps that button to itself. A controller that is asleep or not tracked is not drawn.

From 1.15.0, pressing **L2** (show controls) also labels each Quest controller with what its buttons do in the games list. Press L2 again to hide them.

The models are fitted to Quest 3 controllers through Virtual Desktop. If they sit off on your setup, hold **Ctrl+Alt** with the games list showing and tap a key. Each tap is 1 degree or 1 mm.

| Keys | Moves the models |
| --- | --- |
| `[` and `]` | turn |
| `;` and `'` | tip |
| `,` and `.` | roll |
| `9` and `0` | left and right |
| `7` and `8` | down and up |
| `-` and `=` | along the handle |
| Backspace | clear the adjustment |

The adjustment is saved in `settings\quest-fit.txt` and applies to both controllers, mirrored. To switch the models off, put `0` in `settings\quest-controllers.txt` and reopen the games list.

### How closely the model fits

The X-Arcade model follows measurements of a real Arcade2TV-XR: a 24 inch wide top with a 225 mm deep shelf and a sloped deck 215 mm long at the center and button rows 40 mm apart. In passthrough recordings the bank buttons land within about 5 mm of the real ones. From 1.13.11 the model is generated from a 3D CAD model of the cabinet, which adds the purple side trim, the speaker rings, the rear jack plate, two-piece buttons and ball-top joysticks at their real height.

To check the fit on your own cabinet, put `1` in `settings/cabinet-see-through.txt` and restart VPX. The model drops its deck, body, bezels and speaker grilles and draws each button, stick, the trackball and the speakers as a green outline with a dot at the center. Look at it in passthrough: each real control should sit inside its outline. If they are all off by the same amount, use Cabinet trim. Put `0` in the file, or delete it, and restart VPX for the normal model.

### Games list buttons on the purple X-Arcade

- **L2** (top middle of the left bank) switches the labels on the model between menu actions and in-game controls. The labels are a reference for the VPX bindings. Switching them does not change inputs, and the games list still responds normally. Table scripts can give buttons extra uses. Leave L2 unassigned in VPX for its shortcut.
- **R7** (bottom left of the right bank) selects a different random table in the current filtered list. Press Play when ready. With one game there is no change. Random appears only on the menu labels. The in-game labels show R7's table binding or leave it blank.
- **R8** (bottom right of the right bank) switches the games list between your favorites and the list you had before. Hold R8 for about half a second to add the highlighted table to your favorites, or to remove it. VPX confirms each change on screen, with a quiet two-note sound (rising for added, falling for removed), and updates the list a couple of seconds later. VPX's list has no favorite mark of its own, so R8 on the model shows it: while the highlighted table is a favorite, R8 turns rose and reads "♥ Favorite". The favorites shortcut needs VPX 10.9 Beta 2 or later.
- **Height + and Height -** appear on the games list controls wherever you mapped them. On the purple preset L4 and R4 raise the list and L7 lowers it.
- **Favorite badge.** From 1.15.0 a rose **Favorite** badge also floats above the back of the cabinet while the highlighted table is a favorite, so you need not look down at R8. It swells for a moment when you add a favorite and reads **Removed** when you take one away. To move it, hold **Ctrl+Shift** with the games list showing: the arrow keys slide it across and up, Page Up and Page Down move it away and nearer, and Backspace puts it back. The place is remembered.
- **R3, R5 and R6** have no DockAlign shortcuts.

R7 and R8 keep their table bindings (ROM volume down and up by default), so they need no change in VPX. A shortcut turns off only if you map its button to something the games list itself uses, such as Start or Launch. The shortcuts require the refreshed DockAlign plugin, a readable 10.9 input profile and separate signals for these buttons. Existing bindings take priority. The controls editor shows table assignments, so R7 and R8 can say Unassigned there.

Press a physical button to see its cap depress and turn amber. Release it
to see it spring back. Linked positions move together because they send
the same signal. The right stick follows its left and right inputs.
The front plunger follows the position axis saved in VPX, including a
separate plunger port, reversed pull, dead zone, scale and travel limit.
Pull slowly to check the motion. Release it to see the knob return.
These are guides to the physical controls. Pointing at the model does
not press a button.

![The model showing in-game bindings with the plunger pulled](images/game-controls.png)

### Returning from a table

On VPX 10.9 standalone, enable one-press alignment. Dock both controllers
and align the games list once. Launch a table from that list. Align the
table as usual. When you close the table, look at the list for a moment.
DockAlign asks VPX to place the list at the last aligned dock and brings
the model back there too. Games list height, size and cabinet trim still apply.
Later manual panel nudges are not recorded. A fresh games list alignment
replaces the remembered position. Table positions stay separate.

When the room stays in place, DockAlign reuses the saved dock even if
you move. If the room recenters, it uses headset tracking to estimate
where the dock belongs. With a stationary boundary, try to stay still
during the switch. Movement during a tracking gap can shift the list.
If it looks wrong, wake both docked controllers and press Align again.

With STAGE tracking, the controllers can be asleep on return.
With LOCAL tracking, wake and dock both controllers. Automatic placement
requires both grips to settle within 4 cm of their earlier positions.
If the room moved, tracking reset, or either object looks wrong, align
the list again. Some runtimes can shift the room without reporting it.
Closing VPX clears the remembered dock. A separately reopened player
needs its own first alignment. Native two-press positioning stays manual.

For troubleshooting, check settings/alignment.log for "Requesting saved
wheel placement" and "Restored games list". The latter means VPX read
the pair of positions. Check placement and pointer accuracy in the headset.

**Reading the alignment log**

- `Dock replayed unchanged` means no new room origin was reported. `Dock carried across` reports the estimated correction distance. Neither measures accuracy.
- `Dock check with live grips` compares the saved and corrected positions with the controller grips. For a meaningful check, leave both controllers in the holders. The height figures are part of the total error.
- `Dock check unmeasured` explains why a return could not be checked before a new placement or the end of the session. Sleeping controllers are normal. A late check requires both grips to settle within 15 cm of their respective positions in the same saved or corrected pair. A rejected sample never moves the list. An unmeasured return has no accuracy result.

For troubleshooting, put `off` in `settings/dock-bridge.txt` and restart VPX to disable the headset correction. The log may still show an estimated position for comparison. Remove the file and restart VPX to restore the default.

## Returning to the games list

By default, Save and play in VR can reopen the same standalone 10.9
player at its games list after a clean exit from a confirmed VR session.
Keep DockAlign open. If another player is running or a position still
needs review, the list may stay closed. Review the position before
launching again. Turn automatic reopening off in VR wheel if preferred.
Games launched inside the games list already return there through VPX.

## Keep the position you found in VR

Align once on a familiar table. In Virtual Reality Settings, adjust X, Y and Z under **Room Offset** (VPX 10.9 and 10.8.1 build 6935) or **View Offset** (build 5436). Your existing height buttons work too. Close the table on VPX 10.9 standalone, or exit VPX on other builds. Review before starting another table.

Choose **Cabinet defaults** or **Current table only**, then click **Keep position**. The table name beside the changes identifies the captured game. Ignore the offer if you only wanted a temporary adjustment.

![Example showing changes to Table right, Table away and Raise player](images/position.png)

**Auto-save position** is set by the setup wizard, which starts a new setup on **Automatic**. Until a mode is chosen it is off. Choose a save destination before aligning to skip the review. A windowless helper saves at table close on VPX 10.9 standalone sessions and on VPX exit otherwise. DockAlign's main window can stay closed. The helper skips automatic saving if it cannot calculate all three directions.

DockAlign accounts for the table's starting position. The raw VPX offsets can differ from the numbers shown here. Your chosen percentage stays fixed. Leave rotation and scale alone while adjusting. For manual entry while playing, choose **Enter VPX offsets** and copy only the axes you changed.

VPX 10.8.1 build 6935 saves room coordinates, so DockAlign records the room height when you align and uses the change when you exit. An alignment made before you updated DockAlign has no recorded height. After updating, start a table, wake and dock both controllers and align once before using your height buttons. Build 5436 keeps its original position format.

To undo a change, restore the previous measurements in **Table profile** or use **Save cabinet defaults** for cabinet defaults. Each capture also backs up the previous measurements in `settings/before-alignment-*.txt`.


## Fine-tune the fit

Cabinet defaults apply wherever a table has no position override. The defaults fit my setup. Start with a familiar table, then check a few others before settling on your measurements.

| Setting | Default | What increasing it does |
| --- | ---: | --- |
| Table scale (%) | 100 | Enlarges each table proportionally |
| Table right | 0 cm | Moves the table to your right |
| Table away | −30 cm | Moves the table farther from you |
| Raise player | −1 cm | Makes you feel taller by lowering the table |

At 100%, DockAlign uses the dimensions saved by the table author. A widebody stays wider than a standard game. The midpoint stays aligned, so the virtual side rails can sit inside or outside your physical cabinet. The result depends on the accuracy of the table model.

To resize every table proportionally, change **Table scale (%)**, click **Save cabinet defaults** and align again. Try 95 for smaller or 105 for larger. Return to 100 for native size. The percentage is shared and accepts 10 to 200. Position auto-save leaves it alone.

With a direct VPX launch, the previous VPX size may appear until you align. **Save and play in VR** also sets the initial width in the private table profile. DockAlign reads the saved playfield bounds, adds the same 2.25 inches of cabinet allowance as VPX and applies your percentage. It leaves the table file untouched. If the saved bounds are unavailable, alignment stops and records the problem in settings/alignment.log. Save editor changes and reload before aligning. DockAlign finds these settings in the standard VPX profile, or in the files named by VPX's `-Ini` and `-TableIni` arguments. If you change the VPX controller width ratio during play, save and reload before aligning.

If the virtual buttons are 4 cm too far away, subtract 4 from **Table away**. If the playfield feels too high, increase **Raise player**. Choose **Save cabinet defaults**, return to the table, and tap alignment again. You can make these adjustments while a table is running. For a table with its own saved position, use **Table profile** to edit that position.

### One height for every table

VPX puts the front of the playfield a set distance below the docked controllers, and each table's author chooses that distance. Left alone, tables land at different heights on the same cabinet. From 1.14.0 DockAlign reads the distance from the table and evens it out, so every table lands as if its author had left VPX's usual value. There is nothing to turn on.

- **Raise player** means the same thing on every table. Set it once, on any table, and the rest follow.
- With **Auto-save position → Automatic**, your first adjustment sets it for all of them. **Cabinet defaults** does that for every adjustment.
- **Current table only** still saves an exception for one table. A table with a saved position stays exactly where you saved it.

After updating from an older version, a table with no saved position whose author changed that distance lands at a new height, level with the others. If you set **Raise player** on a table that moved, set it once more.

Optional: if you saved table positions mainly to fix their heights, you can let the shared height take over with **Reset all table positions**. It backs them up first. Your saved positions were set by hand and still work as before, so there is no need to. After a reset most tables land within a couple of centimetres of where you had them and a few miss by more. Expect to set **Raise player** once, then save a position for any table that still sits wrong.

To keep the old behaviour, put `off` in `settings\standard-height.txt`. Each alignment records what it did in `settings\alignment.log`.

## Table profiles

Set up your cabinet once. If Corvette needs a different height or a softer plunger, save just those changes for Corvette.

### Save a position after playing

Choose **Auto-save position** before aligning.

- **Automatic** is the choice for a new setup. Your first adjustment sets the position for every table. Each adjustment after that is saved only for the table running in VPX.
- **Off** lets you review the change before opening another table. Choose a destination and click **Keep position** if you want it.
- **Current table only** saves right, away and player height for the table running in VPX. Other tables keep their positions.
- **Cabinet defaults** updates the shared position by the amount you moved. Tables with saved positions keep their own values. If the table you adjusted has its own position, it moves by the same amount.

**Recalibrate** appears beside Auto-save position once Automatic has taken your first adjustment. Click it if that adjustment was off, or after you move your chair or cabinet. Your next adjustment then sets the position for every table again. Tables with their own saved position keep it; **Reset all table positions** includes them. To go back to a known state by hand, type the numbers you want under Cabinet defaults and click **Save cabinet defaults**.

Upgrading keeps your previous choice. **Cabinet defaults** was named **All tables** in older versions, and the setup wizard lists it as All tables (cabinet defaults). To keep adjustments separate, select **Current table only** before your next alignment.

Launch the table, wait until it appears in VR, wake and dock both controllers, then immediately press alignment. Adjust position without aligning again. Close the table on VPX 10.9 standalone, or exit VPX on other builds. DockAlign skips a table-only save if it cannot identify the table.

### Customize one table

Choose a table on the main window and open **Table profile**. Select a group, check its box, adjust the values and click **Save profile**. A dot marks each customized group.

![Position override for Corvette](images/table-profile.png)

- **Position** replaces all three cabinet offsets for this table. Choose **Reset to global alignment** and save to follow cabinet changes again. Align again to apply.
- **Plunger** adjusts pull strength, sensitivity curve and full release time. Try 80% strength for a table that launches too hard. The table settings replace the cabinet input curve, previous maximum pull and release timing. VPX still applies the physical mapping.
- **Nudge** adjusts strength, smoothing, rebound suppression and recovery. The strength multiplier applies to both filtered axes before VPX processes them. Start at 100% to keep the usual strength. Cabinet dead zones still apply.

Reopen the VR table after changing input settings. The live graphs in **Controls and nudge** preview cabinet settings. Button assignments, physical axis calibration and table scale stay shared. Clear one group to inherit its defaults, or choose **Use all cabinet defaults** and save to clear all three groups.

The main position fields and **Save cabinet defaults** edit the shared position. A saved table position stores right, away and height together, even if you adjusted one axis. The main screen counts saved positions and shows the selected table's overrides. Direct VPX and frontend launches use the running table's path when the automatic plugin identifies it. Moving or renaming a table gives it a new profile. Two files with the same name in different folders stay independent.

To return all tables to the cabinet position, close VPX, check the cabinet defaults, and choose **Reset all table positions**. Confirm the count and align again when you play. The reset clears pending position adjustments and archives saved table positions under `settings/position-backups`. To recover a position, close VPX and DockAlign and copy its `.position` file from that backup into `settings`. Resetting one table is available under **Table profile → Position → Reset to global alignment**.

### Recent tables and favorites

Click **Add favorite** for the selected table. Open **Recent and favorites** to return to one of the 20 most recent VR tables, manage favorites or pick a **Random favorite**. Selecting a table lets you review its profile before launching. **Random table** still picks from the current folder.

Recent entries are recorded when the DockAlign VR layer sees the table. Missing favorites stay listed so you can remove them. Random selection skips missing files and avoids the current favorite when another is available. History and favorite paths stay on this computer.

## Cabinet controls

![Cabinet controls with a simulated joystick](images/controls.png)

Start with the plunger at rest, select **Detect plunger**, then pull and release. Check the travel meter. Tap the cabinet to see current and peak nudge readings. **Save buttons only** discards pending plunger edits. **Save all** includes the plunger and optionally nudging. Changes saved inside **Tune nudge** take effect independently of that checkbox.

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
| R7 / R8 | Coin-door volume down / up on supported ROMs |
| L2 in the games list | Show in-game controls on the model |
| R7 in the games list | Select a random table |
| R8 in the games list | Favorites only / hold to add or remove the table |
| R3, R5, R6 | Unassigned |

Click a position on the live map or double-click a row in setup to change its VPX actions. Use **Learn selected input** if a physical button sends a different signal than expected. Hover over the setup controls for help.

### A VPX copy with its own settings folder

Some people keep a second copy of VPX that starts with its own settings folder, for streaming or testing (a shortcut with `-PrefPath` or `-Ini`). That copy never reads the controls DockAlign saves, so a new layout does nothing there.

From 1.15.1, open **Controls and nudge**, connect the cabinet and click **Other VPX settings...**. Add that copy's `VPinballX.ini` and click **Copy controls now**. From then on DockAlign copies your buttons, plunger and nudge mappings to every file on the list each time you save them, and keeps a backup of the file in its settings folder first. Only the control mappings are copied. Graphics, sound, tilt angle and everything else in that file stay as they are. **Remove** takes a file off the list without touching it.

### If VPX applied its own controller defaults

From 1.15.1, **Install or refresh** switches this offer off for the X-Arcade, so a cabinet that DockAlign has set up is not asked again. The rest of this section is for a layout that was already accepted.

VPX 10.9 sees each port of the X-Arcade as an Xbox 360 controller. When it meets one it has not seen, it offers to apply default controls for that pad. This can happen again after a driver or VPX update changes how the cabinet identifies itself. Accepting the offer adds VPX's pad layout on top of the cabinet's. Some buttons then do two things. **Play** in the games list can also step to the previous game, so the wrong table launches.

Close VPX and open **Controls and nudge**. DockAlign detects VPX's defaults on the cabinet and offers to undo them. If you decline, choose **Restore default actions** and save when you are ready. Both do the same thing:

- restore this model's default actions on the main port,
- remove everything VPX mapped to the cabinet's unused second port,
- tell VPX not to offer its layout for that port again.

Learned inputs, the plunger and nudge settings stay as they are. A port that carries your plunger is never cleared. Actions you assigned yourself are reset, so reassign those afterwards. A backup of the VPX settings is saved in DockAlign's `settings` folder first.

DockAlign recognizes the second port by its device ID, which matches the main port apart from one field. A real Xbox 360 pad can match too. The confirmation names each device before anything is removed.

A button that triggers one of VPX 10.9's list or menu actions shows a plus sign after its label. Open the action editor to see or change it.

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

Open **Controls and nudge** and choose **Tune nudge** or **Tune plunger**. Each window has its own filters and live preview. Hover over a setting, its value or the arrows for help.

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
- **Smoothing** softens fast vibration. Raise it by 5 to 10 ms if the green trace looks fuzzy. Lower it if light taps feel late.
- **Rebound suppression** reduces rocking after a strong push. If one slap gives a second kick, raise suppression by 10 percentage points.
- **Recovery time** controls how long that reduction lasts. At 300 ms, half the initial reduction remains after 150 ms. Try 50 ms longer if later swings get through. Setting either recovery or suppression to zero disables rebound suppression.

**Try one sideways slap, then two deliberate taps.** Watch Side (X) in Tune nudge. Look for one clear green peak on the slap and two distinct responses on the taps. Change one setting at a time. If the second tap gets lost, shorten recovery or reduce suppression.

A hard slap can make a small cabinet rock almost as far back as the original push. During recovery, DockAlign reduces even a strong reversal until the sensor spends 50 ms near center. A fresh strong push can then pass at full strength. Once recovery ends, the next strong push also passes normally. Very fast intentional counter-nudges can feel softer. Shorten recovery if that happens.

Some purple movement is normal when the controller physically rocks. Look for a smaller green return and check how the ball responds. If the purple trace hits both edges, repeat more gently to check for clipping. If green settles quickly while the table still shakes, check VPX strength, table overrides and table physics.

Choose Save nudge and reopen the table. A custom table nudge profile takes priority over cabinet filter settings.

### Tuning a physical plunger

![Plunger tuning with an example travel cap](images/plunger.png)

The line shows how far the virtual plunger travels for each physical pull. The dot follows the live release. Try one change at a time.

- Lower **Travel scale** if every shot is too strong. At 0.75× with other settings at defaults, half a pull gives 37.5% travel.
- Lower **Travel limit** to cap deep pulls. A 75% limit leaves a half pull unchanged at default scale. Scale applies after the cap.
- Raise **Sensitivity curve** for finer skill shots. At 100%, half a pull gives 25% travel while full pull still reaches 100% with other settings at defaults.
- Increase **Full release time** to slow a fast return. Try 80 ms. A slow physical release may already take longer.
- Check **X-Arcade plunger filter** if you bring the plunger home by hand (VPX 10.9). VPX treats any return faster than about one stroke a second as a release: the plunger on screen jitters and the ball is launched. With this on, a guided plunger pushes the ball only as fast as it arrives, and a plunger you let go launches as usual. DockAlign sends the plunger's speed to VPX on the other axis of the same stick, so the plunger must be on a stick axis and that axis must not be a nudge sensor. Buttons on it keep working. It applies in VR, where DockAlign runs. In desktop play with this on, a released plunger pushes the ball more softly. Leave it off for a plunger that reports its own speed, such as a Pinscape.
- Lower **Guided return strength** if a plunger you guide home knocks the ball too far. It needs the X-Arcade plunger filter. VPX pushes the ball as fast as the plunger arrives, counted in plunger travels, and the X-Arcade's travel is short, so the same hand pushes harder than on a longer plunger. At 60% the last fifth of the travel comes in at about 60% of your hand's speed, and the plunger in the game comes to rest about a tenth of a second after your hand. A return between a hand's speed and a spring's gets a launch that grows with its speed. 100% changes nothing, and a plunger you let go launches as usual. Try 70%, then 60% or 80%.
- Older profiles with reduced **Maximum virtual pull** retain it as **Previous maximum pull**. It applies before the dead zone and limit. Set it to 100% and save to retire it.

Choose **Use settings**, then **Save all** in cabinet controls. **Save buttons only** leaves plunger changes unsaved.

Connect the cabinet before launching. The DockAlign OpenXR layer reads the first SDL acceleration and plunger position mappings at startup. Reopen the VR table after saving or reconnecting. Shared stick axes receive the same changes. Scripted launches and separate velocity sensors can behave differently. Check settings/alignment.log for connection messages. Settings backups include these adjustments when you restore controls.

### Sensor types and presets

| Control | Starting settings |
| --- | --- |
| Nudge | Intent Sensor, 60% strength, 15% dead zone on both axes |
| Nudge axes | 9.80665 m/s² unit scale, 0.85 limit, X normal, Y reversed |
| Plunger | Axis 5, 0% dead zone, 1.00× travel scale, 100% travel limit |

**Nudge sensor type** chooses how a slap becomes a push on the ball.

- **Intent Sensor** is VPX's own. VPX finds each push and rocks its simulated
  full-size cabinet from it. It works with any sensor, but that cabinet keeps
  rocking for over a second, so the ball sways after a hard slap.
- **Cabinet Sensor (direct)** is VPX's own. The ball follows the sensor
  exactly. Use it with a calibrated sensor on a real cabinet. Any ringing in
  the sensor reaches the ball.
- **X-Arcade Sensor (DockAlign)** appears on the X-Arcade XR profile. DockAlign
  removes the ringing of the X-Arcade tilt sensor so one slap is one push, then
  plays that push through a copy of VPX's cabinet. **Cabinet settle** sets how
  soon it stops: 0% matches VPX's cabinet, 50% gives one clear return, 100%
  stops almost at once. Deliberate side-to-side shaking still gets through.
  Hammering both flippers holds nudge until just after you stop, so tables
  that ask for it no longer tilt.
  Front taps closer than half a second count as one. VPX runs in direct mode
  at 113 kg and shows this type as Cabinet Sensor. Anti-Jiggy is not used.

**Filter defaults** is available on every profile while Intent Sensor or Cabinet Sensor is chosen. X-Arcade Sensor does not use these filters, so the button is hidden and the three fields read Not used. It sets Anti-Jiggy smoothing,
rebound suppression and recovery time to zero. These are the starting
values for a fresh setup. Generic profiles show only this preset. Existing
saved values stay in place until you choose **Save nudge**. Sensor calibration,
strength, axis direction and plunger settings stay as shown. Table overrides
still take priority. To use rebound suppression, set both its percentage and
recovery time above zero.

**Ghostie’s defaults** appears in Nudge tuning for the X-Arcade XR profile only. It loads
X-Arcade Sensor at 80% with 50% cabinet settle, 18% dead zones, 9.80665 m/s²
scale, 1.00 limits, normal X and reversed Y. Smoothing of 60 ms, rebound
suppression of 60% and recovery of 200 ms are kept for the other sensor types. Choose **Save nudge** to apply or **Cancel** to
discard. Updating DockAlign leaves existing tuning intact.

On VPX 10.9 the preset also enables simulated tilt at 3.40 degrees. A lower
angle makes tilt easier to trigger. VPX 10.9 standalone build 7267 starts
at 4 degrees. To keep your current filters, open Tune nudge, check Change tilt
threshold (degrees), enter your angle and choose Save nudge. Leave the box
clear to keep the existing VPX tilt settings. The checkbox controls what
you save this time, so it opens clear on every visit. The line under it
shows the angle that is saved, and the message after Save nudge confirms it.
Clearing the checkbox does not disable simulated tilt.

3.40 is the middle of the three angles and was chosen with the X-Arcade Sensor nudge type on VPX 10.9. 2.85 is tight and competitive. On a generic cabinet, another sensor type or VPX 10.8, keep what VPX has unless you want tilt stricter. [Ghostie's defaults and tilt](#ghosties-defaults-and-tilt) lists the three levels the wizard offers.

**Tune nudge** shows live input and recent peaks. Release the plunger, center the left stick, and tap the cabinet. If the ball moves too much, lower strength in small steps. **Save nudge** applies those changes independently.

**Tune plunger** compares raw pull with the travel sent to VPX. If the meter moves backward, check **Reverse pull**. For a separate plunger device, use **Detect plunger** with the plunger at rest, then pull and release it. Choose **Use settings**, then **Save all**. Launch behavior also depends on the table.

To save plunger changes while keeping your current nudge setup, clear **Include nudge in Save all**.

## X-Arcade features

DockAlign started as table alignment, which works on any cabinet with two controller holders. Everything in this section is extra work for the original **X-Arcade Arcade2TV-XR** in purple Pinball/Solo mode. Choose that cabinet on the first page of the setup wizard to get all of it.

| Feature | What it does | Needs |
| --- | --- | --- |
| [Button layout](#cabinet-controls) | Fills in every button, the plunger and nudge, with a live map of the cabinet | VPX 10.8.1 or 10.9 |
| [X-Arcade Sensor nudge](#one-slap-one-push) | One slap gives one push instead of a second of wobble | VPX 10.8.1 or 10.9 |
| [Ghostie's nudge defaults](#ghosties-defaults-and-tilt) | Loads the nudge settings I play with in one click | VPX 10.8.1 or 10.9 |
| [Tilt levels](#ghosties-defaults-and-tilt) | Tight, medium or loose tilt in the setup wizard | VPX 10.9 |
| [X-Arcade plunger filter](#a-plunger-you-can-guide-home) | Guiding the plunger home by hand no longer launches the ball | VPX 10.9 |
| [Guided return strength](#tuning-a-physical-plunger) | Softens the push from a plunger you guide home | X-Arcade plunger filter |
| [VR cabinet model](#vr-cabinet-preview) | Shows the controller and its button labels under the games list | VPX 10.9 standalone |
| [Quiet controllers](#in-the-headset) | Stops VPX vibrating the Quest controllers in their holders | VPX 10.9 |
| [Games list shortcuts](#games-list-buttons-on-the-purple-x-arcade) | Random table, favorites and a controls legend from the button banks | VPX 10.9 standalone |
| [X-Arcade's VPX firmware](#x-arcades-vpx-firmware) | Built-in layout with an Alt button for X-Arcade's own VPX firmware, and no tilt from the plunger | VPX 10.9 |
| [Undo VPX's pad defaults](#if-vpx-applied-its-own-controller-defaults) | Removes the Xbox 360 layout VPX can add on top of the cabinet's | VPX 10.9 |

The nudge and plunger work was tuned from recordings of one cabinet, mine. The charts below come from those recordings. If yours feels different, change **Cabinet settle** or go back to one of VPX's own sensor types.

### X-Arcade's VPX firmware

X-Arcade has a dedicated VPX firmware for the original Arcade2TV-XR (v1.03 when this was written), flashed from their configurator. The cabinet then appears as one controller instead of two Xbox pads. Every button has its own input, the right stick has all four directions and the plunger has its own axis.

From 1.15.0 DockAlign recognizes this firmware by itself. Choose **Arcade2TV-XR** in the setup wizard as before. Purple mode on the earlier firmware works as it always has, and nothing changes for it.

After flashing, close VPX, open **Controls and nudge**, connect the cabinet and choose **Restore default actions**. It offers two layouts: **DockAlign**, below, and **VPX default**, the one VPX applies to this firmware itself. Save when the map looks right. If you switch firmware again later, open the controls and save once more.

| Button | Press | With Alt held |
| --- | --- | --- |
| Side buttons | Flippers | |
| Top left | Coin 1 | Coin 2 |
| Top right | Start | Reset |
| L1 | Left magna save | |
| L2 | Free (games list: show controls) | |
| L3 | Pause | Performance overlay |
| L4 | Height + | |
| L5 | DockAlign alignment | |
| L6 | Alt | |
| L7 | Height − | |
| L8 | Tweak menu | Rules |
| R1 | Right magna save | Coin door |
| R2 | Launch | |
| R3 | Empty (under the right palm) | |
| R4 | Exit | |
| R5 | Extra ball | |
| R6 | Empty (under the right palm) | |
| R7 | ROM volume − | Service cancel |
| R8 | ROM volume + | Service enter |
| Right stick up / down | Menu up / down | VPX volume + / − |
| Right stick left / right | Menu left / right | |

The flippers and magna saves also move through VPX's menus, as before.

**Alt button.** Hold Alt and press another button for a second action. Click a button on the live map to choose what it does **When pressed** and **With Alt held**, or tick **This is the Alt button** to move Alt. Alt actions are teal on the map and read "Alt: ..." on the VR model. The Alt layer is available on this firmware only, because in purple mode several buttons share one signal.

**Plunger guard.** Letting the plunger go jolts the cabinet, and the tilt sensor reads the jolt as a shove, so a ball could start with the tilt bob already swinging. On this firmware DockAlign ignores nudges while the plunger is pulled and for 0.4 seconds after it comes back. The left stick sends the same signal as the tilt sensor, so it is quiet for that moment too. It applies in VR, where DockAlign runs inside VPX.

Two things to know. The plunger reports a full pull a little before the rod reaches its stop; that is the firmware, and it was the same before. And the sticks on the VR model: the right one follows your hand, the left one does not move.

### One slap, one push

The X-Arcade tilt sensor behaves like a spring. After one hard slap it keeps swinging side to side about 5.5 times a second, and each swing is only a little smaller than the last. VPX reads every swing outside its dead zone as another push, so the ball sways for a second or more.

![One slap on the cabinet and the tilt sensor swinging for two seconds afterwards](images/xarcade-nudge-ringing.png)

The **X-Arcade Sensor** nudge type cancels swings at that rate. The slap arrives once. DockAlign then plays it through a copy of VPX's simulated cabinet, so the push still has a return. **Cabinet settle** sets how soon that cabinet stops: 0% rocks as long as VPX's own, 100% stops almost at once, and 50% gives one push and one clear return.

![The same slap: the sensor in grey and the single push and return DockAlign sent to VPX in green](images/xarcade-nudge-filtered.png)

Shaking the cabinet side to side on purpose happens at the same rate as the ringing, so a plain filter would cancel that too. The difference is that ringing dies away and a shake holds its height. When strong swings hold, DockAlign passes them to VPX as they are. It needs a few swings to be sure, so the start of a shake is held back. Front-to-back shaking is not passed through.

![A deliberate shake: the first swings are held back, then the shake passes straight through](images/xarcade-nudge-shake.png)

Hammering both flippers also rocks the cabinet at that rate, and tables that ask for it used to tilt. Three presses of each flipper within three quarters of a second now hold the nudge. It comes back under a second after you stop. Hammering one flipper, or shaking without the flippers, works as before.

To turn it on, open **Controls and nudge → Tune nudge** and choose **X-Arcade Sensor (DockAlign)** as the nudge sensor type, then **Save nudge**. Updating from an older version keeps the sensor type you had, so you need to choose it once. [Sensor types and presets](#sensor-types-and-presets) describes all three sensor types.

### Ghostie's defaults and tilt

**Apply Ghostie's nudge defaults** on the wizard's X-Arcade page, or **Ghostie's defaults** in Tune nudge, loads X-Arcade Sensor at 80% strength with 50% cabinet settle and 18% dead zones. Buttons, plunger and table overrides stay as they are.

The next wizard page sets how easily the game tilts. It offers levels on VPX 10.9 only, because the angles were measured there.

| Level | Angle | Use it when |
| --- | ---: | --- |
| Tight | 2.85 degrees | You want competitive tilt |
| Medium | 3.40 degrees | You use X-Arcade Sensor. The preset sets this level |
| Loose | 4.00 degrees | You want what VPX 10.9 starts with, or use another sensor type |

On VPX 10.9 the preset sets Medium. On VPX 10.8 the preset leaves tilt as saved and the wizard page changes nothing. See [Setup wizard](#setup-wizard) for the wizard pages.

### A plunger you can guide home

The X-Arcade plunger reports its position only. VPX 10.9 has to guess whether you let go, and it decides you did once the plunger comes in more than a tenth of its travel in a tenth of a second. That is about one full stroke a second. Bringing the plunger home by hand is usually faster, so the plunger on screen jitters and the ball launches.

![A plunger guided home over a full second, which still falls 22% of its travel in the first tenth of a second](images/xarcade-plunger-guided.png)

VPX stops guessing when a plunger reports its speed as well. With **X-Arcade plunger filter** on, DockAlign works out the speed and sends it on the other axis of the plunger's stick. On the X-Arcade that axis carries Exit game and the coin door. Both keep working, because the speed signal stays below the level that triggers a button.

A plunger you let go does not simply stop at rest. It bounces, and the cabinet only reports every 10 to 30 ms. DockAlign judges the release at the first low reading and does not wait for the bouncing to end.

![A released plunger reporting 100, 82, 0, 47, 0, 17 and 0 as it bounces](images/xarcade-plunger-bounce.png)

Guide the plunger home and the ball gets a gentle push. Let go and it launches.

![Two recordings with the filter on: a guided return sends no launch and a release sends a full launch](images/xarcade-plunger-fixed.png)

Check **X-Arcade plunger filter** on the wizard's X-Arcade page or in **Tune plunger**. Save your plunger first and close VPX. It needs VPX 10.9 and applies in VR, where DockAlign runs. Leave it off for a plunger that reports its own speed, such as a Pinscape. [Tuning a physical plunger](#tuning-a-physical-plunger) has the details.

### In the headset

On the VPX 10.9 standalone player, the games list shows a model of the controller where your real one sits, with the action for each button above it. Press a button and its cap goes down on the model. The model follows measurements of a real Arcade2TV-XR. See [VR cabinet preview](#vr-cabinet-preview).

![The X-Arcade model below the games list with menu bindings](images/vr-cabinet.png)

Three buttons have games list shortcuts. **L2** switches the labels between menu and in-game controls. **R7** picks a random table. **R8** switches to your favorites, and holding it adds or removes the highlighted table. The favorites shortcut needs VPX 10.9 Beta 2 or later. In a table, R7 and R8 lower and raise ROM volume on supported ROMs while the coin door is open. See [Games list buttons on the purple X-Arcade](#games-list-buttons-on-the-purple-x-arcade).

VPX 10.9 plays its gamepad rumble on the Quest controllers as well: bumpers, slingshots, flipper hits, the plunger and nudges. In the holders that only buzzes against the cabinet, so DockAlign mutes it when the X-Arcade is your cabinet type in the setup wizard. VPX's own rumble settings are not changed and a gamepad still rumbles. Other cabinet types keep the vibration, and you can lower its strength in VPX's in-game Input Settings. The mute works while DockAlign's alignment is running, so it stops if `settings/alignment.log` says alignment was skipped.

## Status and backups

Choose **Refresh** after connecting a controller or aligning a table.

![VPX compatibility, cabinet, plunger mappings and last alignment](images/status.png)

- **VR in VPX** shows VPX's own VR switch: On, Autodetect or Off. Off means tables started from VPX itself open on the desktop. That is fine if you use DockAlign for the cabinet controls only. VPX 10.9's setup wizard switches VR off for every display mode except VR, so check this row if VR stops starting after you run it.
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
<summary>Play in the games list launches the wrong table</summary>

VPX's own Xbox 360 controller defaults are probably on the X-Arcade, so Play also steps to another game. Close VPX, open **Controls and nudge** and accept the offer to undo them, or choose **Restore default actions** and save. See [If VPX applied its own controller defaults](#if-vpx-applied-its-own-controller-defaults).

</details>

<details>
<summary>How do I adjust backglass volume?</summary>

On Williams WPC tables, push the right stick right to open the coin door. Outside the service menu, press R8 to raise ROM volume or R7 to lower it. Push right again to close the door.

These are service buttons. Inside a menu they can change the selected setting. Other ROMs may behave differently. ROM volume can affect music, speech, and effects together. VPX master volume is available separately in the action editor.

</details>

<details>
<summary>Alignment stopped working after an update</summary>

Check **Automatic alignment** and `settings/alignment.log`. If you moved DockAlign or the VPX update removed its plugin, choose **Install or refresh** again.

Any build of VPX 10.8.1 (from 5436) or 10.9.0 is supported without asking, and ignores older per-build Skip choices. **Disable** still turns off automatic alignment across the shared VPX profile. For a different VPX release, such as 10.9.1, open **Automatic alignment → Compatibility settings** to allow or skip a trial. DockAlign remembers your choice for that exact executable. If tracking behaves incorrectly, disable the trial and return to a working build.

</details>

## Settings, backups and removal

Automatic alignment installs files under `plugins/DockAlign` in the selected VPX folder. It updates `%APPDATA%\VPinballX\<version>\VPinballX.ini`. Other VPX installations sharing that file can see those control settings. Gamepad input remains active while the table runs, even if another window has focus.

To turn off automatic alignment, close VPX and choose **Automatic alignment → Disable**. This keeps your controls. You can then remove the dedicated `plugins/DockAlign` folder from each installation.

To roll back the shared settings, close VPX and DockAlign, back up the current INI, and restore the appropriate `settings/before-normal-*.ini` backup as `VPinballX.ini`. Restoring a whole file also reverses later edits. Keep DockAlign's `settings` folder if you want to retain your calibration and custom mappings.

### How launcher settings follow VPX

**Save and play in VR** launches VPX with private global and table INIs. On each launch DockAlign compares normal VPX settings with the last copy it saw. A newly added table plugin setting can reach a table you have already played.

- Changes to shared preferences follow normal VPX when the private value still matches the previous normal value. Changes made only in the private profile stay there.
- If both copies disagree about a changed value, check the rows you want from normal VPX. Leave rows unchecked to keep your private choices. Cancel stops the launch before the profiles are written.
- On the first upgrade there is no history. DockAlign imports new keys, keeps private-only values and asks about differing existing values and private plugin overrides. Some numbers may simply use different decimal formatting.
- On linked 10.9 installs, global input mappings participate in this review. On 10.8, cabinet controls stay private during launch. Alignment position and scale, DockAlign activation, editor preferences and recent history stay separate. Direct VPX launches continue to use their usual settings.

The launcher reads the selected version’s global INI (falling back to the selected installation) and the table's matching INI (falling back to the folder INI). It cannot discover arbitrary custom profiles passed by other frontends. If a whole source file is missing, the private copy stays available. Removing a key inside an available file can clear an inherited override.

DockAlign stores comparison copies beside its private INIs with the suffix `.upstream`. Keep these files private along with your settings. Before migration or a merge that changes an existing profile, DockAlign saves the prior INI in `profile-backups` beside that private INI. To undo, close both programs, restore the matching private INI and its saved comparison copy if present. To review an older profile again, move its `.upstream` file aside. Your cabinet measurements live separately in `cabinet.txt`.

### Checking for updates

Click **Check for updates** in the main window. DockAlign contacts the public GitHub Releases API only when you click. It compares versions locally. It sends no table names or settings. GitHub receives normal connection information and the DockAlign version. If GitHub is unavailable, alignment still works offline.

When a newer release exists you can choose **Update now** or **Open release page**. Nothing is downloaded until you choose Update now. Close VPX and save any edits in the main window first. Update now then does this:

1. Downloads the release ZIP from this project's GitHub releases and checks it against the SHA-256 GitHub publishes for it.
2. Copies the program files it is about to replace to `settings/update-backups`. The three newest backups are kept.
3. Replaces the program files. Your `settings` folder is never changed. If any file cannot be replaced, everything is put back and DockAlign tells you.
4. Restarts DockAlign. The new copy refreshes the plugin in every VPX folder where automatic alignment is installed from this copy and enabled, the same as **Install or refresh**, and keeps your selected player.
5. Shows what was refreshed and the release notes.

If the update is refused or fails, DockAlign offers the release page so you can update by hand as described under [Updating](#updating). To go back to the previous version, close DockAlign and copy the newest folder in `settings/update-backups` over the DockAlign folder.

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

The X-Arcade model in `source/cabinet_mesh.h` is generated from the CAD model in `source/cad/arcade2tv_xr`. The supplied header is all a build needs. To change the model, edit `build_arcade2tv_xr.py` and run `python source/cad/arcade2tv_xr/export_vr_mesh.py source/cabinet_mesh.h` with `build123d` installed.

This creates `DockAlign.exe`, `layer/DockAlign.dll` and `plugin/DockAlignPlugin.dll`. Keep the supplied manifest, sounds and plugin configuration alongside them. See [verification notes](../source/Verification.txt) for the Windows integration tests and their local VPX dependencies.
