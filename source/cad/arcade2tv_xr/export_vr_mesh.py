"""Export Build123d Arcade2TV-XR console (console-only) to a compact D3D11/OpenXR C header
for the live C:\\vPinball\\DockAlign (v1.13.x) installation.

Matches C:\\vPinball\\DockAlign\\source\\cabinet_xr.c origin & calibrated height/forward offsets:
    CAB_SHELF_Y  = -0.0115 m  (rear shelf top below Quest grip midpoint)
    CAB_CREASE_Z = -0.0890 m  (crease forward of dock midpoint)
    Slope        =  22.0 deg  (measured from straight-on side photo side_console_grid.jpg)
    Sticks       =  58.5 mm   (2.30 in, measured from user DeWalt tape photo)

Splits dynamic sub-meshes cleanly so cabinet_xr.c drives them live:
    - static console body (lid, tub, purple trims, button bezels, trackball, speakers, screws,
      jack plate + knobs + jacks, plunger boss + flange, joystick dust washers)
    - 24 pressable button caps driven by DockAlign's live travel[i] (DOCKALIGN_KEYS)
    - 2 movable short joysticks driven by travel[20]/travel[21] + live XInput 2-axis tilt
    - 1 movable chrome plunger (spring shaft + pull knob) driven by DOCKALIGN_PULL (plungerTravel)
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_arcade2tv_xr as mod

# Match C:\vPinball\DockAlign\source\cabinet_xr.c origin (meters)
CAB_SHELF_Y = -0.0115
CAB_CREASE_Z = -0.0890
Z_SHELF_TOP = mod.Z_SHELF_TOP

# Button cap label -> (kControls index or -1 for chrome mini-buttons, max stroke meters)
BTN_MAP = {
    "side_flipper_L_cap": (0, 0.0035, (-1.0, 0.0, 0.0)),
    "side_flipper_R_cap": (1, 0.0035, (1.0, 0.0, 0.0)),
    "button_TL_cap": (2, 0.0040, None),
    "button_TR_cap": (3, 0.0040, None),
    "button_L1_cap": (4, 0.0040, None),
    "button_L2_cap": (5, 0.0040, None),
    "button_L3_cap": (6, 0.0040, None),
    "button_L4_cap": (7, 0.0040, None),
    "button_L5_cap": (8, 0.0040, None),
    "button_L6_cap": (9, 0.0040, None),
    "button_L7_cap": (10, 0.0040, None),
    "button_L8_cap": (11, 0.0040, None),
    "button_R1_cap": (12, 0.0040, None),
    "button_R2_cap": (13, 0.0040, None),
    "button_R3_cap": (14, 0.0040, None),
    "button_R4_cap": (15, 0.0040, None),
    "button_R5_cap": (16, 0.0040, None),
    "button_R6_cap": (17, 0.0040, None),
    "button_R7_cap": (18, 0.0040, None),
    "button_R8_cap": (19, 0.0040, None),
    "chrome_button_1_cap": (-1, 0.0020, None),
    "chrome_button_2_cap": (-1, 0.0020, None),
    "chrome_button_3_cap": (-1, 0.0020, None),
    "chrome_button_4_cap": (-1, 0.0020, None),
}

SKIP_PREFIXES = ("stand_", "console_mount_spacer_")
STAND_PREFIXES = ("stand_", "console_mount_spacer_")
STAND_GLASS_LABELS = {"stand_acrylic_panel"}
PLUNGER_MOVING = {"plunger_spring_shaft", "plunger_knob"}
DECK_NORM_XR = (0.0, mod.SLOPE_COS, -mod.SLOPE_SIN)


def solid_spec(label: str) -> float:
    """Return specular glint strength [0..1] for realistic PBR-like micro-shading in VR."""
    if label == "trackball_ball":
        return 0.95
    if label.startswith("joystick_ball_"):
        return 0.85
    if (
        label.startswith("joystick_shaft_")
        or label in ("plunger_flange", "plunger_knob")
        or label.startswith("chrome_button_")
        or label.startswith("jack_")
        or label.startswith("speaker_screw_")
        or label.startswith("stand_splice_bolt_")
        or label.startswith("stand_panel_bolt_")
        or label.startswith("stand_wheel_axle_")
    ):
        return 0.90
    if label == "stand_acrylic_panel":
        return 0.78
    if (
        label == "plunger_spring_shaft"
        or label.startswith("speaker_ring_")
        or label == "jack_plate"
        or label.startswith("stand_foot_tab_")
    ):
        return 0.60
    if label.startswith("button_") or label.startswith("side_flipper_") or label == "touch_panel_strip":
        return 0.42
    if label.startswith("purple_"):
        return 0.36
    if label.startswith("stand_"):
        return 0.16
    return 0.08


def to_xr_pos(x_mm, y_mm, z_mm):
    return (
        x_mm * 0.001,
        (z_mm - Z_SHELF_TOP) * 0.001 + CAB_SHELF_Y,
        y_mm * 0.001 + CAB_CREASE_Z,
    )


def to_xr_vec(x, y, z):
    return (x, z, y)


def solid_rgb(solid):
    c = solid.color
    if c is None:
        return (0.7, 0.7, 0.7)
    t = tuple(c)
    return tuple(max(0.0, min(1.0, v ** 2.2)) for v in t[:3])


def tess_settings(label: str):
    if label.startswith("stand_splice_bolt_") or label.startswith("stand_panel_bolt_"):
        return (2.2, 1.35)
    if label.startswith("stand_"):
        return (3.0, 1.05)
    if label.startswith("console_mount_spacer_"):
        return (3.0, 1.05)
    if label.startswith("console_"):
        return (2.2, 0.65)
    if label.startswith("purple_"):
        return (1.6, 0.70)
    if label.startswith("speaker_screw_"):
        return (2.0, 1.25)
    if label.startswith("speaker_") or label.startswith("jack_") or label.startswith("knob_"):
        return (1.6, 0.85)
    if label.startswith("plunger_"):
        return (1.8, 0.90)
    if label.startswith("joystick_ball_") or label == "trackball_ball":
        return (1.2, 0.60)
    if label.endswith("_cap"):
        return (1.4, 0.90)
    return (1.5, 0.85)


def append_solid_tris(out_list, solid):
    tol, atol = tess_settings(solid.label)
    verts, faces = solid.tessellate(tolerance=tol, angular_tolerance=atol)
    if not faces:
        return 0
    rgb = solid_rgb(solid)
    spec = solid_spec(solid.label)
    cx = sum(v.X for v in verts) / len(verts)
    cy = sum(v.Y for v in verts) / len(verts)
    cz = sum(v.Z for v in verts) / len(verts)
    c_xr = to_xr_pos(cx, cy, cz)

    count = 0
    for f in faces:
        p0 = to_xr_pos(verts[f[0]].X, verts[f[0]].Y, verts[f[0]].Z)
        p1 = to_xr_pos(verts[f[2]].X, verts[f[2]].Y, verts[f[2]].Z)
        p2 = to_xr_pos(verts[f[1]].X, verts[f[1]].Y, verts[f[1]].Z)
        e1 = (p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2])
        e2 = (p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2])
        nx = e1[1] * e2[2] - e1[2] * e2[1]
        ny = e1[2] * e2[0] - e1[0] * e2[2]
        nz = e1[0] * e2[1] - e1[1] * e2[0]
        ln = math.sqrt(nx * nx + ny * ny + nz * nz)
        if ln < 1e-10:
            continue
        nx, ny, nz = nx / ln, ny / ln, nz / ln
        mx = (p0[0] + p1[0] + p2[0]) / 3.0 - c_xr[0]
        my = (p0[1] + p1[1] + p2[1]) / 3.0 - c_xr[1]
        mz = (p0[2] + p1[2] + p2[2]) / 3.0 - c_xr[2]
        if (nx * mx + ny * my + nz * mz) < 0.0 and (
            solid.label.startswith("joystick_ball_")
            or solid.label == "trackball_ball"
            or solid.label.startswith("joystick_shaft_")
        ):
            nx, ny, nz = -nx, -ny, -nz
            p1, p2 = p2, p1
        for p in (p0, p1, p2):
            out_list.append((p[0], p[1], p[2], nx, ny, nz, rgb[0], rgb[1], rgb[2], spec))
        count += 3
    return count


def _fmt_vert(v):
    return (
        f"    {{{v[0]:.5f}f,{v[1]:.5f}f,{v[2]:.5f}f,"
        f"{v[3]:.3f}f,{v[4]:.3f}f,{v[5]:.3f}f,"
        f"{v[6]:.3f}f,{v[7]:.3f}f,{v[8]:.3f}f,{v[9]:.2f}f}},"
    )


def main():
    out_path = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(r"C:\vPinball\DockAlign\source\cabinet_mesh.h")
    console_solids = [
        s for s in mod.all_solids
        if not any(s.label.startswith(p) for p in SKIP_PREFIXES)
    ]
    stand_solids = [
        s for s in mod.all_solids
        if any(s.label.startswith(p) for p in STAND_PREFIXES)
    ]

    pure_static = []
    btn_caps_data = []
    stick_data = [[], []]
    plunger_data = []

    for s in console_solids:
        lbl = s.label
        if lbl in BTN_MAP:
            ctrl_idx, stroke, custom_norm = BTN_MAP[lbl]
            buf = []
            append_solid_tris(buf, s)
            norm = to_xr_vec(*custom_norm) if custom_norm else DECK_NORM_XR
            btn_caps_data.append((lbl, ctrl_idx, buf, stroke, norm))
        elif lbl in ("joystick_shaft_L", "joystick_ball_L"):
            append_solid_tris(stick_data[0], s)
        elif lbl in ("joystick_shaft_R", "joystick_ball_R"):
            append_solid_tris(stick_data[1], s)
        elif lbl in PLUNGER_MOVING:
            append_solid_tris(plunger_data, s)
        else:
            append_solid_tris(pure_static, s)

    stand_solid = []
    stand_glass = []
    for s in stand_solids:
        if s.label in STAND_GLASS_LABELS:
            append_solid_tris(stand_glass, s)
        else:
            append_solid_tris(stand_solid, s)

    all_verts = list(pure_static)
    static_count = len(all_verts)

    final_btns = []
    for lbl, ctrl_idx, buf, stroke, norm in btn_caps_data:
        final_btns.append((lbl, ctrl_idx, len(all_verts), len(buf), stroke, norm))
        all_verts.extend(buf)

    final_sticks = []
    for side_idx, (sx, ss) in enumerate((mod.STICK_L_XS, mod.STICK_R_XS)):
        start = len(all_verts)
        all_verts.extend(stick_data[side_idx])
        py_mm = -ss * mod.SLOPE_COS
        pz_mm = Z_SHELF_TOP - ss * mod.SLOPE_SIN
        piv_xr = to_xr_pos(sx, py_mm, pz_mm)
        final_sticks.append((start, len(stick_data[side_idx]), piv_xr))

    plunger_start = len(all_verts)
    all_verts.extend(plunger_data)
    plunger_count = len(plunger_data)

    stand_all = list(stand_solid)
    stand_solid_count = len(stand_all)
    stand_glass_start = len(stand_all)
    stand_all.extend(stand_glass)
    stand_glass_count = len(stand_glass)

    lines = [
        "#pragma once",
        "// Auto-generated from Build123d Arcade2TV-XR CAD model (console + optional pedestal stand).",
        f"// DockAlign v1.13.x origin: CAB_SHELF_Y={CAB_SHELF_Y:.4f}, CAB_CREASE_Z={CAB_CREASE_Z:.4f}, slope=22.0 deg",
        f"// Console: {len(all_verts)} verts ({len(all_verts)//3} tris) | Static: {static_count//3} | Plunger: {plunger_count//3}",
        f"// Optional stand: {len(stand_all)} verts ({len(stand_all)//3} tris) | Solid: {stand_solid_count//3} | Acrylic: {stand_glass_count//3}",
        "",
        "typedef struct {",
        "    float px, py, pz;",
        "    float nx, ny, nz;",
        "    float r, g, b;",
        "    float spec;",
        "} CabMeshVert;",
        "",
        "typedef struct {",
        "    const char *name;",
        "    int ctrlIdx;",
        "    unsigned int start;",
        "    unsigned int count;",
        "    float maxStrokeM;",
        "    float nx, ny, nz;",
        "} CabBtnCapSlice;",
        "",
        "typedef struct {",
        "    unsigned int start;",
        "    unsigned int count;",
        "    float px, py, pz;",
        "} CabStickSlice;",
        "",
        f"#define CAB_MESH_STATIC_COUNT      {static_count}u",
        f"#define CAB_MESH_BTN_COUNT         {len(final_btns)}u",
        f"#define CAB_MESH_STICK_COUNT       {len(final_sticks)}u",
        f"#define CAB_MESH_PLUNGER_START     {plunger_start}u",
        f"#define CAB_MESH_PLUNGER_COUNT     {plunger_count}u",
        f"#define CAB_MESH_TOTAL_VERTS       {len(all_verts)}u",
        f"#define CAB_MESH_STAND_SOLID_COUNT {stand_solid_count}u",
        f"#define CAB_MESH_STAND_GLASS_START {stand_glass_start}u",
        f"#define CAB_MESH_STAND_GLASS_COUNT {stand_glass_count}u",
        f"#define CAB_MESH_STAND_TOTAL_VERTS {len(stand_all)}u",
        "",
        "static const CabMeshVert g_cabMeshVerts[CAB_MESH_TOTAL_VERTS] = {",
    ]
    for v in all_verts:
        lines.append(_fmt_vert(v))
    lines.append("};")
    lines.append("")
    lines.append("static const CabMeshVert g_cabStandVerts[CAB_MESH_STAND_TOTAL_VERTS] = {")
    for v in stand_all:
        lines.append(_fmt_vert(v))
    lines.append("};")
    lines.append("")
    lines.append("static const CabBtnCapSlice g_cabBtnCaps[CAB_MESH_BTN_COUNT] = {")
    for lbl, ctrl_idx, start, count, stroke, norm in final_btns:
        lines.append(
            f'    {{"{lbl}", {ctrl_idx}, {start}u, {count}u, {stroke:.4f}f, {norm[0]:.4f}f, {norm[1]:.4f}f, {norm[2]:.4f}f}},'
        )
    lines.append("};")
    lines.append("")
    lines.append("static const CabStickSlice g_cabSticks[CAB_MESH_STICK_COUNT] = {")
    for start, count, piv in final_sticks:
        lines.append(f"    {{{start}u, {count}u, {piv[0]:.5f}f, {piv[1]:.5f}f, {piv[2]:.5f}f}},")
    lines.append("};")
    lines.append("")
    out_path.write_text("\n".join(lines), encoding="ascii")
    print(f"Wrote {out_path} ({out_path.stat().st_size:,} bytes): "
          f"console {len(all_verts)//3} tris (static {static_count//3}, btns {sum(b[3] for b in final_btns)//3}, "
          f"sticks {sum(st[1] for st in final_sticks)//3}, plunger {plunger_count//3}), "
          f"stand {len(stand_all)//3} tris (solid {stand_solid_count//3}, glass {stand_glass_count//3})")


if __name__ == "__main__":
    main()
