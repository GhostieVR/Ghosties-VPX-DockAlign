# Ghostie's DockAlign

**Dock your VR controllers, press one button and line up the virtual flippers with your hands.**

I built DockAlign so I could switch Visual Pinball tables without having to line up my cabinet from scratch every time. Once automatic alignment is installed, you can close DockAlign and launch tables from VPX or your usual frontend.

**[Download DockAlign for Windows](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/latest)** · [User guide](docs/guide.md) · [Updating](docs/guide.md#updating) · [Troubleshooting](docs/guide.md#troubleshooting)

![DockAlign main window with VPX selection, setup and cabinet defaults](docs/images/alignment.png)

## What you need

- Windows x64, working OpenXR and two tracked controllers with fixed holders.
- VPX BGFX x64. Any build of **10.8.1** (from 5436) or **10.9.0** works without asking. Tested builds are 10.8.1 (5436 and 6935) and 10.9.0 standalone beta (7267 and 7328) and RC (7447). Other 10.9.0 standalone builds need the `.pdb` file shipped with VPX for the games list features. A different release, such as 10.9.1, runs as a trial. See [VPX setup](docs/guide.md#vpx-setup).
- Any cabinet that holds both controllers in repeatable positions. The original **X-Arcade Arcade2TV-XR** has a built-in layout for purple Pinball/Solo mode.

## Align your first table

1. Download the DockAlign ZIP attached to the release. Extract it to a permanent folder such as `C:\vPinball\DockAlign`.
2. Close VPX, run **DockAlign.exe** and follow the setup wizard. Choose your cabinet and VPX installation. You can keep your existing controls.
3. Under **Automatic alignment**, select **Install or refresh** for each VPX installation you use.
4. Open a table in VR. Once it appears, close any menus, wake both controllers and dock them. Immediately tap the **left VR thumbstick** or **L5** on the XR preset. Keep the controllers still until alignment locks.

## Games list shortcuts

On the purple X-Arcade, press **L2** to see your in-game bindings on the VR model. Press it again for menu labels. Random appears only on the menu legend. **R7** highlights a different random table from the visible list. Press Play when ready. Keep L2 unassigned in VPX. **R8** switches the list to your favorites and back. Hold it to add or remove the highlighted table. R7 and R8 keep their table bindings. R3, R5 and R6 have no DockAlign shortcuts.

The model buttons move with your hands. DockAlign also keeps the last aligned dock through tracking notices when the games list reopens. Refresh the plugin after updating.

## Returning to the games list

Align the VR games list once, then launch tables from it. When you come back, DockAlign restores the wheel and X-Arcade model from the last wheel alignment, even if VPX restarts OpenXR. This uses one-press alignment in the same standalone 7267, 7328 or 7447 player. Align again after restarting VPX, resetting tracking or moving the cabinet. With LOCAL tracking, dock both controllers on return. Each table still has its own alignment.

## Cabinet preview and table positions

The VPX 10.9 VR games list shows a **life-size Arcade2TV-XR with labeled buttons** by default for the X-Arcade profile. Align the wheel to match the physical controller. On standalone build 7267, 7328 or 7447, **Auto-save position → Current table only** saves adjustments when you return to the games list, so you can play several tables without quitting VPX.

![The life-size X-Arcade model in the VR games list with menu labels](docs/images/vr-cabinet.png)

Since 1.13.8 the model is drawn from measurements of a real Arcade2TV-XR, checked against the cabinet in passthrough. The buttons, sticks, trackball, speakers and dock pockets sit within a few millimetres of the real ones. To check the fit on your own cabinet, put `1` in `settings\cabinet-see-through.txt` and restart VPX. The model then draws each control as a green outline with no deck, so your cabinet shows through in passthrough.

[See the cabinet preview](docs/guide.md#vr-cabinet-preview) · [Set up the games list](docs/guide.md#using-the-built-in-vpx-109-games-list)

## Make it fit your cabinet

- [Fine-tune alignment](docs/guide.md#fine-tune-the-fit) or [save a position for one table](docs/guide.md#table-profiles)
- [Map controls](docs/guide.md#cabinet-controls) and [tune nudging and plunger travel](docs/guide.md#cabinet-tuning)
- [Check status and backups](docs/guide.md#status-and-backups) or [report an issue](docs/guide.md#reporting-an-issue)
- [Build from source](docs/guide.md#building-from-source) · [Verification notes](source/Verification.txt)
