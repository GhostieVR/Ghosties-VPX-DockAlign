# Ghostie's DockAlign

**Dock your VR controllers, press one button and line up the virtual flippers with your hands.**

I built DockAlign so I could switch Visual Pinball tables without having to line up my cabinet from scratch every time. Once automatic alignment is installed, you can close DockAlign and launch tables from VPX or your usual frontend.

**[Download DockAlign for Windows](https://github.com/GhostieVR/Ghosties-VPX-DockAlign/releases/latest)** · [User guide](docs/guide.md) · [Updating](docs/guide.md#updating) · [Troubleshooting](docs/guide.md#troubleshooting)

![DockAlign with cabinet alignment, table profiles and VPX launch controls](docs/images/alignment.png)

## What you need

- Windows x64, working OpenXR and two tracked controllers with fixed holders.
- VPX BGFX x64. Tested alignment builds are **10.8.1** (5436 and 6935) and **10.9.0 standalone beta** (7267). See [VPX setup](docs/guide.md#vpx-setup) for other builds.
- Any cabinet that holds both controllers in repeatable positions. The original **X-Arcade Arcade2TV-XR** has a built-in layout for purple Pinball/Solo mode.

## Align your first table

1. Download the DockAlign ZIP attached to the release. Extract it to a permanent folder such as `C:\vPinball\DockAlign`.
2. Close VPX, run **DockAlign.exe** and follow the setup wizard. Choose your cabinet and VPX installation. You can keep your existing controls.
3. Under **Automatic alignment**, select **Install or refresh** for each VPX installation you use.
4. Open a table in VR. Once it appears, close any menus, wake both controllers and dock them. Immediately tap the **left VR thumbstick** or **L5** on the XR preset. Keep the controllers still until alignment locks.

## New in 1.9

The VPX 10.9 games list can show a **life-size Arcade2TV-XR with labeled buttons** after you align. This is a preview. On standalone build 7267, **Auto-save position → Current table only** saves adjustments when you return to the games list, so you can play several tables without quitting VPX.

[See the cabinet preview](docs/guide.md#vr-cabinet-preview) · [Set up the games list](docs/guide.md#using-the-built-in-vpx-109-games-list)

## Make it fit your cabinet

- [Fine-tune alignment](docs/guide.md#fine-tune-the-fit) or [save a position for one table](docs/guide.md#table-profiles)
- [Map controls](docs/guide.md#cabinet-controls) and [tune nudging and plunger travel](docs/guide.md#cabinet-tuning)
- [Check status and backups](docs/guide.md#status-and-backups) or [report an issue](docs/guide.md#reporting-an-issue)
- [Build from source](docs/guide.md#building-from-source) · [Verification notes](source/Verification.txt)
