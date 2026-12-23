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
- **Visual Pinball X 10.8.1 BGFX x64** with matching scripts (builds **5436** and **6935**), or the **10.9.0 beta 7267 and 7328 and RC 7447** editions described under [VPX setup](#vpx-setup).
- Two tracked VR controllers and fixed holders on the cabinet.
- Alignment works with other cabinets that can hold the two controllers in a repeatable position. For the included control layout, the original **X-Arcade Arcade2TV-XR** connected by USB in **purple Pinball/Solo mode**. The physical plunger accessory is optional.

Any build of VPX 10.8.1 (from 5436) or 10.9.0 allows alignment automatically. A different VPX release, such as 10.9.1, asks for approval the first time you use alignment. VPX 10.8.0 is unsupported for alignment. The original XR is the only cabinet with a built-in control layout in this release.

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

## Choosing your cabinet

**Launch a table** at the bottom of the main window starts closed, because most tables are launched from VPX's own games list. Click the heading to show the buttons for launching one table from DockAlign, and again to hide them. Dropping a .vpx file on the window opens it.

**Random table** picks another .vpx file in the selected table's folder. Click again to shuffle or use **Save and play in VR** when ready.

**Setup wizard** opens on a fresh normal launch. Reopen it from the main window to select your cabinet, check VPX and set up controls. Next on the first page saves your cabinet choice. For a new Arcade2TV-XR setup, open controls in step 3 and select the main cabinet controller. DockAlign fills in the button assignments. Choose Save all or Save buttons only to apply them. If your controls already work, click Next to keep them.

On the X-Arcade page, Apply Ghostie's nudge defaults starts checked once your controls are saved, unless that controller already uses them. The preset enables simulated tilt at 2.85 degrees. Hover over the checkbox to see how to change tilt alone. Save your controls first. If more than one main controller is listed, the newest saved profile is selected. Older profiles are usually controller ids that VPX no longer reports, and applying the preset to one leaves your cabinet unchanged. Next applies the same preset as Tune nudge, including any linked VPX profile. Clear the box to keep your tuning. Buttons, plunger and table overrides are preserved.

On the same page, check **X-Arcade plunger filter** to stop VPX 10.9 launching the ball when you bring the plunger home by hand. Save your plunger in Open controls first and close VPX. Next applies it. **Tune plunger** has the same checkbox.

![Optional X-Arcade nudge preset](images/wizard-ghostie.png)

Step 4 asks whether to save position adjustments automatically. Off keeps manual review. Current table only saves a separate position for each table. All tables updates the cabinet defaults while preserving individual table overrides. Next saves your choice. Reopening the wizard keeps your existing selection.

![Position saving choices](images/wizard-position.png)

**Generic cabinet** gives you 40 learnable rows without the XR button layout. Choose a device in **Controls and nudge**, select a row, click **Learn selected input**, release controls and press the desired button. Use **Change actions** to assign it. Include VR controller calibration. Repeat for the other buttons. Choose **Save buttons only** for a cabinet without a plunger. You can save nudging separately in **Tune nudge** if axes 1 and 2 are cabinet X and Y. For a plunger, detect or select its axis, check direction and choose **Save all**. Generic mode supports SDL joystick inputs. Alignment still needs two tracked VR controllers. The illustrated cabinet map belongs to the XR preset.

## Setup wizard and plugin updates

The setup wizard shows when to install the automatic alignment plugin. If your controls work, skip the button setup. Finish returns you to the main window. Launch a table as usual and wait until you see it in VR before docking both controllers and pressing alignment.

VPX 10.8.1 and 10.9.0 builds appear as **Supported**. An amber warning means the installed plugin needs an update. Close VPX and choose **Automatic alignment → Install or refresh**.

VPX 10.8.1 build 6935 saves room coordinates. DockAlign now records the starting room height at alignment and uses the change when you exit. Build 5436 keeps its original position format. After upgrading, start a table, wake and dock both controllers, then press alignment before using your height buttons. Exit without aligning again. Older captures lack the starting room height.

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

On standalone build 7267, 7328 or 7447, the cabinet alignment button and left stick click
can now place the games list with one press. Wake both controllers, hold
them steady or dock them, tap once and wait for the lock cue. VPX uses the
grip spacing for panel width. DockAlign starts at 160% of that width and
raises the center 40 cm above its usual position. Resizing keeps the center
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
their own settings. Cabinet defaults updates the shared position. Existing
table overrides still take priority.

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

On Windows x64 standalone VPX 10.9 BGFX build 7267, 7328 or 7447 with D3D11, select
the purple X-Arcade Arcade2TV-XR profile. **Always show X-Arcade in the
VR games list** is on by default. Look down when the list opens to see
the 24 by 17 inch controller. It starts below and in front of your
headset and stays in place as you look around. With one-press wheel
alignment enabled, dock both controllers and press alignment to match
the physical controller. Mapped menu actions appear above the buttons.
The mint DockAlign label marks the alignment button.
DockAlign reads normal VPX bindings and keeps exported labels as a fallback.
Check your device selection if multiple controllers share a layout.

The first view keeps the controls visible below the list. Press Align to
match your dock, then release the button before changing height. DockAlign checks that VPX has left controller positioning
before reporting that height adjustments are available.

Height up and down move the virtual cabinet by the same distance as the
games list, starting on the first launch. To keep the cabinet at its
physical height, open VPX Settings > Plugins > DockAlign and turn off
Move cabinet with games list height. Switching it off removes the temporary
height change. Align places both again. These movements leave cabinet trim,
saved table positions and calibration unchanged. The temporary adjustment
starts over when you return from a table.

Use Cabinet trim to move or turn the model independently of wheel size
and table alignment. Save both dialogs. You can also toggle visibility
in VPX under Settings → Plugins → DockAlign. The model hides in play.
Generic cabinet profiles and VPX 10.8.1 skip the model.

### Games list buttons on the purple X-Arcade

L2 (top middle on the left) shows the in-game controls on the model.
Press it again for menu labels. This is a reference for the VPX bindings.
The wheel still responds normally. Table scripts can give buttons extra uses.
Height + and Height - appear on the games list controls wherever you mapped
them. On the purple preset L4 and R4 raise the list and L7 lowers it.
Random appears only on the menu legend. The in-game legend shows R7's
table binding or leaves it blank. Switching legends does not change inputs.
R7 (bottom left on the right bank) selects a different random table in the
current filtered list. Press Play when ready. With one game there is no change.
R8 (bottom right on the right bank) switches the games list between your
favorites and the list you had before. Hold R8 for about half a second to add
the highlighted table to your favorites, or to remove it. VPX confirms each
change on screen, with a quiet two-note sound (rising for added, falling for
removed), and updates the list a couple of seconds later. VPX's list has no
favorite mark of its own, so R8 on the model shows it: while the highlighted
table is a favorite, R8 turns rose and reads "♥ Favorite". R8 keeps its
table binding (ROM volume up by default), so it needs no change in VPX. The
shortcut turns off only if you map R8 to something the games list itself uses,
such as Start or Launch. It needs VPX 10.9 Beta 2 or later.
R3, R5 and R6 have no DockAlign shortcuts.

R7 keeps its table binding too (ROM volume down by default), under the same
rule as R8. Leave L2 unassigned in VPX for its shortcut.
The shortcuts require the refreshed DockAlign plugin, a readable 10.9 input
profile and separate signals for these buttons. Existing bindings take priority.
The controls editor shows table assignments, so those two can say Unassigned.

Press a physical button to see its cap depress and turn amber. Release it
to see it spring back. Linked positions move together because they send
the same signal. The right stick follows its left and right inputs.
The front plunger follows the position axis saved in VPX, including a
separate plunger port, reversed pull, dead zone, scale and travel limit.
Pull slowly to check the motion. Release it to see the knob return.
These are guides to the physical controls. Pointing at the model does
not press a button.

### Returning from a table

The controller model sits half an inch (1.27 cm) closer to you than its original position. The same offset applies when the list opens, when you align it and when you return from a table. It never accumulates. The model is drawn 3 cm above that position, the same as three presses of your height button. Wheel placement, height and saved settings stay unchanged.

On standalone 7267, 7328 or 7447, enable one-press alignment. Dock both controllers
and align the games list once. Launch a table from that list. Align the
table as usual. When you close the table, look at the list for a moment.
DockAlign asks VPX to place the list at the last aligned dock and brings
the model back there too. Wheel height, size and cabinet trim still apply.
Later manual panel nudges are not recorded. A fresh wheel alignment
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

The preview uses a separate stereo layer. Check physical fit, readability,
menu overlap and frame rate in your headset before relying on it.

The X-Arcade model follows measurements of a real Arcade2TV-XR: a 24 inch wide top with a 225 mm deep shelf and a sloped deck 215 mm long at the center and button rows 40 mm apart. In passthrough recordings the bank buttons land within about 5 mm of the real ones.

To check the fit on your own cabinet, put `1` in `settings/cabinet-see-through.txt` and restart VPX. The model drops its deck, body, bezels and speaker grilles and draws each button, stick, the trackball and the speakers as a green outline with a dot at the center. Look at it in passthrough: each real control should sit inside its outline. If they are all off by the same amount, use Cabinet trim. Put `0` in the file, or delete it, and restart VPX for the normal model.

![Simulated left eye with sample menu bindings](images/vr-cabinet.png)

![The model showing in-game bindings with the plunger pulled](images/game-controls.png)

![VR wheel settings](images/wheel.png)

## Returning to the games list

By default, Save and play in VR can reopen the same standalone 10.9
player at its games list after a clean exit from a confirmed VR session.
Keep DockAlign open. If another player is running or a position still
needs review, the list may stay closed. Review the position before
launching again. Turn automatic reopening off in VR wheel if preferred.
Games launched inside the wheel already return there through VPX.

## Keep the position you found in VR

Align once on a familiar table. Use **Room Offset** on build 6935 or **View Offset** on build 5436 in Virtual Reality Settings to adjust X, Y and Z. Your existing height buttons work too. Close the table on standalone 7267, 7328 or 7447, or exit VPX on other builds. Review before starting another table.

Choose **Cabinet defaults** or **Current table only**, then click **Keep position**. The table name beside the changes identifies the captured game. Ignore the offer if you only wanted a temporary adjustment.

![Example showing changes to Table right, Table away and Raise player](images/position.png)

**Auto-save position** is off on a fresh installation. Choose a save destination before aligning to skip the review. A windowless helper saves at table close on supported standalone 7267, 7328 or 7447 sessions and on VPX exit otherwise. DockAlign's main window can stay closed. The helper skips automatic saving if it cannot calculate all three directions.

DockAlign accounts for the table's starting position. The raw VPX offsets can differ from the numbers shown here. Your chosen percentage stays fixed. Leave rotation and scale alone while adjusting. For manual entry while playing, choose **Enter VPX offsets** and copy only the axes you changed.

To undo a change, restore the previous measurements in **Table profile** or use **Save cabinet defaults** for cabinet defaults. Each capture also backs up the previous measurements in `settings/before-alignment-*.txt`.


## Fine-tune the fit

Cabinet defaults apply wherever a table has no position override. The defaults fit my setup. Start with a familiar table, then check a few others before settling on your measurements. Table authors sometimes model cabinets and playfields at slightly different heights.

| Setting | Default | What increasing it does |
| --- | ---: | --- |
| Table scale (%) | 100 | Enlarges each table proportionally |
| Table right | 0 cm | Moves the table to your right |
| Table away | −32 cm | Moves the table farther from you |
| Raise player | 0 cm | Makes you feel taller by lowering the table |

At 100%, DockAlign uses the dimensions saved by the table author. A widebody stays wider than a standard game. The midpoint stays aligned, so the virtual side rails can sit inside or outside your physical cabinet. The result depends on the accuracy of the table model.

To resize every table proportionally, change **Table scale (%)**, click **Save cabinet defaults** and align again. Try 95 for smaller or 105 for larger. Return to 100 for native size. The percentage is shared and accepts 10 to 200. Position auto-save leaves it alone.

With a direct VPX launch, the previous VPX size may appear until you align. **Save and play in VR** also sets the initial width in the private table profile. DockAlign reads the saved playfield bounds, adds the same 2.25 inches of cabinet allowance as VPX and applies your percentage. It leaves the table file untouched. If the saved bounds are unavailable, alignment stops and records the problem in settings/alignment.log. Save editor changes and reload before aligning. Use the standard VPX profiles or the supported INI arguments. If you change the VPX controller width ratio during play, save and reload before aligning.

If the virtual buttons are 4 cm too far away, subtract 4 from **Table away**. If the playfield feels too high, increase **Raise player**. Choose **Save cabinet defaults**, return to the table, and tap alignment again. You can make these adjustments while a table is running. For a table with its own saved position, use **Table profile** to edit that position.

## Table profiles

Set up your cabinet once. If Corvette needs a different height or a softer plunger, save just those changes for Corvette.

### Save a position after playing

Choose **Auto-save position** before aligning.

- **Off** lets you review the change before opening another table. Choose a destination and click **Keep position** if you want it.
- **Current table only** saves right, away and player height for the table running in VPX. Other tables keep their positions.
- **Cabinet defaults** updates the shared position for the axes you changed. Tables with saved positions keep their own values.

Upgrading keeps your previous choice. The former **All tables** mode is now named **Cabinet defaults**. To keep adjustments separate, select **Current table only** before your next alignment.

Launch the table, wait until it appears in VR, wake and dock both controllers, then immediately press alignment. Adjust position without aligning again. Close the table on standalone 7267, 7328 or 7447, or exit VPX on other builds. DockAlign skips a table-only save if it cannot identify the table.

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
| L2 | Show in-game controls on the wheel |
| R7 on the wheel | Select a random table |
| R8 on the wheel | Favorites only / hold to add or remove the table |
| R3, R5, R6 | Unassigned |

Click a position on the live map or double-click a row in setup to change its VPX actions. Use **Learn selected input** if a physical button sends a different signal than expected. Hover over the setup controls for help.

### If VPX applied its own controller defaults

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
- **Smoothing** softens fast vibration. Raise it by 5 to 10 ms if the green trace looks fuzzy. Lower it if light taps feel late.
- **Rebound suppression** reduces rocking after a strong push. If one slap gives a second kick, raise suppression by 10 percentage points.
- **Recovery time** controls how long that reduction lasts. At 300 ms, half the initial reduction remains after 150 ms. Try 50 ms longer if later swings get through. Setting either recovery or suppression to zero disables rebound suppression.

**Try one sideways slap, then two deliberate taps.** Watch Side (X) in Tune nudge. Look for one clear green peak on the slap and two distinct responses on the taps. Change one setting at a time. If the second tap gets lost, shorten recovery or reduce suppression.

A hard slap can make a small cabinet rock almost as far back as the original push. During recovery, DockAlign now reduces even a strong reversal until the sensor spends 50 ms near center. A fresh strong push can then pass at full strength. Once recovery ends, the next strong push also passes normally. Very fast intentional counter-nudges can feel softer. Shorten recovery if that happens.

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
- Older profiles with reduced **Maximum virtual pull** retain it as **Previous maximum pull**. It applies before the dead zone and limit. Set it to 100% and save to retire it.

Choose **Use settings**, then **Save all** in cabinet controls. **Save buttons only** leaves plunger changes unsaved.

Connect the cabinet before launching. The DockAlign OpenXR layer reads the first SDL acceleration and plunger position mappings at startup. Reopen the VR table after saving or reconnecting. Shared stick axes receive the same changes. Scripted launches and separate velocity sensors can behave differently. Check settings/alignment.log for connection messages. Settings backups include these adjustments when you restore controls.

### Nudge and plunger tuning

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

**Filter defaults** is available on every profile. It sets Anti-Jiggy smoothing,
rebound suppression and recovery time to zero. These are the starting
values for a fresh setup. Generic profiles show only this preset. Existing
saved values stay in place until you choose **Save nudge**. Sensor calibration,
strength, axis direction and plunger settings stay as shown. Table overrides
still take priority. To use rebound suppression, set both its percentage and
recovery time above zero.

**Ghostie’s defaults** appears in Nudge tuning for the X-Arcade XR profile only. It loads
X-Arcade Sensor at 60% with 50% cabinet settle, 18% dead zones, 9.80665 m/s²
scale, 1.00 limits, normal X and reversed Y. Smoothing of 60 ms, rebound
suppression of 60% and recovery of 200 ms are kept for the other sensor types. Choose **Save nudge** to apply or **Cancel** to
discard. Updating DockAlign leaves existing tuning intact.

The preset also enables simulated tilt at 2.85 degrees. A lower
angle makes tilt easier to trigger. VPX 10.9 standalone build 7267 starts
at 4 degrees. To keep your current filters, open Tune nudge, check Set tilt
threshold (degrees), enter your angle and choose Save nudge. Leave the box
clear to keep the existing VPX tilt settings. The checkbox controls what
you save this time. Clearing it does not disable simulated tilt.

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
