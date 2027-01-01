# Ghostie's DockAlign

**Dock your VR controllers, press one button and line up the virtual flippers with your hands.**

https://github.com/user-attachments/assets/39827c2d-14f6-4282-96ae-3d9b9f58ce29

I built DockAlign so I could switch Visual Pinball tables in VR without lining up my cabinet from scratch every time. Once automatic alignment is installed, you can close DockAlign and launch tables from VPX or your usual frontend.

**[Download DockAlign for Windows](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/latest)** · [User guide](docs/guide.md) · [What's new](CHANGELOG.md) · [Troubleshooting](docs/guide.md#troubleshooting)

## What it does

### One-press alignment

Put both VR controllers in their holders and tap one button. DockAlign moves the virtual table so its flippers and buttons sit where your real ones are. It works in every table, and each table can keep its own position.

- **Automatic.** A small VPX plugin does the work, so DockAlign does not need to be running while you play.
- **Per table.** Adjust a table in VR and the position can be saved when you close it. [Table profiles](docs/guide.md#table-profiles)
- **Fits your cabinet.** Set scale, distance and height once as cabinet defaults. [Fine-tune the fit](docs/guide.md#fine-tune-the-fit)
- **One height for every table.** Table authors each choose their own playfield height. DockAlign evens that out, so every table lands at the same height on your cabinet. [One height for every table](docs/guide.md#one-height-for-every-table)

### A life-size cabinet in the VPX 10.9 games list

On the X-Arcade Arcade2TV-XR, the VR games list shows a model of the cabinet under your hands, with every button labelled. The model is built from a 3D CAD model of a real cabinet, so the buttons sit where your hands find them.

![The Arcade2TV-XR model in the VR games list, with a label on each button](docs/images/vr-cabinet.png)

- **Buttons light up and sink as you press them**, the joysticks tilt, and the plunger knob follows your hand.
- **Your Quest 3 controllers are there too.** Each one is drawn where it really is, with buttons, thumbstick, trigger and grip that move and light as you press them.
- **Fits your passthrough.** Turn the model's opacity down to see more of the real cabinet, and add the pedestal stand if you want it.
- **L2** switches the labels between games list actions and your in-game bindings. The labels follow your own VPX mappings.
- **R7** jumps to a random table.
- **R8** shows only your favorites. Hold it to add or remove the highlighted table. R8 turns rose with a heart on a favorite.
- **Comes back in place.** Align the games list once and it returns to the same spot after each table.

[Set up the games list](docs/guide.md#using-the-built-in-vpx-109-games-list) · [Cabinet preview](docs/guide.md#vr-cabinet-preview) · [Games list buttons](docs/guide.md#games-list-buttons-on-the-purple-x-arcade)

### Nudge and plunger that behave on the X-Arcade

- **One slap, one push.** The **X-Arcade Sensor** nudge type removes the wobble that follows a hard hit. Deliberate shaking still gets through for outlane saves.
- **No tilt from hammering both flippers.** Nudge is held while you do, and returns under a second after you stop.
- **A plunger you can guide.** Bringing the plunger home by hand no longer launches the ball in VPX 10.9. Letting go launches as usual.
- **Tuned defaults in one tick.** The setup wizard can apply Ghostie's nudge defaults, and every value stays adjustable.
- **Three tilt levels.** The wizard offers tight, medium and loose tilt on VPX 10.9.

[X-Arcade features, with charts](docs/guide.md#x-arcade-features) · [Cabinet controls](docs/guide.md#cabinet-controls) · [Tuning nudge and plunger](docs/guide.md#cabinet-tuning)

## What you need

- **Windows x64** with working OpenXR and two tracked controllers in fixed holders.
- **VPX BGFX x64.** See the table below.
- **A cabinet that holds both controllers in the same place every time.** The **X-Arcade Arcade2TV-XR** has a built-in layout, in purple Pinball/Solo mode or on X-Arcade's dedicated VPX firmware. Other cabinets use the generic mode with learnable buttons.

| VPX | Builds | What works |
| --- | --- | --- |
| 10.9.0 standalone | **7267**, **7328** (Beta 2), **7447** (RC) | Alignment, VR games list cabinet. Favorites on R8 need 7328 or later. |
| 10.9.0 standalone | Any other build | As above, with the `VPinballX_BGFX64.pdb` that ships with VPX beside the player |
| 10.8.1 | Any build from **5436** | Table alignment |
| A different release, such as 10.9.1 | Trial | DockAlign asks once before aligning |

More on builds and editions in [VPX setup](docs/guide.md#vpx-setup).

## Align your first table

1. Download the ZIP from the [latest release](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/latest). Extract it to a permanent folder such as `C:\vPinball\DockAlign`.
2. Close VPX, run **DockAlign.exe** and follow the setup wizard. Choose your cabinet and VPX installation. You can keep your existing controls.
3. Under **Automatic alignment**, select **Install or refresh** for each VPX installation you use.
4. Open a table in VR. Once it appears, close any menus, wake both controllers and dock them. Tap the **left VR thumbstick**, or **L5** on the X-Arcade preset. Keep the controllers still until alignment locks.

![DockAlign's main window](docs/images/alignment.png)

On **Quest with Virtual Desktop**, a room-scale boundary with Stage tracking keeps the games list in place between tables. [Quest and Virtual Desktop](docs/guide.md#quest-and-virtual-desktop)

## Updating

From 1.13.9 on, click **Check for updates** in DockAlign and choose **Update now**. It downloads the release, checks it, keeps your settings and refreshes the plugin. [Checking for updates](docs/guide.md#checking-for-updates)

To update by hand, or from 1.13.8 and older:

1. Close VPX and DockAlign.
2. Copy the contents of the new DockAlign folder over your existing one. **Keep your `settings` folder.**
3. Open **Automatic alignment → Install or refresh** for each VPX installation. New features do nothing until the plugin is refreshed.

See [What's new](CHANGELOG.md) for each release and [Updating](docs/guide.md#updating) for details.

## Help and more

- [User guide](docs/guide.md) · [Troubleshooting](docs/guide.md#troubleshooting) · [Report an issue](docs/guide.md#reporting-an-issue)
- [Status and backups](docs/guide.md#status-and-backups) · [Settings, backups and removal](docs/guide.md#settings-backups-and-removal)
- [Build from source](docs/guide.md#building-from-source) · [Verification notes](source/Verification.txt)
