# Ghostie's DockAlign

**Dock your VR controllers, press one button and line up the virtual flippers with your hands.**

I built DockAlign so I could switch Visual Pinball tables without having to line up my cabinet from scratch every time. Once automatic alignment is installed, you can close DockAlign and launch tables from VPX or your usual frontend.

**[Download DockAlign for Windows](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/latest)** · [User guide](docs/guide.md) · [Updating](docs/guide.md#updating) · [Troubleshooting](docs/guide.md#troubleshooting)

![DockAlign with cabinet alignment, table profiles and VPX launch controls](docs/images/alignment.png)

## What you need

- Windows x64, working OpenXR and two tracked controllers with fixed holders.
- VPX BGFX x64. Tested alignment builds are **10.8.1** (5436 and 6935) and **10.9.0 standalone beta** (7267 and 7328). Later 10.9 standalone betas run as a trial and need the `.pdb` file shipped with VPX. See [VPX setup](docs/guide.md#vpx-setup) for other builds.
- Any cabinet that holds both controllers in repeatable positions. The original **X-Arcade Arcade2TV-XR** has a built-in layout for purple Pinball/Solo mode.

## Align your first table

1. Download the DockAlign ZIP attached to the release. Extract it to a permanent folder such as `C:\vPinball\DockAlign`.
2. Close VPX, run **DockAlign.exe** and follow the setup wizard. Choose your cabinet and VPX installation. You can keep your existing controls.
3. Under **Automatic alignment**, select **Install or refresh** for each VPX installation you use.
4. Open a table in VR. Once it appears, close any menus, wake both controllers and dock them. Immediately tap the **left VR thumbstick** or **L5** on the XR preset. Keep the controllers still until alignment locks.

## New in 1.13.4

VPX 10.9 sees each port of the X-Arcade as an Xbox 360 controller and offers to apply its default pad controls. Accepting them gave some cabinet buttons a second job. **Play** in the games list could also step to the previous game, so the wrong table launched.

DockAlign now notices this when you open **Controls and nudge** and offers to undo it. You can also choose **Restore default actions** and save. Either way DockAlign also clears what VPX mapped to the cabinet's unused second port and tells VPX not to offer its layout for that port again. See [If VPX applied its own controller defaults](docs/guide.md#if-vpx-applied-its-own-controller-defaults).

The action editor now lists the VPX 10.9 list and menu actions, so a button that triggers one shows it.

## New in 1.13.3

DockAlign now uses headset tracking to help restore the VR games list when Virtual Desktop recenters the room. If the room stays in place, DockAlign reuses the saved dock even when you move. Saved table positions remain separate.

On **Quest with Virtual Desktop**, use a **room-scale boundary** if space allows. In the headset, open **Virtual Desktop > Streaming > Advanced Options** and enable **Center to play space (Stage tracking)**. Restart VPX after changing the boundary and align the games list once. With STAGE tracking, the controllers can sleep between games.

Stationary boundaries still work. If the room recenters while you move, the estimate can be off. Wake both docked controllers and press Align if needed. The [setup guide](docs/guide.md#quest-and-virtual-desktop) shows the wizard recommendation. The [return guide](docs/guide.md#returning-from-a-table) explains the new log messages.

## New in 1.13.2

Guiding the plunger home by hand no longer launches the ball in VPX 10.9. VPX treated any return faster than about one stroke a second as a release, so the plunger on screen jittered and the ball shot up the lane. Check **X-Arcade plunger filter** under **Controls and nudge → Tune plunger**, or tick it on step 3 of the setup wizard. A guided plunger then pushes the ball only as fast as it arrives, and a plunger you let go launches as usual.

New installations start the VR games list at **40 cm** and **160%**, and **Raise player** at **−10 cm**. Updating keeps your saved values.

## New in 1.13.1

VPX 10.9.0 **Beta 2** (build 7328) replaced Beta 1, and it moved the internals DockAlign reads on the VR games list. DockAlign now looks them up in the `VPinballX_BGFX64.pdb` file that ships with VPX, so the games list cabinet, one-press alignment, height buttons and saving at table close carry over to Beta 2 and to later 10.9 standalone betas without waiting for a DockAlign update. Beta 2 is verified: browse to its player under **Automatic alignment** and choose **Install or refresh**. A later beta asks once under **Compatibility settings** and needs its `.pdb` file beside the player.

The Arcade2TV-XR model in the games list is re-measured: a steeper control deck, an inset lower body, buttons on their real arcs and sticks that stand square to the deck. It now sits **3 cm** higher, the same as three presses of your height button.

## New in 1.13.0

One slap on the X-Arcade now gives one push on the ball and one return, without the wobble that used to follow a hard hit. Choose **X-Arcade Sensor (DockAlign)** under **Controls and nudge → Tune nudge → Nudge sensor type**, or tick Ghostie’s nudge defaults in the setup wizard. **Cabinet settle** sets how soon the simulated cabinet stops. Deliberate side-to-side shaking still gets through for outlane saves.

Updating keeps your current nudge settings, so X-Arcade owners need to choose the new mode once. Keep your settings folder.

Also fixed: the alignment lock at low frame rates, and restoring the saved games list position when a controller points at the list. Refresh **Automatic alignment** to update the plugin.

## New in 1.12.1

Pull your X-Arcade plunger in the VR games list and watch the knob follow your hand. Refresh **Automatic alignment** to update the plugin.

Ghostie’s defaults now sets the simulated tilt threshold to **2.75°**. To keep your own nudge tuning, open **Controls and nudge → Tune nudge**, check **Set tilt threshold (degrees)** and save just that adjustment. VPX 10.9 standalone build 7267 starts at **4°**.

## New in 1.12

- Check the selected table and its position above **Save and play in VR**. In **Controls and nudge**, test plunger travel and nudge input in separate sections.
- Choose position saving in the wizard. X-Arcade owners can opt into Ghostie’s nudge settings. Rebound suppression handles repeated sideways bounce after a slap.
- On standalone 7267 or 7328, release Align and use the mapped height buttons. To keep the cabinet at its aligned height, turn off **Move cabinet with games list height** in the DockAlign plugin settings.

After updating, open **Automatic alignment → Install or refresh** for each VPX copy.

## Games list shortcuts

On the purple X-Arcade, press **L2** to see your in-game bindings on the VR model. Press it again for menu labels. Random appears only on the menu legend. **R7** highlights a different random table from the visible list. Press Play when ready. Keep these inputs unassigned in VPX. R3 and R6 have no DockAlign shortcuts.

The model buttons move with your hands. DockAlign also keeps the last aligned dock through tracking notices when the games list reopens. Refresh the plugin after updating.

## Returning to the games list

Align the VR games list once, then launch tables from it. When you come back, DockAlign restores the wheel and X-Arcade model from the last wheel alignment, even if VPX restarts OpenXR. This uses one-press alignment in the same standalone 7267 or 7328 player. Align again after restarting VPX, resetting tracking or moving the cabinet. With LOCAL tracking, dock both controllers on return. Each table still has its own alignment.

## Cabinet preview and table positions

The VPX 10.9 VR games list shows a **life-size Arcade2TV-XR with labeled buttons** by default for the X-Arcade profile. Align the wheel to match the physical controller. On standalone build 7267 or 7328, **Auto-save position → Current table only** saves adjustments when you return to the games list, so you can play several tables without quitting VPX.

[See the cabinet preview](docs/guide.md#vr-cabinet-preview) · [Set up the games list](docs/guide.md#using-the-built-in-vpx-109-games-list)

## Make it fit your cabinet

- [Fine-tune alignment](docs/guide.md#fine-tune-the-fit) or [save a position for one table](docs/guide.md#table-profiles)
- [Map controls](docs/guide.md#cabinet-controls) and [tune nudging and plunger travel](docs/guide.md#cabinet-tuning)
- [Check status and backups](docs/guide.md#status-and-backups) or [report an issue](docs/guide.md#reporting-an-issue)
- [Build from source](docs/guide.md#building-from-source) · [Verification notes](source/Verification.txt)
