# Changelog

What changed in each DockAlign release. Downloads and full notes are on the [releases page](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases).

After any update, open **Automatic alignment → Install or refresh** for each VPX installation, and keep your `settings` folder.

## 1.15.1

Optional. Only the DockAlign app changed. Run **Install or refresh** once to switch off the prompt below.

**Other VPX settings.** A second copy of VPX that starts with its own settings folder, such as a streaming or test copy, never read the controls DockAlign saves. **Controls and nudge → Other VPX settings** now keeps such a copy on the same buttons, plunger and nudge mappings: add its `VPinballX.ini` once and DockAlign copies them every time you save. The [guide](docs/guide.md#a-vpx-copy-with-its-own-settings-folder) has more.

**No default-layout prompt.** **Install or refresh** stops VPX 10.9 offering its own default layout for the X-Arcade at launch.

## 1.15.0

For Arcade2TV-XR owners who flash X-Arcade's VPX firmware, and for anyone who uses the VR games list.

**X-Arcade's VPX firmware.** X-Arcade now has a dedicated VPX firmware for the original Arcade2TV-XR. Every button has its own input, the right stick has all four directions and the plunger has its own axis. DockAlign recognizes it by itself: after flashing, open **Controls and nudge**, connect the cabinet, choose **Restore default actions**, pick DockAlign's layout or VPX's own, and save. Purple mode on the earlier firmware works exactly as before. The [guide](docs/guide.md#x-arcades-vpx-firmware) has the layout.

**An Alt button.** On that firmware one button can be Alt: hold it and press another for a second action. DockAlign's layout has Alt on L6, with Reset, Rules, Coin 2, the coin door, the service buttons and VPX volume behind it, and leaves the two buttons under the right palm empty.

**No tilt from the plunger.** On that firmware DockAlign ignores nudges while the plunger is pulled and for 0.4 seconds after, so letting it go no longer swings the tilt bob.

**Favorite badge.** In the VR games list a rose **Favorite** badge floats above the cabinet while the highlighted table is a favorite. Hold **Ctrl+Shift** and use the arrow keys, Page Up and Page Down to move it.

**Quest controller labels.** Show controls (L2) also labels each Quest controller with what its buttons do in the games list.

**Status and backups shows whether VR is switched on in VPX.** VPX 10.9's setup wizard switches VR off for every display mode except VR. The new **VR in VPX** row shows On, Autodetect or Off.

The guided return hint suggests 70% first, and a new installation starts **Raise player** at -1 cm. Updating keeps your values.

## 1.14.0

For everyone.

**One height for every table.** Tables used to land at different heights on the same cabinet. VPX puts the front of the playfield a set distance below the docked controllers, and each table's author chooses that distance. DockAlign now reads it from the table and evens it out, so every table lands as if its author had left VPX's usual value. There is nothing to turn on.

**Raise player** now means the same thing on every table. Set it once, on any table, and the rest follow.

**Automatic position saving.** **Auto-save position** has a new choice, **Automatic**, and a new setup starts on it. Your first adjustment sets the position for every table. Each adjustment after that is saved only for the table you are playing. So you align your first table, adjust it until it feels right and quit, and every table you open after that lands in the same place. If your first adjustment was off, click **Recalibrate** beside Auto-save position and adjust again. Updating keeps the mode you already use.

**What moves after updating.** A table with no saved position whose author changed that distance lands at a new height, level with the others. Tables with a saved position stay exactly where you saved them, and so do tables whose authors left VPX's usual value. If you set **Raise player** on a table that moved, set it once more.

Optional: if you saved table positions mainly to fix their heights, **Reset all table positions** lets the shared height take over, and it backs them up first. There is no need to. Most tables then land within a couple of centimetres of where you had them and a few miss by more, so expect to set **Raise player** once afterwards. The [guide](docs/guide.md#one-height-for-every-table) has more.

To keep the old behaviour, put `off` in `settings\standard-height.txt`.

A new installation starts **Table away** at -30 cm and **Raise player** at -2 cm, where they were -32 cm and 0 cm. Updating keeps the values you saved.

This release also carries the 1.13.16 and 1.13.17 changes below, which were not published on their own: Quest 3 controllers on the X-Arcade model and the extra ball key for VPX 10.9.0 RC2 and newer.

`DockAlign.exe` and the OpenXR layer changed. The plugin is unchanged since 1.13.11.

## 1.13.17

For the X-Arcade model in the VPX 10.9 games list.

**Quest 3 controllers on the model.** With the X-Arcade model showing, a Quest 3 controller is drawn at each real controller, so you can see where they are and watch them dock. The A, B, X, Y and menu buttons, the thumbsticks, the triggers and the grips move with the real ones and turn amber while pressed. The Meta button is drawn but does not move: the headset keeps that button to itself. A controller that is asleep or not tracked is not drawn. There is nothing to turn on.

The models are fitted to Quest 3 controllers through Virtual Desktop. If they sit off on your setup, hold Ctrl+Alt with the games list showing and use the keys listed in the [guide](docs/guide.md#quest-3-controllers-on-the-model). To switch the models off, put `0` in `settings\quest-controllers.txt`.

**No more marker cubes.** The solid X-Arcade model no longer draws the two small cubes in the controller holders.

Only the OpenXR layer changed. `DockAlign.exe` is rebuilt for the version number and the plugin is unchanged since 1.13.11.

## 1.13.16

For VPX 10.9.0 RC2 and newer.

**Extra ball key.** VPX 10.9.0 RC2 renamed the Extra Ball action to Extra Ball / Buy-In and moved its keyboard key from B to 2. B is VPinMAME's add ball debug key again. When you give a cabinet button that action and VPX has no mapping for it yet, DockAlign keeps VPX's keyboard key beside your button. It now keeps 2, where it kept B. A mapping you already saved is not changed.

Nothing else changed for VPX 10.9.0 RC2, RC3 and RC4. Only `DockAlign.exe` changed. The OpenXR layer is the 1.13.15 file and the plugin is unchanged since 1.13.11.

## 1.13.15

For X-Arcade owners on VPX 10.9.

**Quiet controllers.** VPX 10.9 plays its gamepad rumble on the Quest controllers as well: bumpers, slingshots, flipper hits, the plunger and nudges. In the holders that only buzzes against the cabinet, most of all on busy tables. DockAlign now mutes it when the X-Arcade is your cabinet type in the setup wizard. There is nothing to turn on. VPX's own rumble settings are not changed and a gamepad still rumbles. Other cabinet types keep the vibration.

Only the OpenXR layer changed. The plugin is unchanged since 1.13.11.

## 1.13.14

For the X-Arcade plunger filter and Ghostie's nudge defaults.

**Guided return strength.** **Tune plunger** has a new setting under the X-Arcade plunger filter checkbox. A plunger you guide home by hand pushes the ball as fast as it arrives, and the X-Arcade's short travel makes that push harder than on a longer plunger. Lower the setting to soften it: at 60% the plunger meets the ball at about 60% of your hand's speed. A return between a hand's speed and a spring's now gets a launch that grows with its speed, where it used to switch on at once. The setting starts at 100%, which changes nothing. Try 60%. A plunger you let go launches as before.

**80% nudge strength.** Ghostie's nudge defaults load X-Arcade Sensor at 80%, where they loaded 70%. With Medium tilt a very hard shake can now reach the tilt limit.

**Nudge tuning with X-Arcade Sensor.** The three Anti-Jiggy filter fields now read **Not used**, where greyed numbers looked like locked settings, and **Filter defaults** is hidden because it only clears those filters. **Ghostie's defaults** still loads the whole X-Arcade nudge preset.

Updating keeps the strength you saved. To take the new default, apply Ghostie's nudge defaults again in the setup wizard or in **Tune nudge**. The plugin is unchanged since 1.13.11.

## 1.13.13

Tuning for the X-Arcade Sensor nudge type and the X-Arcade plunger filter.

**Shaking the cabinet.** A deliberate shake, the kind that jiggles a ball out of an outlane, used to reach the game at full strength all at once. That swung VPX's tilt bob past the limit at any tilt angle. A shake now comes in over half a second at 60% strength and starts after four steady swings, so the ball still moves and the game no longer tilts on every jiggle. A burst of slaps is no longer taken for a shake.

**Plunger brought in by hand.** A short pull guided back in was read as a release and launched the ball from the full height of the pull. Guide the plunger in now and the ball gets a gentle push. Let go and it launches as before.

**Medium tilt is the default.** Ghostie's nudge defaults set 3.40 degrees on VPX 10.9, where they set 2.85. The wizard's tilt page recommends Medium with X-Arcade Sensor. Tight is still there.

**70% nudge strength.** Ghostie's nudge defaults load X-Arcade Sensor at 70%, where they loaded 60%.

Updating keeps the strength and tilt angle you saved. To take the new defaults, apply Ghostie's nudge defaults again in the setup wizard or in **Tune nudge**. The plugin is unchanged since 1.13.11.

## 1.13.12

**Fixed.** On the X-Arcade model in the VR games list, pressing R2, R5, R7 or R8 also lit a second button. Each press now lights only its own button.

## 1.13.11

**A detailed X-Arcade model.** The Arcade2TV-XR in the VR games list is now generated from a 3D CAD model of the cabinet. It keeps the measured layout from 1.13.8 and adds the purple side trim, the speaker rings, the rear jack plate, two-piece buttons and ball-top joysticks at their real height. Button caps sink as you press them, the joysticks tilt with your hand and the plunger rod extends when you pull the knob.

**Cabinet opacity.** **VR wheel → Cabinet trim** has a new **Cabinet opacity** setting, from 100% down to 15%. A lower value lets more of your real cabinet show through in passthrough.

**Pedestal stand.** **Show pedestal stand in VR**, in the same dialog, draws the stand under the console. It is off when you start.

**Plugin.** Refresh the plugin after updating. The new plugin keeps the opacity and stand settings when VPX saves its own cabinet setting.

**Source.** The CAD model and the script that turns it into the VR model are in [source/cad/arcade2tv_xr](source/cad/arcade2tv_xr).

## 1.13.10

**Use default buttons.** On a new Arcade2TV-XR setup, step 3 of the setup wizard has a **Use default buttons** button. One click finds the cabinet's main port and saves the standard purple-mode buttons, the plunger and the nudge sensor, with a backup. If VPX had applied its own Xbox 360 layout to the cabinet, that is removed. The button shows only while no X-Arcade profile is saved, so it never replaces buttons you have changed.

**Saved tilt angle is shown.** In **Tune nudge** the tilt checkbox opens clear on every visit, which made a saved angle look unsaved. It is now named **Change tilt threshold (degrees)**, a line under it shows the angle that is saved, and the message after **Save nudge** says what happened to tilt. What is saved has not changed.

**Nudge defaults already applied.** When your controller already has Ghostie's nudge defaults, step 3 of the wizard says so in place of an unticked "recommended" box.

## 1.13.9

**Update from inside DockAlign.** When **Check for updates** finds a newer release it offers **Update now**. DockAlign downloads the release ZIP, checks it against the SHA-256 GitHub publishes, backs up the program files to `settings\update-backups`, replaces them, restarts, refreshes the plugin where automatic alignment is enabled and shows the release notes. Your `settings` folder is never changed. Versions up to 1.13.8 update by hand once.

**Tilt levels.** The setup wizard has a new page with three tilt levels for VPX 10.9: tight 2.85°, medium 3.40° and loose 4.00° (the VPX default). Tight is recommended only with the X-Arcade Sensor nudge type. Ghostie's nudge defaults set 2.85° on VPX 10.9 only.

**Per-table saving by default.** On a new setup, **Auto-save position** starts on **Current table only**, so each table you adjust keeps its own position. Before, it started on Off. An existing copy keeps its choice.

**Fixed.** With Auto-save position on Cabinet defaults, adjusting a table that has its own saved position copied that table's values into the shared position. The shared position now moves by the amount you adjusted, and that table's own position moves with it.

**Guide.** New [X-Arcade features](docs/guide.md#x-arcade-features) section with charts of the nudge filter and the guided plunger. Thirteen hover tips reworded.

## 1.13.8

**The VR X-Arcade now matches the real one.** The model in the VR games list is drawn from measurements of a real Arcade2TV-XR and checked against the cabinet in passthrough. The deck is shorter, the button rows are straight with 40 mm spacing, the side flipper buttons sit further back and lower, and the whole model sits 20 mm closer to you. If you saved a **Cabinet trim** for the old model, check it again. To check the fit, put `1` in `settings\cabinet-see-through.txt` and restart VPX.

**ROM volume moved to R7 and R8.** New defaults for the purple X-Arcade: R7 is Service 2 (ROM volume down), R8 is Service 3 (ROM volume up) and R5 is unassigned. A saved profile keeps its actions; use **Restore actions** to take the new defaults.

## 1.13.7

**DockAlign no longer asks about every new VPX build.** Any build of VPX 10.9.0 or 10.8.1 (from 5436) aligns without the "Untested VPX build" question, whatever its build number. DockAlign asks only for a different VPX release, such as 10.9.1.

On a 10.9.0 standalone build other than 7267, 7328 or 7447, the VR games list features need the `VPinballX_BGFX64.pdb` file that ships beside the player. Without it, table alignment still works. The 10.9.0 editor edition aligns tables without a trial. A Skip saved earlier for a 10.8.1 or 10.9.0 executable no longer applies. **Automatic alignment** and **Status** now say **Supported** where they said Verified.

## 1.13.6

**VPX 10.9.0 RC (build 7447) is verified.** The standalone player no longer asks about an untested build, and the VR games list features work without its `.pdb` file. Browse to the new `VPinballX_BGFX64.exe` under **Automatic alignment** and choose **Install or refresh**.

**Ghostie's nudge defaults now set the simulated tilt threshold to 2.85°** (was 2.75°), so the game is a little harder to tilt. Updating keeps your saved angle. To take the new value, run the setup wizard and apply Ghostie's nudge defaults, or open **Controls and nudge → Tune nudge** and check **Set tilt threshold (degrees)**.

## 1.13.5

**Favorites on the X-Arcade (VPX 10.9 Beta 2 and later).** On the VR games list, press **R8** to show only your favorites and again to go back. Hold R8 for about half a second to add the highlighted table to your favorites, or to remove it. VPX confirms with a notice and a quiet two-note sound. R8 on the VR model turns rose with a heart while the highlighted table is a favorite. R8 keeps its table binding.

**Hammering both flippers no longer tilts the game.** Some tables ask you to hit both flippers as fast as you can. With the **X-Arcade Sensor** nudge type, nudge is now held while you do and returns under a second after you stop.

**Setup wizard.** With more than one saved X-Arcade profile, the wizard now selects the newest and shows each one's saved date. Before, it could apply Ghostie's nudge defaults to an old profile and leave your cabinet unchanged. The box starts checked unless your controller already uses those defaults.

**Main window.** **Launch a table** starts closed. Click the heading to open it. **VR wheel** moved up beside **Alignment sounds**. New installations start **Raise player** at **0 cm**.

## 1.13.4

VPX 10.9 sees each port of the X-Arcade as an Xbox 360 controller and offers to apply its default pad controls. Accepting them gave some cabinet buttons a second job. **Play** in the games list could also step to the previous game, so the wrong table launched.

DockAlign now notices this when you open **Controls and nudge** and offers to undo it. You can also choose **Restore default actions** and save. Either way DockAlign also clears what VPX mapped to the cabinet's unused second port and tells VPX not to offer its layout for that port again. See [If VPX applied its own controller defaults](docs/guide.md#if-vpx-applied-its-own-controller-defaults).

The action editor now lists the VPX 10.9 list and menu actions, so a button that triggers one shows it.

## 1.13.3

DockAlign now uses headset tracking to help restore the VR games list when Virtual Desktop recenters the room. If the room stays in place, DockAlign reuses the saved dock even when you move. Saved table positions remain separate.

On **Quest with Virtual Desktop**, use a **room-scale boundary** if space allows. In the headset, open **Virtual Desktop > Streaming > Advanced Options** and enable **Center to play space (Stage tracking)**. Restart VPX after changing the boundary and align the games list once. With STAGE tracking, the controllers can sleep between games.

Stationary boundaries still work. If the room recenters while you move, the estimate can be off. Wake both docked controllers and press Align if needed. The [setup guide](docs/guide.md#quest-and-virtual-desktop) shows the wizard recommendation. The [return guide](docs/guide.md#returning-from-a-table) explains the new log messages.

## 1.13.2

Guiding the plunger home by hand no longer launches the ball in VPX 10.9. VPX treated any return faster than about one stroke a second as a release, so the plunger on screen jittered and the ball shot up the lane. Check **X-Arcade plunger filter** under **Controls and nudge → Tune plunger**, or tick it on step 3 of the setup wizard. A guided plunger then pushes the ball only as fast as it arrives, and a plunger you let go launches as usual.

New installations start the VR games list at **40 cm** and **160%**, and **Raise player** at **0 cm**. Updating keeps your saved values.

## 1.13.1

VPX 10.9.0 **Beta 2** (build 7328) replaced Beta 1, and it moved the internals DockAlign reads on the VR games list. DockAlign now looks them up in the `VPinballX_BGFX64.pdb` file that ships with VPX, so the games list cabinet, one-press alignment, height buttons and saving at table close carry over to Beta 2 and to later 10.9 standalone betas without waiting for a DockAlign update. Beta 2 is verified: browse to its player under **Automatic alignment** and choose **Install or refresh**. A later beta asks once under **Compatibility settings** and needs its `.pdb` file beside the player.

The Arcade2TV-XR model in the games list is re-measured: a steeper control deck, an inset lower body, buttons on their real arcs and sticks that stand square to the deck. It now sits **3 cm** higher, the same as three presses of your height button.

## 1.13.0

One slap on the X-Arcade now gives one push on the ball and one return, without the wobble that used to follow a hard hit. Choose **X-Arcade Sensor (DockAlign)** under **Controls and nudge → Tune nudge → Nudge sensor type**, or tick Ghostie’s nudge defaults in the setup wizard. **Cabinet settle** sets how soon the simulated cabinet stops. Deliberate side-to-side shaking still gets through for outlane saves. Hammering both flippers, as some tables ask for, no longer tilts the game: while both are pressed three or more times each in under a second, nudge is held, and it returns under a second after you stop.

Updating keeps your current nudge settings, so X-Arcade owners need to choose the new mode once. Keep your settings folder.

Also fixed: the alignment lock at low frame rates, and restoring the saved games list position when a controller points at the list. Refresh **Automatic alignment** to update the plugin.

## 1.12.1

Pull your X-Arcade plunger in the VR games list and watch the knob follow your hand. Refresh **Automatic alignment** to update the plugin.

Ghostie’s defaults now sets the simulated tilt threshold to **2.75°**. To keep your own nudge tuning, open **Controls and nudge → Tune nudge**, check **Set tilt threshold (degrees)** and save just that adjustment. VPX 10.9 standalone build 7267 starts at **4°**.

## 1.12

- Check the selected table and its position above **Save and play in VR**. In **Controls and nudge**, test plunger travel and nudge input in separate sections.
- Choose position saving in the wizard. X-Arcade owners can opt into Ghostie’s nudge settings. Rebound suppression handles repeated sideways bounce after a slap.
- On standalone 7267 or 7328, release Align and use the mapped height buttons. To keep the cabinet at its aligned height, turn off **Move cabinet with games list height** in the DockAlign plugin settings.

After updating, open **Automatic alignment → Install or refresh** for each VPX copy.
