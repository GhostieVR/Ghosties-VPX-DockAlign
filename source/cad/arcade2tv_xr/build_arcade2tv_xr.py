"""Parametric X-Arcade Arcade2TV-XR (Console + Pedestal Stand) in Build123d — Rev 2.

Coordinate frame (mm, right-handed):
    Origin : (0, 0, 0) at floor, cabinet centerline, directly under the shelf/deck crease
    +X     : player's right
    +Y     : toward rear / screen (back of cabinet)
    +Z     : up from floor

Dimensions derived from:
    - Photo-triangulated overhead layout (c:\\vPinball\\cabinet-scan\\measured-layout.md)
    - Tape measurements (measurements.md)
    - Side-profile & close-up photos (PXL_20261223_174715941.jpg, 174829560.jpg, 174931350.jpg)
    - Official X-Arcade specs (44.5 in / 1130 mm total height, 24 in / 609.6 mm console width)
"""
import math
from build123d import (
    Align,
    Axis,
    Box,
    BuildPart,
    BuildSketch,
    Color,
    Compound,
    Cylinder,
    Locations,
    Mode,
    Plane,
    Polygon,
    Pos,
    Rectangle,
    RectangleRounded,
    Sphere,
    Vector,
    extrude,
    fillet,
)

# ==============================================================================
# 1. PARAMETRIC DIMENSIONS (mm)
# ==============================================================================

# --- Global / Console ---
CAB_W = 609.6                # Tape-measured 24.0 in exact width
CAB_HALF_W = CAB_W / 2.0     # 304.8 mm
Z_SHELF_TOP = 878.0          # Top of flat rear shelf above floor (side_grid.jpg)
SHELF_DEPTH = 225.0          # Crease (Y=0) to rear edge (Y=+225.0)
SLOPE_DEG = 22.0             # Deck downward slope angle (side_console_grid.jpg)
SLOPE_RAD = math.radians(SLOPE_DEG)
SLOPE_COS = math.cos(SLOPE_RAD)
SLOPE_SIN = math.sin(SLOPE_RAD)

DECK_LEN_CENTER = 214.7      # Crease to straight nose edge down slope
DECK_LEN_SIDE = 164.0        # Crease to outer front corner down slope
NOSE_HALF_W = 192.0          # Half-width of straight front nose edge
DECK_CORNER_R = 28.0         # Smooth rounding on deck outer front corners
LID_THICK = 16.0             # White top deck lid thickness
CONSOLE_HEIGHT = 149.0       # Shelf top down to flat bottom (tape ~150 mm, photo 149 mm)
Z_BOT = Z_SHELF_TOP - CONSOLE_HEIGHT  # 729.0 mm

# Rail pass-through notches in left/right sides of the rear shelf
RAIL_W = 38.0                # Width (X) of each upright twin-rail assembly
RAIL_OUTER_X = 304.8         # Flush with console outer side edges
RAIL_INNER_X = RAIL_OUTER_X - RAIL_W  # 266.8 mm
NOTCH_CLEARANCE = 2.5        # Clearance around rail inside shelf notch

# --- Pedestal Stand ---
STAND_TOP_Z = 1074.2         # Total height (lowered 50.8 mm / 2.0 in per VR fit check; was 1125.0 mm)
RAIL_LEAN_DEG = 16.6         # Upright lean backward (+Y as +Z increases)
RAIL_LEAN_RAD = math.radians(RAIL_LEAN_DEG)
RAIL_TAN = math.tan(RAIL_LEAN_RAD)
RAIL_COS = math.cos(RAIL_LEAN_RAD)

# At shelf height (Z = Z_SHELF_TOP), front face of front upright (#11)
UPRIGHT_FRONT_Y_AT_SHELF = 36.0   # 36 mm behind crease (leaves white bridge in front of rail)
UPRIGHT_BAR_DEPTH = 54.0          # Depth (normal to rail) of #11 and #9 steel tubes
UPRIGHT_GAP = 40.0                # Open gap/slot between #9 and #11
UPRIGHT_TOTAL_DEPTH = 2 * UPRIGHT_BAR_DEPTH + UPRIGHT_GAP  # 148.0 mm
TOP_CAP_T = 6.0

# Base rail (horizontal rectangular tube along Y on floor)
BASE_FOOT_H = 20.0           # Leveling foot pad height below rail bottom
BASE_RAIL_H = 50.0           # Base tube height (Z)
BASE_RAIL_W = 40.0           # Base tube width (X)
BASE_REAR_Y = 316.0          # Rear end of base rail (+Y)
BASE_FRONT_Y = -170.0        # Front end of base rail (-Y) -> total length 486 mm
BASE_MID_X = RAIL_OUTER_X - BASE_RAIL_W / 2.0  # 284.8 mm

# Lower splice plate (#13) wrapping the twin-upright joint
SPLICE_Z_BOT = 435.0
SPLICE_Z_TOP = 620.0
SPLICE_PLATE_T = 5.0

# Clear acrylic "X-Arcade" front panel between front uprights (below Z_BOT=729!)
PANEL_Z_BOT = 522.0          # Bottom of acrylic panel
PANEL_Z_TOP = 696.0          # Top of acrylic panel (174 mm tall, ~7 in, clears Z_BOT=729)
PANEL_T = 6.0                # Acrylic thickness
PANEL_FRAME_H = 16.0         # Top/bottom steel clamping rail height
PANEL_FRAME_T = 14.0         # Top/bottom rail depth

# --- Measured Top Controls (x, s) in mm ---
INCLUDE_LEFT_STICK = True    # Both left & right joysticks installed!
INCLUDE_PURPLE_TRIM = True   # Custom 3D-printed purple side trim & touch bezel

# Optional per-button press offset in mm (0.0 = released, up to 4.0 = pressed)
BUTTON_PRESS_MM = {}

MAIN_BUTTONS = [
    ("TL", -87.8, 31.5), ("TR", 88.2, 31.7),
    ("L1", -172.8, 80.9), ("L2", -132.8, 80.9), ("L3", -92.9, 80.2),
    ("L4", -173.1, 120.3), ("L5", -132.9, 120.3), ("L6", -93.1, 119.9),
    ("L7", -193.6, 160.3), ("L8", -153.6, 160.2),
    ("R1", 191.4, 80.6), ("R2", 231.0, 80.9), ("R3", 270.3, 80.1),
    ("R4", 191.7, 120.3), ("R5", 231.0, 120.6), ("R6", 270.4, 119.9),
    ("R7", 171.9, 159.6), ("R8", 211.4, 160.0),
]
BTN_BEZEL_R = 16.5
BTN_BORE_R = 13.0
BTN_BEZEL_H = 4.0
BTN_CAP_R = 12.5             # 0.5 mm radial clearance inside bezel bore
BTN_CAP_PROUD = 5.0          # Top sits 5.0 mm proud of bezel (9.0 mm total above deck)
BTN_STROKE_MAX = 4.0         # Full pressable travel before nearly flush with bezel

SMALL_BUTTONS = [(1.0, 59.0), (-56.0, 116.0), (57.0, 116.0), (1.0, 173.0)]
TRACKBALL_XY = (1.3, 120.5)
TRACKBALL_RING_R = 35.0
TRACKBALL_BALL_R = 28.6      # Standard 2.25" arcade trackball

# Tape-measured joystick heights (media_1798156565528_42dc7207.jpg):
#   ~1.5 mm dust washer + ~22.0 mm exposed chrome shaft + 35.0 mm ball = 58.5 mm (2.30 in) total!
STICK_L_XS = (-244.0, 101.0)
STICK_R_XS = (120.0, 98.0)
STICK_WASHER_R = 20.5
STICK_WASHER_H = 1.5
STICK_SHAFT_R = 4.5
STICK_SHAFT_EXPOSED_H = 22.0
STICK_BALL_R = 17.5
STICK_BALL_CENTER_H = STICK_WASHER_H + STICK_SHAFT_EXPOSED_H + STICK_BALL_R  # 41.0 mm (top = 58.5 mm)

SPEAKERS_X = (-79.9, 78.3)
SPEAKER_BACK = 90.5
SPEAKER_RING_R = 61.0
SPEAKER_GRILLE_R = 47.0

DOCKS_X = (-199.0, 196.0)
DOCK_BACK = 100.6
DOCK_W = 80.0
DOCK_D = 106.0

# Side flipper buttons
SIDE_BTN_Y = -22.0           # Just forward of front upright rail
SIDE_BTN_Z = Z_SHELF_TOP - 76.0  # 802 mm (verified in side_console_grid.jpg)
SIDE_BTN_R = 16.5

# ==============================================================================
# 2. COLORS (gamma-compensated so Build123d renders clean, legible colors!)
# ==============================================================================
def srgb(r: float, g: float, b: float) -> Color:
    """Convert display sRGB [0..1] into Build123d linear Color."""
    return Color(r ** (1.0 / 2.2), g ** (1.0 / 2.2), b ** (1.0 / 2.2))


C_WHITE_LID   = srgb(0.92, 0.92, 0.90)
C_BLACK_BODY  = srgb(0.18, 0.19, 0.21)
C_BLACK_STEEL = srgb(0.28, 0.30, 0.33)
C_SILVER      = srgb(0.74, 0.77, 0.80)
C_CHROME      = srgb(0.88, 0.90, 0.93)
C_RED_BTN     = srgb(0.78, 0.16, 0.15)
C_TRACKBALL   = srgb(0.96, 0.96, 0.95)
C_PURPLE      = srgb(0.45, 0.32, 0.72)
C_GRILLE      = srgb(0.10, 0.11, 0.12)
C_ACRYLIC     = srgb(0.72, 0.85, 0.92)
C_SCREEN_DARK = srgb(0.08, 0.09, 0.11)
C_FOOT_PAD    = srgb(0.36, 0.36, 0.38)
C_WHEEL       = srgb(0.15, 0.15, 0.16)

# ==============================================================================
# 3. HELPER FUNCTIONS
# ==============================================================================
def deck_loc(x: float, s: float, h: float = 0.0) -> Plane:
    """Return a Plane flush on the sloped deck at (x, s) offset by h along normal."""
    y = -s * SLOPE_COS - h * SLOPE_SIN
    z = Z_SHELF_TOP - s * SLOPE_SIN + h * SLOPE_COS
    return Plane(origin=(x, y, z), x_dir=(1, 0, 0), z_dir=(0, -SLOPE_SIN, SLOPE_COS))


def shelf_loc(x: float, back: float, h: float = 0.0) -> Plane:
    """Return a Plane flush on the flat rear shelf at (x, back) offset by h up."""
    return Plane(origin=(x, back, Z_SHELF_TOP + h), x_dir=(1, 0, 0), z_dir=(0, 0, 1))


def upright_y_front(z: float) -> float:
    """World Y of the front outer face of the front upright (#11) at height Z."""
    return UPRIGHT_FRONT_Y_AT_SHELF + (z - Z_SHELF_TOP) * RAIL_TAN


def tag(shape, label: str, color: Color):
    shape.label = label
    shape.color = color
    return shape


# ==============================================================================
# 4. CONSOLE CONSTRUCTION (WHITE LID + LOWER BLACK TUB)
# ==============================================================================
def build_console_parts():
    solids = []

    notch_y0 = UPRIGHT_FRONT_Y_AT_SHELF - 8.0
    notch_y1 = UPRIGHT_FRONT_Y_AT_SHELF + UPRIGHT_TOTAL_DEPTH / RAIL_COS + 14.0

    # --- 4a. White Top Lid (Rear flat shelf + sloped front deck, single clean solid) ---
    with BuildPart() as shelf_bp:
        with BuildSketch(Plane.XY.offset(Z_SHELF_TOP)):
            Rectangle(CAB_W, SHELF_DEPTH, align=(Align.CENTER, Align.MIN))
        extrude(amount=-LID_THICK)
        rear_edges = [e for e in shelf_bp.edges().filter_by(Axis.Z) if e.center().Y > SHELF_DEPTH - 5.0]
        if rear_edges:
            fillet(rear_edges, radius=10.0)

    # Sloped deck lid (slightly extended rear edge fused cleanly then trimmed flat at Z_SHELF_TOP)
    deck_plane = deck_loc(0.0, 0.0, 0.0)
    with BuildPart() as deck_bp:
        with BuildSketch(deck_plane):
            pts = [
                (-CAB_HALF_W, 20.0),
                (CAB_HALF_W, 20.0),
                (CAB_HALF_W, -DECK_LEN_SIDE),
                (NOSE_HALF_W, -DECK_LEN_CENTER),
                (-NOSE_HALF_W, -DECK_LEN_CENTER),
                (-CAB_HALF_W, -DECK_LEN_SIDE),
            ]
            Polygon(*pts, align=None)
        extrude(amount=-LID_THICK)
        nz = Vector(0, -SLOPE_SIN, SLOPE_COS)
        corner_edges = [
            e for e in deck_bp.edges()
            if abs(e.tangent_at(0.5).dot(nz)) > 0.95 and e.center().Y < -50.0
        ]
        if corner_edges:
            fillet(corner_edges, radius=DECK_CORNER_R)

    white_lid = shelf_bp.part.fuse(deck_bp.part)

    # Trim anything sticking above Z_SHELF_TOP (keeps a razor-clean crease seam)
    white_lid = white_lid.cut(Pos(0, 0, Z_SHELF_TOP + 50.0) * Box(CAB_W + 60.0, 600.0, 100.0))

    # Cut left & right upright rail notches through shelf (generous clearance)
    for sign in (-1, 1):
        nx = sign * (RAIL_INNER_X - NOTCH_CLEARANCE + (RAIL_W + 6.0) / 2.0)
        white_lid = white_lid.cut(
            Pos(nx, (notch_y0 + notch_y1) / 2.0, Z_SHELF_TOP - LID_THICK / 2.0)
            * Box(RAIL_W + 6.0, notch_y1 - notch_y0, LID_THICK + 24.0)
        )

    # Cut dock pocket recesses & internal oval holes
    for dx in DOCKS_X:
        with BuildSketch(Plane.XY.offset(Z_SHELF_TOP)) as dock_sk:
            with Locations((dx, DOCK_BACK)):
                RectangleRounded(DOCK_W, DOCK_D, 12.0)
        white_lid = white_lid.cut(extrude(dock_sk.sketch, amount=-6.0))
        with BuildSketch(Plane.XY.offset(Z_SHELF_TOP - 6.0)) as hole_sk:
            with Locations((dx, DOCK_BACK)):
                RectangleRounded(34.0, 48.0, 16.0)
        white_lid = white_lid.cut(extrude(hole_sk.sketch, amount=-12.0))

    # Cut speaker opening recesses
    for sx in SPEAKERS_X:
        white_lid = white_lid.cut(Pos(sx, SPEAKER_BACK, Z_SHELF_TOP - 3.0) * Cylinder(SPEAKER_GRILLE_R, 14.0))

    # Left joystick cutout (stick removed in photos)
    if not INCLUDE_LEFT_STICK:
        with Locations(deck_loc(STICK_L_XS[0], STICK_L_XS[1], 1.0)):
            cutter = Cylinder(18.0, LID_THICK + 6.0, align=(Align.CENTER, Align.CENTER, Align.MAX))
        white_lid = white_lid.cut(cutter)

    # --- 4b. Lower Black Sculpted Tub (zero overlap with lid OR upright rails!) ---
    tub_front_w = CAB_W - 14.0               # 595.6 mm wide under sloped deck
    tub_rear_w = 2 * RAIL_INNER_X - 4.0      # 529.6 mm wide between twin upright rails

    y_nose = -DECK_LEN_CENTER * SLOPE_COS       # -199.1 mm
    y_side_edge = -DECK_LEN_SIDE * SLOPE_COS    # -152.1 mm
    z_nose_bot = Z_SHELF_TOP - DECK_LEN_CENTER * SLOPE_SIN - LID_THICK * SLOPE_COS  # ~782.8 mm

    yz_plane = Plane(origin=(0, 0, 0), x_dir=(0, 1, 0), z_dir=(1, 0, 0))
    # Rear face of front wide tub follows the front leaning upright face minus 1.5 mm clearance!
    y_tub_split_top = upright_y_front(Z_SHELF_TOP - LID_THICK) - 1.5
    y_tub_split_bot = upright_y_front(Z_BOT) - 1.5

    with BuildPart() as front_tub_bp:
        with BuildSketch(yz_plane):
            Polygon(
                (y_tub_split_top, Z_SHELF_TOP - LID_THICK),
                (0.0, Z_SHELF_TOP - LID_THICK),
                (y_nose + 4.0, z_nose_bot + 1.0),
                (y_nose + 10.0, Z_BOT + 36.0),
                (y_nose + 24.0, Z_BOT + 6.0),
                (y_nose + 38.0, Z_BOT),
                (y_tub_split_bot, Z_BOT),
                align=None,
            )
        extrude(amount=tub_front_w / 2.0, both=True)

        # Taper front outer corners smoothly along the exact deck wing angle!
        for sign in (-1, 1):
            wing_cutter_pts = [
                (sign * (NOSE_HALF_W - 6.0), y_nose - 25.0),
                (sign * (CAB_HALF_W + 40.0), y_nose - 25.0),
                (sign * (CAB_HALF_W + 40.0), y_side_edge + 6.0),
                (sign * (CAB_HALF_W - 8.0), y_side_edge + 6.0),
            ]
            with BuildSketch(Plane.XY.offset(Z_BOT - 10.0)):
                Polygon(*wing_cutter_pts, align=None)
            extrude(amount=CONSOLE_HEIGHT + 20.0, mode=Mode.SUBTRACT)

    # Rear black tub (fits neatly INSIDE the twin upright rails!)
    with BuildPart() as rear_tub_bp:
        with BuildSketch(yz_plane):
            Polygon(
                (y_tub_split_top - 4.0, Z_SHELF_TOP - LID_THICK),
                (SHELF_DEPTH - 2.0, Z_SHELF_TOP - LID_THICK),
                (SHELF_DEPTH - 34.0, Z_BOT + 36.0),
                (SHELF_DEPTH - 58.0, Z_BOT),
                (y_tub_split_bot - 4.0, Z_BOT),
                align=None,
            )
        extrude(amount=tub_rear_w / 2.0, both=True)

    black_tub = front_tub_bp.part.fuse(rear_tub_bp.part)

    # EXACTLY subtract white_lid from black_tub so they have ZERO overlap volume!
    black_tub = black_tub.cut(white_lid)

    # Also cut any microscopic contact against the underside dock holes & side deck wings
    # Add underside vent louver recesses (subtle visual detail from PXL_20261223_174949993.jpg)
    for vx in (-110.0, 110.0):
        with BuildSketch(Plane.XY.offset(Z_BOT)) as vent_sk:
            with Locations((vx, 45.0)):
                RectangleRounded(76.0, 48.0, 4.0)
        black_tub = black_tub.cut(extrude(vent_sk.sketch, amount=3.0))

    solids.append(tag(white_lid, "console_white_lid", C_WHITE_LID))
    solids.append(tag(black_tub, "console_black_tub", C_BLACK_BODY))

    # --- 4c. Purple Translucent Edge Trim Blocks & Touch-Panel Bezel ---
    if INCLUDE_PURPLE_TRIM:
        for side_idx, sign in enumerate((-1, 1)):
            trim_x = -272.0 if side_idx == 0 else 274.5
            trim_w = 50.0 if side_idx == 0 else 44.0
            with BuildPart() as pb:
                with BuildSketch(deck_loc(trim_x, 102.0, 0.0)):
                    RectangleRounded(trim_w, 132.0, 9.0)
                extrude(amount=5.5)
                if side_idx == 0:
                    # Cut clearance pocket for left joystick dust washer (R=20.5 + 0.5 mm)
                    with Locations(deck_loc(STICK_L_XS[0], STICK_L_XS[1], -1.0)):
                        Cylinder(STICK_WASHER_R + 0.5, 10.0, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
                else:
                    for (_, bx, bs) in [b for b in MAIN_BUTTONS if b[0] in ("R3", "R6")]:
                        with Locations(deck_loc(bx, bs, -1.0)):
                            Cylinder(BTN_BEZEL_R + 0.5, 10.0, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
            solids.append(tag(pb.part, f"purple_edge_trim_{'L' if sign < 0 else 'R'}", C_PURPLE))

        # Center touch-panel stadium bezel
        with BuildPart() as tb_bezel:
            with BuildSketch(deck_loc(0.0, 31.6, 0.0)):
                RectangleRounded(214.0, 36.0, 17.5)
            extrude(amount=4.5)
            for bx, bs in ((-87.8, 31.5), (88.2, 31.7)):
                with Locations(deck_loc(bx, bs, -0.5)):
                    Cylinder(BTN_BEZEL_R + 0.4, 7.0, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
            with BuildSketch(deck_loc(0.0, 31.6, 2.0)):
                RectangleRounded(132.0, 24.0, 5.0)
            extrude(amount=4.0, mode=Mode.SUBTRACT)
        solids.append(tag(tb_bezel.part, "purple_touch_bezel", C_PURPLE))

        # Dark glass touch strip inside bezel
        with BuildPart() as tstrip:
            with BuildSketch(deck_loc(0.0, 31.6, 2.0)):
                RectangleRounded(130.0, 22.0, 4.5)
            extrude(amount=2.2)
        solids.append(tag(tstrip.part, "touch_panel_strip", C_SCREEN_DARK))

    # --- 4d. Pressable Two-Piece Buttons (Fixed Bezel + Sliding Plunger Cap) ---
    for name, bx, bs in MAIN_BUTTONS:
        press = min(max(float(BUTTON_PRESS_MM.get(name, 0.0)), 0.0), BTN_STROKE_MAX)
        col = C_SCREEN_DARK if name in ("TL", "TR") else C_RED_BTN

        # Fixed outer bezel ring (flared rim with bore hole for plunger cap)
        with BuildPart() as bez_b:
            with Locations(deck_loc(bx, bs, 0.0)):
                Cylinder(BTN_BEZEL_R, BTN_BEZEL_H, align=(Align.CENTER, Align.CENTER, Align.MIN))
            # Soft bevel on outer top rim
            top_outer = [
                e for e in bez_b.edges()
                if e.center().Z > deck_loc(bx, bs, 2.0).origin.Z and e.radius > BTN_BEZEL_R - 0.5
            ] if False else []
            with Locations(deck_loc(bx, bs, -0.5)):
                Cylinder(BTN_BORE_R, BTN_BEZEL_H + 1.5, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
        solids.append(tag(bez_b.part, f"button_{name}_bezel", col))

        # Independent pressable plunger cap sliding cleanly inside bore (0.5 mm radial clearance)
        cap_total_h = BTN_BEZEL_H + BTN_CAP_PROUD - press
        with BuildPart() as cap_b:
            with Locations(deck_loc(bx, bs, 0.0)):
                Cylinder(BTN_CAP_R, cap_total_h, align=(Align.CENTER, Align.CENTER, Align.MIN))
            # Subtle chamfer on top rim of plunger cap for realistic feel
            cap_plane_top = deck_loc(bx, bs, cap_total_h).origin
            top_edges = [e for e in cap_b.edges() if (e.center() - cap_plane_top).length < BTN_CAP_R + 1.0 and e.length > 50.0]
            if top_edges:
                fillet(top_edges, radius=1.0)
        solids.append(tag(cap_b.part, f"button_{name}_cap", col))

    # Trackball bezel ring + white ball dome
    tx, ts = TRACKBALL_XY
    with BuildPart() as tb_ring:
        with Locations(deck_loc(tx, ts, 0.0)):
            Cylinder(TRACKBALL_RING_R, 3.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
            Cylinder(TRACKBALL_BALL_R - 0.5, 4.0, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
    solids.append(tag(tb_ring.part, "trackball_bezel", C_BLACK_BODY))

    with BuildPart() as tb_ball:
        with Locations(deck_loc(tx, ts, -11.0)):
            Sphere(TRACKBALL_BALL_R)
        with Locations(deck_loc(tx, ts, -40.0)):
            Box(80.0, 80.0, 80.0, mode=Mode.SUBTRACT)
    solids.append(tag(tb_ball.part, "trackball_ball", C_TRACKBALL))

    # 4 small chrome buttons around trackball (two-piece bezel + pressable plunger)
    for idx, (cx, cs) in enumerate(SMALL_BUTTONS):
        cname = f"C{idx+1}"
        cpress = min(max(float(BUTTON_PRESS_MM.get(cname, 0.0)), 0.0), 2.0)
        with BuildPart() as cbez:
            with Locations(deck_loc(cx, cs, 0.0)):
                Cylinder(8.2, 2.5, align=(Align.CENTER, Align.CENTER, Align.MIN))
            with Locations(deck_loc(cx, cs, -0.5)):
                Cylinder(6.2, 3.5, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
        solids.append(tag(cbez.part, f"chrome_button_{idx+1}_bezel", C_CHROME))
        with BuildPart() as ccap:
            with Locations(deck_loc(cx, cs, 0.0)):
                Cylinder(5.8, 5.0 - cpress, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(ccap.part, f"chrome_button_{idx+1}_cap", C_CHROME))

    # Joysticks (tape-measured 58.5 mm / 2.30 in total height!)
    stick_list = [("R", STICK_R_XS)]
    if INCLUDE_LEFT_STICK:
        stick_list.insert(0, ("L", STICK_L_XS))
    for side, (sx, ss) in stick_list:
        with BuildPart() as washer:
            with Locations(deck_loc(sx, ss, 0.0)):
                Cylinder(STICK_WASHER_R, STICK_WASHER_H, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(washer.part, f"joystick_washer_{side}", C_BLACK_BODY))
        with BuildPart() as shaft:
            with Locations(deck_loc(sx, ss, STICK_WASHER_H)):
                Cylinder(STICK_SHAFT_R, STICK_SHAFT_EXPOSED_H, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(shaft.part, f"joystick_shaft_{side}", C_CHROME))
        with BuildPart() as ball:
            with Locations(deck_loc(sx, ss, STICK_BALL_CENTER_H)):
                Sphere(STICK_BALL_R)
        solids.append(tag(ball.part, f"joystick_ball_{side}", C_RED_BTN))

    # --- 4e. Speakers & Rear Jack/Knob Plate ---
    for idx, sx in enumerate(SPEAKERS_X):
        lbl = "L" if idx == 0 else "R"
        with BuildPart() as sring:
            with Locations(shelf_loc(sx, SPEAKER_BACK, 0.0)):
                Cylinder(SPEAKER_RING_R, 3.5, align=(Align.CENTER, Align.CENTER, Align.MIN))
                Cylinder(SPEAKER_GRILLE_R, 5.0, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
        solids.append(tag(sring.part, f"speaker_ring_{lbl}", C_SILVER))

        with BuildPart() as sgrille:
            with Locations(shelf_loc(sx, SPEAKER_BACK, -3.0)):
                Cylinder(SPEAKER_GRILLE_R, 4.5, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(sgrille.part, f"speaker_grille_{lbl}", C_GRILLE))

    # Jack & knob plate (rear center of shelf: x=-64..+64, back=168..194)
    with BuildPart() as jplate:
        with BuildSketch(shelf_loc(0.0, 181.0, 0.0)):
            RectangleRounded(128.0, 26.0, 4.0)
        extrude(amount=2.0)
    solids.append(tag(jplate.part, "jack_plate", C_SILVER))
    for kx in (-12.0, 10.0):
        with BuildPart() as knob:
            with Locations(shelf_loc(kx, 181.0, 2.0)):
                Cylinder(5.0, 14.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(knob.part, f"knob_{int(kx)}", C_BLACK_BODY))
    for jx in (-46.0, -30.0, 28.0, 44.0):
        with BuildPart() as jack:
            with Locations(shelf_loc(jx, 181.0, 2.0)):
                Cylinder(4.0, 3.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(jack.part, f"jack_{int(jx)}", C_CHROME))

    # --- 4f. Side Flipper Buttons (two-piece bezel + pressable plunger cap) ---
    for sign, lbl in ((-1, "L"), (1, "R")):
        side_x = sign * (tub_front_w / 2.0)
        spress = min(max(float(BUTTON_PRESS_MM.get(f"S{lbl}", 0.0)), 0.0), 3.5)
        pl = Plane(origin=(side_x, SIDE_BTN_Y, SIDE_BTN_Z), x_dir=(0, 1, 0), z_dir=(sign, 0, 0))
        with BuildPart() as sbez:
            with Locations(pl):
                Cylinder(SIDE_BTN_R, 4.5, align=(Align.CENTER, Align.CENTER, Align.MIN))
            with Locations(Plane(origin=(side_x - sign * 0.5, SIDE_BTN_Y, SIDE_BTN_Z), x_dir=(0, 1, 0), z_dir=(sign, 0, 0))):
                Cylinder(BTN_BORE_R, 5.5, align=(Align.CENTER, Align.CENTER, Align.MIN), mode=Mode.SUBTRACT)
        solids.append(tag(sbez.part, f"side_flipper_{lbl}_bezel", C_TRACKBALL))
        with BuildPart() as scap:
            with Locations(pl):
                Cylinder(BTN_CAP_R, 8.5 - spress, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(scap.part, f"side_flipper_{lbl}_cap", C_TRACKBALL))

    # --- 4g. Front-Right Chrome Pinball Plunger (seated cleanly against outer tub wall) ---
    pl_x = 266.0
    pl_y = y_side_edge + 26.0   # ~-126 mm (inside boss, cut flush to outer angled wing)
    pl_boss_len = 60.0          # flange starts cleanly at ~-186 mm (zero overlap with wing wall)
    pl_z = Z_BOT + 22.0         # ~751 mm
    pl_pl = Plane(origin=(pl_x, pl_y, pl_z), x_dir=(1, 0, 0), z_dir=(0, -1, 0))
    with BuildPart() as pl_boss:
        with Locations(pl_pl):
            Cylinder(19.0, pl_boss_len, align=(Align.CENTER, Align.CENTER, Align.MIN))
    pl_boss_clean = pl_boss.part.cut(black_tub)
    solids.append(tag(pl_boss_clean, "plunger_boss", C_BLACK_BODY))
    with BuildPart() as pl_flange:
        fl_pl = Plane(origin=(pl_x, pl_y - pl_boss_len, pl_z), x_dir=(1, 0, 0), z_dir=(0, -1, 0))
        with Locations(fl_pl):
            Cylinder(23.0, 5.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
    solids.append(tag(pl_flange.part, "plunger_flange", C_CHROME))
    with BuildPart() as pl_rod:
        rd_pl = Plane(origin=(pl_x, pl_y - pl_boss_len - 5.0, pl_z), x_dir=(1, 0, 0), z_dir=(0, -1, 0))
        with Locations(rd_pl):
            Cylinder(5.0, 32.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
        for ci in range(4):
            cpl = Plane(origin=(pl_x, pl_y - pl_boss_len - 8.0 - ci * 6.5, pl_z), x_dir=(1, 0, 0), z_dir=(0, -1, 0))
            with Locations(cpl):
                Cylinder(11.5, 3.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
    solids.append(tag(pl_rod.part, "plunger_spring_shaft", C_SILVER))
    with BuildPart() as pl_knob:
        kb_pl = Plane(origin=(pl_x, pl_y - pl_boss_len - 37.0, pl_z), x_dir=(1, 0, 0), z_dir=(0, -1, 0))
        with Locations(kb_pl):
            Cylinder(22.0, 9.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
    solids.append(tag(pl_knob.part, "plunger_knob", C_CHROME))

    # --- 4h. Console-to-Stand Side Mounting Spacers (seats black tub flush onto uprights!) ---
    for sign, lbl in ((-1, "L"), (1, "R")):
        # Bridge 2.0 mm gap between tub_rear_w/2 (264.8) and RAIL_INNER_X (266.8)
        mz = Z_SHELF_TOP - 80.0
        my = upright_y_front(mz) + 40.0
        with BuildPart() as mnt:
            with Locations((sign * (RAIL_INNER_X - 1.0), my, mz)):
                Box(2.0, 50.0, 40.0)
        solids.append(tag(mnt.part, f"console_mount_spacer_{lbl}", C_BLACK_STEEL))

    # --- 4i. Speaker Ring Mounting Screws (4 per speaker) ---
    for idx, sx in enumerate(SPEAKERS_X):
        lbl = "L" if idx == 0 else "R"
        for ang in (0, 90, 180, 270):
            rad = math.radians(ang)
            scx = sx + 54.0 * math.cos(rad)
            scy = SPEAKER_BACK + 54.0 * math.sin(rad)
            with BuildPart() as scr:
                with Locations(shelf_loc(scx, scy, 3.5)):
                    Cylinder(2.8, 1.4, align=(Align.CENTER, Align.CENTER, Align.MIN))
            solids.append(tag(scr.part, f"speaker_screw_{lbl}_{ang}", C_CHROME))

    return solids


# ==============================================================================
# 5. PEDESTAL STAND CONSTRUCTION (ZERO OVERLAPS)
# ==============================================================================
def build_stand_parts():
    solids = []
    yz_plane = Plane(origin=(0, 0, 0), x_dir=(0, 1, 0), z_dir=(1, 0, 0))

    for sign, lbl in ((-1, "L"), (1, "R")):
        x_mid = sign * (RAIL_INNER_X + RAIL_W / 2.0)  # ±285.8 mm
        x_base_mid = sign * BASE_MID_X                # ±284.8 mm

        # --- 5a. Horizontal Base Rail ---
        base_len = BASE_REAR_Y - BASE_FRONT_Y
        base_cy = (BASE_REAR_Y + BASE_FRONT_Y) / 2.0
        with BuildPart() as base_bp:
            with Locations((x_base_mid, base_cy, BASE_FOOT_H + BASE_RAIL_H / 2.0)):
                Box(BASE_RAIL_W, base_len, BASE_RAIL_H)
        solids.append(tag(base_bp.part, f"stand_base_rail_{lbl}", C_BLACK_STEEL))

        # --- 5b. Leveling Feet (Front & Rear, flush against inner face of base rail!) ---
        inner_rail_x = sign * (BASE_MID_X - BASE_RAIL_W / 2.0)
        for fy, flbl in ((BASE_FRONT_Y + 34.0, "F"), (BASE_REAR_Y - 56.0, "R")):
            tab_x = inner_rail_x - sign * 26.0
            with BuildPart() as tab_bp:
                with Locations((tab_x, fy, BASE_FOOT_H)):
                    Cylinder(26.0, 6.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
            solids.append(tag(tab_bp.part, f"stand_foot_tab_{lbl}_{flbl}", C_SILVER))
            with BuildPart() as foot_bp:
                with Locations((tab_x, fy, 0.0)):
                    Cylinder(23.0, BASE_FOOT_H, align=(Align.CENTER, Align.CENTER, Align.MIN))
            solids.append(tag(foot_bp.part, f"stand_foot_pad_{lbl}_{flbl}", C_FOOT_PAD))

        # --- 5c. Rear Transport Caster Wheel + Axle (connected cleanly to base rail!) ---
        rail_outer_face_x = sign * (BASE_MID_X + BASE_RAIL_W / 2.0)
        wy = BASE_REAR_Y - 2.0
        wz = BASE_FOOT_H + 14.0
        with BuildPart() as axle_bp:
            with Locations(Plane(origin=(rail_outer_face_x, wy, wz), x_dir=(0, 1, 0), z_dir=(sign, 0, 0))):
                Cylinder(6.0, 2.0, align=(Align.CENTER, Align.CENTER, Align.MIN))
        solids.append(tag(axle_bp.part, f"stand_wheel_axle_{lbl}", C_CHROME))
        wx = rail_outer_face_x + sign * 11.0
        with BuildPart() as wheel_bp:
            with Locations(Plane(origin=(wx, wy, wz), x_dir=(0, 1, 0), z_dir=(sign, 0, 0))):
                Cylinder(26.0, 18.0)
        solids.append(tag(wheel_bp.part, f"stand_wheel_{lbl}", C_WHEEL))

        # --- 5d. Swept Front Leg ---
        y_sp_f = upright_y_front(SPLICE_Z_BOT)
        with BuildPart() as front_leg_bp:
            with BuildSketch(yz_plane):
                Polygon(
                    (BASE_FRONT_Y + 6.0, BASE_FOOT_H + BASE_RAIL_H),
                    (BASE_FRONT_Y + 68.0, BASE_FOOT_H + BASE_RAIL_H),
                    (BASE_FRONT_Y + 68.0, 178.0),
                    (y_sp_f + 58.0, SPLICE_Z_BOT),
                    (y_sp_f, SPLICE_Z_BOT),
                    (BASE_FRONT_Y + 6.0, 195.0),
                    align=None,
                )
            extrude(amount=RAIL_W)
            front_leg = front_leg_bp.part.moved(Pos(x_mid - RAIL_W / 2.0, 0, 0))
        knee_edges = [e for e in front_leg.edges().filter_by(Axis.X) if 140.0 < e.center().Z < 225.0]
        if knee_edges:
            front_leg = fillet(knee_edges, radius=45.0)
        solids.append(tag(front_leg, f"stand_front_leg_{lbl}", C_BLACK_STEEL))

        # --- 5e. Angled Rear Brace Leg (with elbow bend below splice plate) ---
        y_sp_r = y_sp_f + UPRIGHT_TOTAL_DEPTH / RAIL_COS
        with BuildPart() as rear_brace_bp:
            with BuildSketch(yz_plane):
                Polygon(
                    (BASE_REAR_Y - 12.0, BASE_FOOT_H + BASE_RAIL_H),
                    (BASE_REAR_Y - 66.0, BASE_FOOT_H + BASE_RAIL_H),
                    (y_sp_r - 92.0, 355.0),
                    (y_sp_r - 48.0, SPLICE_Z_BOT),
                    (y_sp_r, SPLICE_Z_BOT),
                    (y_sp_r - 44.0, 345.0),
                    align=None,
                )
            extrude(amount=RAIL_W)
            rear_brace = rear_brace_bp.part.moved(Pos(x_mid - RAIL_W / 2.0, 0, 0))
        elbow_edges = [e for e in rear_brace.edges().filter_by(Axis.X) if 320.0 < e.center().Z < 380.0]
        if elbow_edges:
            rear_brace = fillet(elbow_edges, radius=38.0)
        solids.append(tag(rear_brace, f"stand_rear_brace_{lbl}", C_BLACK_STEEL))

        # --- 5f. Upper Twin Upright Rails (#11 front, #9 rear) — stop flush under top cap ---
        rail_bot_z = SPLICE_Z_BOT
        rail_top_z = STAND_TOP_Z - TOP_CAP_T
        y_f_bot = upright_y_front(rail_bot_z)
        y_f_top_cap_bot = upright_y_front(rail_top_z)
        y_f_top = upright_y_front(STAND_TOP_Z)
        dx_f = UPRIGHT_BAR_DEPTH / RAIL_COS
        dx_gap = UPRIGHT_GAP / RAIL_COS

        for (y_off, r_name) in ((0.0, "front_upright"), (dx_f + dx_gap, "rear_upright")):
            with BuildPart() as ur_bp:
                with BuildSketch(yz_plane):
                    Polygon(
                        (y_f_bot + y_off, rail_bot_z),
                        (y_f_bot + y_off + dx_f, rail_bot_z),
                        (y_f_top_cap_bot + y_off + dx_f, rail_top_z),
                        (y_f_top_cap_bot + y_off, rail_top_z),
                        align=None,
                    )
                extrude(amount=RAIL_W)
                ur = ur_bp.part.moved(Pos(x_mid - RAIL_W / 2.0, 0, 0))
            solids.append(tag(ur, f"stand_{r_name}_{lbl}", C_BLACK_STEEL))

        # Top cap plate resting cleanly on top of #9 and #11
        with BuildPart() as cap_bp:
            with BuildSketch(yz_plane):
                Polygon(
                    (y_f_top_cap_bot, rail_top_z),
                    (y_f_top_cap_bot + UPRIGHT_TOTAL_DEPTH / RAIL_COS, rail_top_z),
                    (y_f_top + UPRIGHT_TOTAL_DEPTH / RAIL_COS, STAND_TOP_Z),
                    (y_f_top, STAND_TOP_Z),
                    align=None,
                )
            extrude(amount=RAIL_W)
            cap = cap_bp.part.moved(Pos(x_mid - RAIL_W / 2.0, 0, 0))
        solids.append(tag(cap, f"stand_top_cap_{lbl}", C_BLACK_STEEL))

        # --- 5g. Splice Plate (#13) wrapping outer face of leg joint + 4 hex/carriage bolts ---
        sp_y_bot = upright_y_front(SPLICE_Z_BOT)
        sp_y_top = upright_y_front(SPLICE_Z_TOP)
        with BuildPart() as sp_bp:
            with BuildSketch(yz_plane):
                Polygon(
                    (sp_y_bot - 4.0, SPLICE_Z_BOT),
                    (sp_y_bot + UPRIGHT_TOTAL_DEPTH / RAIL_COS + 4.0, SPLICE_Z_BOT),
                    (sp_y_top + UPRIGHT_TOTAL_DEPTH / RAIL_COS + 4.0, SPLICE_Z_TOP),
                    (sp_y_top - 4.0, SPLICE_Z_TOP),
                    align=None,
                )
            extrude(amount=SPLICE_PLATE_T)
            sp = sp_bp.part.moved(Pos(sign * RAIL_OUTER_X - (SPLICE_PLATE_T if sign < 0 else 0.0), 0, 0))
        solids.append(tag(sp, f"stand_splice_plate_{lbl}", C_BLACK_STEEL))

        sp_outer_x = sign * (RAIL_OUTER_X + SPLICE_PLATE_T)
        for zi, bz in enumerate((SPLICE_Z_BOT + 32.0, SPLICE_Z_TOP - 32.0)):
            yf = upright_y_front(bz)
            for yi, by in enumerate((
                yf + (UPRIGHT_BAR_DEPTH * 0.5) / RAIL_COS,
                yf + (UPRIGHT_BAR_DEPTH * 1.5 + UPRIGHT_GAP) / RAIL_COS,
            )):
                bpl = Plane(origin=(sp_outer_x, by, bz), x_dir=(0, 1, 0), z_dir=(sign, 0, 0))
                with BuildPart() as bolt_bp:
                    with Locations(bpl):
                        Cylinder(5.5, 3.8, align=(Align.CENTER, Align.CENTER, Align.MIN))
                solids.append(tag(bolt_bp.part, f"stand_splice_bolt_{lbl}_{zi}_{yi}", C_CHROME))

    # --- 5h. Bottom Crossbar connecting Left & Right Base Rails ---
    cross_span = 2 * (BASE_MID_X - BASE_RAIL_W / 2.0)
    with BuildPart() as cb_bp:
        with Locations((0.0, BASE_REAR_Y - 125.0, BASE_FOOT_H + BASE_RAIL_H / 2.0)):
            Box(cross_span, 50.0, BASE_RAIL_H)
    solids.append(tag(cb_bp.part, "stand_bottom_crossbar", C_BLACK_STEEL))

    # --- 5i. Clear Acrylic "X-Arcade" Front Panel & Clamping Bars (clears console!) ---
    inner_span = 2 * RAIL_INNER_X
    y_pan_bot = upright_y_front(PANEL_Z_BOT) + 22.0
    y_pan_top = upright_y_front(PANEL_Z_TOP) + 22.0
    with BuildPart() as pan_bp:
        with BuildSketch(yz_plane):
            Polygon(
                (y_pan_bot, PANEL_Z_BOT),
                (y_pan_bot + PANEL_T, PANEL_Z_BOT),
                (y_pan_top + PANEL_T, PANEL_Z_TOP),
                (y_pan_top, PANEL_Z_TOP),
                align=None,
            )
        extrude(amount=inner_span / 2.0, both=True)
    solids.append(tag(pan_bp.part, "stand_acrylic_panel", C_ACRYLIC))

    for pz, plbl in ((PANEL_Z_BOT - PANEL_FRAME_H / 2.0, "bot"), (PANEL_Z_TOP + PANEL_FRAME_H / 2.0, "top")):
        yp0 = upright_y_front(pz - PANEL_FRAME_H / 2.0) + 18.0
        yp1 = upright_y_front(pz + PANEL_FRAME_H / 2.0) + 18.0
        with BuildPart() as bar_bp:
            with BuildSketch(yz_plane):
                Polygon(
                    (yp0, pz - PANEL_FRAME_H / 2.0),
                    (yp0 + PANEL_FRAME_T, pz - PANEL_FRAME_H / 2.0),
                    (yp1 + PANEL_FRAME_T, pz + PANEL_FRAME_H / 2.0),
                    (yp1, pz + PANEL_FRAME_H / 2.0),
                    align=None,
                )
            extrude(amount=inner_span / 2.0, both=True)
        solids.append(tag(bar_bp.part, f"stand_panel_bar_{plbl}", C_BLACK_STEEL))
        # Subtle chrome mounting bolts on the front face of each clamping bar (flush outward normal)
        ny_f = -RAIL_COS
        nz_f = math.sin(RAIL_LEAN_RAD)
        by_mid = 0.5 * (yp0 + yp1)
        for bi, bx in enumerate((-inner_span * 0.42, inner_span * 0.42)):
            bpl = Plane(origin=(bx, by_mid, pz), x_dir=(1, 0, 0), z_dir=(0, ny_f, nz_f))
            with BuildPart() as pbolt_bp:
                with Locations(bpl):
                    Cylinder(4.0, 2.5, align=(Align.CENTER, Align.CENTER, Align.MIN))
            solids.append(tag(pbolt_bp.part, f"stand_panel_bolt_{plbl}_{bi}", C_CHROME))

    return solids


# ==============================================================================
# 6. ASSEMBLE
# ==============================================================================
all_solids = build_stand_parts() + build_console_parts()
part = Compound(label="X_Arcade_Arcade2TV_XR", children=all_solids)
result = part
