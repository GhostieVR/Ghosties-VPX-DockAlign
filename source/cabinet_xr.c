#define WIN32_LEAN_AND_MEAN
#define COBJMACROS
#define XR_USE_GRAPHICS_API_D3D11

#include <windows.h>
#include <d3d11_1.h>
#include <dxgi.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>
#include <openxr/openxr_platform.h>

#include "cabinet_xr.h"
#include "cabinet_shaders.h"
#include "cabinet_mesh.h"

static const GUID kIID_ID3D11Device1 = {0xa04bfb29, 0x08ef, 0x43d6, {0xa4, 0x9c, 0xa9, 0xbd, 0xbd, 0xcb, 0xe6, 0x86}};
static const GUID kIID_ID3D11DeviceContext1 = {0xbb2c6faa, 0xb5fb, 0x4082, {0x8e, 0x6b, 0x38, 0x8b, 0x8c, 0xfa, 0x90, 0xe1}};
static const GUID kIID_ID3D11Device = {0xdb6f6ddb, 0xac77, 0x4e88, {0x82, 0x53, 0x81, 0x9d, 0xf9, 0xbb, 0xf1, 0x40}};

// Calibrated Arcade2TV-XR dimensions (24.0" wide = 609.6 mm):
// - Flat rear shelf (225 mm deep), holding speakers and Quest controller docks.
// - Sloped front control deck (20.0 deg downward slope toward player, ~202 mm
//   projected depth at center nose, angled back at the outer front corners).
// Top-view positions (outline, deck controls, speakers, dock pockets) were measured
// from overhead photos on 23 Dec 2026, to about 1-2 mm. Heights, the slope angle,
// the side walls and the dock offsets below were not, and are as calibrated before.
// Coordinate origin for local model points is dock midpoint M = (0, 0, 0):
// +X = player's right, +U = gravity up, +F = forward toward screen / rear edge.
#define CAB_HALF_W         0.3048f
#define CAB_BODY_HALF_W    0.2900f  // lower housing inset ~1.5 cm under overhanging top deck
#define CAB_SHELF_Y       -0.0115f  // rear shelf top sits ~11.5 mm below Quest grip midpoint
#define CAB_CREASE_Z      -0.0890f
#define CAB_REAR_Z         0.1360f  // crease + 225 mm measured shelf depth
#define CAB_SLOPE_COS      0.92718f // cos(22.0 deg) — measured from side_console_grid.jpg
#define CAB_SLOPE_SIN      0.37461f // sin(22.0 deg)
#define CAB_SLOPE_LEN      0.2147f  // center nose length along slope (measured)
#define CAB_SLOPE_SIDE     0.1640f  // outer side length along slope (measured)
#define CAB_BODY_BOT_Y    -0.1605f
#define CAB_BASE_FWD_M    -0.0015f  // +axisF is away from the player. Was +0.0185 for the old, longer deck;
                                    // moved 20 mm toward the player from a passthrough fit check, 23 Dec 2026.
// Three VPX height clicks (1 cm each) above the dock midpoint. Display only:
// the same lift applies on opening, aligning and returning, and never accumulates.
#define CAB_BASE_UP_M      0.0300f

#define MAX_SWAPCHAIN_IMAGES 8
#define MAX_OVERLAY_VERTS    65536


#define CTRL_COUNT           22
#define ATLAS_COLS           4
#define ATLAS_ROWS           6
#define ATLAS_SLOT_W         256
#define ATLAS_SLOT_H         84
#define ATLAS_TEX_W          (ATLAS_COLS * ATLAS_SLOT_W)
#define ATLAS_TEX_H          (ATLAS_ROWS * ATLAS_SLOT_H)

typedef struct {
    float x, y, z;
    float u, v;
    float r, g, b, a;
} OverlayVertex;

typedef struct {
    float m[4][4];
} Mat4;

typedef enum {
    KIND_TOP_BUTTON = 0,
    KIND_SIDE_LEFT  = 1,
    KIND_SIDE_RIGHT = 2,
    KIND_STICK_LEFT = 3,
    KIND_STICK_RIGHT= 4,
} ControlKind;

typedef struct {
    const char *id;
    const wchar_t *code;
    const wchar_t *defaultLabel;
    ControlKind kind;
    float x;
    float sOrZ;     // slope distance from crease for top controls; world Z for side buttons
    float ySide;    // world Y for side buttons
    float labelLift;
    float labelXOff;
    float labelZOff;
} ControlDef;

static const ControlDef kControls[CTRL_COUNT] = {
    // Side flippers (mounted on upper side tub wall matching Build123d mesh)
    {"lf",     L"SL",  L"", KIND_SIDE_LEFT,  -0.2978f, -0.1110f, -0.0875f, 0.080f, -0.058f,  0.000f},
    {"rf",     L"SR",  L"", KIND_SIDE_RIGHT,  0.2978f, -0.1110f, -0.0875f, 0.080f,  0.058f,  0.000f},
    // Top purple menu/start buttons
    {"coin",   L"TL",  L"", KIND_TOP_BUTTON,  -0.088f, 0.0315f,  0.0f,   0.036f,  0.000f,  0.000f},
    {"start",  L"TR",  L"", KIND_TOP_BUTTON,   0.088f, 0.0315f,  0.0f,   0.044f,  0.000f,  0.000f},
    // Left bank (straight rows 40 mm apart, columns 40 mm apart; measured)
    {"l11",    L"L1",  L"", KIND_TOP_BUTTON, -0.1730f, 0.0810f,  0.0f,   0.062f, -0.012f,  0.014f},
    {"l12",    L"L2",  L"", KIND_TOP_BUTTON, -0.1330f, 0.0810f,  0.0f,   0.030f,  0.000f,  0.010f},
    {"l13",    L"L3",  L"", KIND_TOP_BUTTON, -0.0930f, 0.0800f,  0.0f,   0.062f,  0.012f,  0.014f},
    {"l21",    L"L4",  L"", KIND_TOP_BUTTON, -0.1730f, 0.1200f,  0.0f,   0.030f, -0.008f,  0.000f},
    {"l22",    L"L5",  L"", KIND_TOP_BUTTON, -0.1330f, 0.1200f,  0.0f,   0.050f, -0.024f,  0.000f},
    {"l23",    L"L6",  L"", KIND_TOP_BUTTON, -0.0930f, 0.1200f,  0.0f,   0.046f,  0.035f,  0.000f},
    {"l31",    L"L7",  L"", KIND_TOP_BUTTON, -0.1935f, 0.1600f,  0.0f,   0.030f, -0.010f, -0.010f},
    {"l32",    L"L8",  L"", KIND_TOP_BUTTON, -0.1535f, 0.1600f,  0.0f,   0.048f,  0.008f, -0.012f},
    // Right bank (same pattern as the left; R3/R6 sit inside right purple bezel)
    {"r11",    L"R1",  L"", KIND_TOP_BUTTON,  0.1915f, 0.0805f,  0.0f,   0.064f, -0.010f,  0.014f},
    {"r12",    L"R2",  L"", KIND_TOP_BUTTON,  0.2310f, 0.0810f,  0.0f,   0.048f,  0.000f,  0.014f},
    {"r13",    L"R3",  L"", KIND_TOP_BUTTON,  0.2700f, 0.0800f,  0.0f,   0.030f,  0.010f,  0.010f},
    {"r21",    L"R4",  L"", KIND_TOP_BUTTON,  0.1915f, 0.1200f,  0.0f,   0.030f, -0.006f,  0.000f},
    {"r22",    L"R5",  L"", KIND_TOP_BUTTON,  0.2310f, 0.1205f,  0.0f,   0.030f,  0.000f,  0.000f},
    {"r23",    L"R6",  L"", KIND_TOP_BUTTON,  0.2700f, 0.1200f,  0.0f,   0.030f,  0.010f,  0.000f},
    {"r31",    L"R7",  L"", KIND_TOP_BUTTON,  0.1720f, 0.1595f,  0.0f,   0.030f, -0.006f, -0.012f},
    {"r32",    L"R8",  L"", KIND_TOP_BUTTON,  0.2115f, 0.1600f,  0.0f,   0.030f,  0.008f, -0.012f},
    // Right stick left/right navigation actions
    {"stickL", L"\x2190", L"", KIND_STICK_LEFT,   0.120f, 0.098f, 0.0f, 0.088f, -0.042f, -0.012f},
    {"stickR", L"\x2192", L"", KIND_STICK_RIGHT,   0.120f, 0.098f, 0.0f, 0.068f,  0.025f, -0.026f},
};

// Optional live XInput polling (Purple mode) for analog 2-axis stick tilt & fallback button press
// animation. Dynamically loaded — zero extra link deps! DOCKALIGN_KEYS travel[i] still takes priority.
typedef struct {
    WORD  wButtons;
    BYTE  bLeftTrigger;
    BYTE  bRightTrigger;
    SHORT sThumbLX;
    SHORT sThumbLY;
    SHORT sThumbRX;
    SHORT sThumbRY;
} CabXInputGamepad;
typedef struct {
    DWORD dwPacketNumber;
    CabXInputGamepad Gamepad;
} CabXInputState;
typedef DWORD (WINAPI *PFN_CabXInputGetState)(DWORD dwUserIndex, CabXInputState *pState);

#define CAB_XI_DPAD_UP        0x0001
#define CAB_XI_DPAD_DOWN      0x0002
#define CAB_XI_DPAD_LEFT      0x0004
#define CAB_XI_DPAD_RIGHT     0x0008
#define CAB_XI_START          0x0010
#define CAB_XI_BACK           0x0020
#define CAB_XI_LEFT_THUMB     0x0040
#define CAB_XI_RIGHT_THUMB    0x0080
#define CAB_XI_LEFT_SHOULDER  0x0100
#define CAB_XI_RIGHT_SHOULDER 0x0200
#define CAB_XI_GUIDE          0x0400
#define CAB_XI_A              0x1000
#define CAB_XI_B              0x2000
#define CAB_XI_X              0x4000
#define CAB_XI_Y              0x8000

static bool g_meshDirty = true;
static HMODULE g_xinputLib = NULL;
static PFN_CabXInputGetState g_xinputGetState = NULL;
static bool g_xinputInitTried = false;
static float g_xiBtn[CTRL_COUNT];
// True while the plugin reports presses through DOCKALIGN_KEYS. It reads the
// saved profile on the one identified cabinet port, so the fixed XInput map
// across every pad is used for buttons only when the plugin reports nothing.
static bool g_keysLive = false;
static float g_xiStick[2][2]; // [0=L, 1=R][0=X, 1=Y] in [-1..+1]

static float srgbToLinearCab(float c) {
    if (c <= 0.0f) return 0.0f;
    if (c >= 1.0f) return 1.0f;
    return powf(c, 2.2f);
}

static float normThumbCab(SHORT raw) {
    const float dead = 4800.0f;
    float v = (float)raw;
    if (fabsf(v) <= dead) return 0.0f;
    float mag = (fabsf(v) - dead) / (32767.0f - dead);
    if (mag > 1.0f) mag = 1.0f;
    return (v > 0.0f) ? mag : -mag;
}

static void pollCabinetXInput(void) {
    if (!g_xinputInitTried) {
        g_xinputInitTried = true;
        const wchar_t *dlls[3] = {L"xinput1_4.dll", L"xinput1_3.dll", L"xinput9_1_0.dll"};
        for (int i = 0; i < 3; i++) {
            g_xinputLib = LoadLibraryW(dlls[i]);
            if (g_xinputLib) {
                g_xinputGetState = (PFN_CabXInputGetState)GetProcAddress(g_xinputLib, (LPCSTR)100);
                if (!g_xinputGetState)
                    g_xinputGetState = (PFN_CabXInputGetState)GetProcAddress(g_xinputLib, "XInputGetState");
                if (g_xinputGetState) break;
                FreeLibrary(g_xinputLib);
                g_xinputLib = NULL;
            }
        }
    }
    if (!g_xinputGetState) return;
    float nb[CTRL_COUNT] = {0};
    float ns[2][2] = {{0}};
    bool any = false;
    for (DWORD slot = 0; slot < 4; slot++) {
        CabXInputState st = {0};
        if (g_xinputGetState(slot, &st) != ERROR_SUCCESS) continue;
        any = true;
        WORD b = st.Gamepad.wButtons;
        if (b & CAB_XI_LEFT_SHOULDER)  { nb[0] = 1.f; nb[6] = 1.f; }
        if (b & CAB_XI_RIGHT_SHOULDER) { nb[1] = 1.f; nb[9] = 1.f; }
        if (b & CAB_XI_GUIDE)          { nb[2] = 1.f; }
        if (b & CAB_XI_START)          { nb[3] = 1.f; }
        if (b & CAB_XI_X)              { nb[4] = 1.f; }
        if (b & CAB_XI_Y)              { nb[5] = 1.f; }
        if (b & CAB_XI_A)              { nb[7] = 1.f; nb[15] = 1.f; }
        if (b & CAB_XI_B)              { nb[8] = 1.f; }
        float lt = (st.Gamepad.bLeftTrigger > 20) ? (float)st.Gamepad.bLeftTrigger / 255.f : 0.f;
        float rt = (st.Gamepad.bRightTrigger > 20) ? (float)st.Gamepad.bRightTrigger / 255.f : 0.f;
        if (lt > nb[10]) nb[10] = lt;
        if (rt > nb[11]) nb[11] = rt;
        if (b & CAB_XI_BACK)           { nb[12] = 1.f; }
        // D-pad as in Hardware.cs PurpleLayout: R2 up, R5 down, R7 left, R8 right.
        if (b & CAB_XI_DPAD_UP)        { nb[13] = 1.f; }
        if (b & CAB_XI_LEFT_THUMB)     { nb[14] = 1.f; }
        if (b & CAB_XI_DPAD_DOWN)      { nb[16] = 1.f; }
        if (b & CAB_XI_RIGHT_THUMB)    { nb[17] = 1.f; }
        if (b & CAB_XI_DPAD_LEFT)      { nb[18] = 1.f; }
        if (b & CAB_XI_DPAD_RIGHT)     { nb[19] = 1.f; }
        float lx = normThumbCab(st.Gamepad.sThumbLX), ly = normThumbCab(st.Gamepad.sThumbLY);
        float rx = normThumbCab(st.Gamepad.sThumbRX), ry = normThumbCab(st.Gamepad.sThumbRY);
        if (fabsf(lx) > fabsf(ns[0][0])) ns[0][0] = lx;
        if (fabsf(ly) > fabsf(ns[0][1])) ns[0][1] = ly;
        if (fabsf(rx) > fabsf(ns[1][0])) ns[1][0] = rx;
        if (fabsf(ry) > fabsf(ns[1][1])) ns[1][1] = ry;
    }
    if (!any) return;
    bool ch = false;
    for (int i = 0; i < CTRL_COUNT; i++) {
        if (fabsf(nb[i] - g_xiBtn[i]) > 0.02f) { g_xiBtn[i] = nb[i]; ch = true; }
    }
    for (int s = 0; s < 2; s++) {
        for (int a = 0; a < 2; a++) {
            if (fabsf(ns[s][a] - g_xiStick[s][a]) > 0.02f) { g_xiStick[s][a] = ns[s][a]; ch = true; }
        }
    }
    if (ch) g_meshDirty = true;
}

static void emitCadMeshVert(OverlayVertex *dst, XrVector3f o, XrVector3f tx, XrVector3f tu, XrVector3f tf,
                            float lx, float ly, float lz, float nx, float ny, float nz,
                            float sr, float sg, float sb, float spec, float press, float alpha) {
    const float l1x = 0.376f, l1y = 0.812f, l1z = -0.447f;
    const float l2x = -0.577f, l2y = 0.641f, l2z = 0.506f;
    // Typical VR view vector from control deck up toward the player's eyes
    const float vx = 0.0f, vy = 0.722f, vz = -0.692f;

    float nd1 = fabsf(nx * l1x + ny * l1y + nz * l1z);
    float nd2 = fabsf(nx * l2x + ny * l2y + nz * l2z);
    float shade = 0.30f + 0.58f * nd1 + 0.20f * nd2;
    if (shade > 1.12f) shade = 1.12f;

    // Subtle Blinn-Phong micro-glint oriented toward viewer so winding direction never drops highlights
    float glint = 0.0f;
    if (spec > 0.01f) {
        float onx = nx, ony = ny, onz = nz;
        if (onx * vx + ony * vy + onz * vz < 0.0f) { onx = -onx; ony = -ony; onz = -onz; }
        float h1x = l1x + vx, h1y = l1y + vy, h1z = l1z + vz;
        float h1l = sqrtf(h1x * h1x + h1y * h1y + h1z * h1z);
        if (h1l > 1e-5f) {
            float nh1 = (onx * h1x + ony * h1y + onz * h1z) / h1l;
            if (nh1 > 0.0f) glint += 0.42f * spec * powf(nh1, spec >= 0.70f ? 28.0f : 14.0f);
        }
        float h2x = l2x + vx, h2y = l2y + vy, h2z = l2z + vz;
        float h2l = sqrtf(h2x * h2x + h2y * h2y + h2z * h2z);
        if (h2l > 1e-5f) {
            float nh2 = (onx * h2x + ony * h2y + onz * h2z) / h2l;
            if (nh2 > 0.0f) glint += 0.14f * spec * powf(nh2, spec >= 0.70f ? 22.0f : 10.0f);
        }
    }

    float r = srgbToLinearCab(sr), g = srgbToLinearCab(sg), b = srgbToLinearCab(sb);
    // Match DockAlign's warm amber highlight on pressed buttons!
    if (press > 0.0f) {
        r += press * (1.00f - r);
        g += press * (0.48f - g);
        b += press * (0.04f - b);
    }
    r = r * shade + glint;
    g = g * shade + glint;
    b = b * shade + glint;
    if (r > 1.0f) r = 1.0f;
    if (g > 1.0f) g = 1.0f;
    if (b > 1.0f) b = 1.0f;
    if (alpha < 0.0f) alpha = 0.0f;
    if (alpha > 1.0f) alpha = 1.0f;

    dst->x = o.x + tx.x * lx + tu.x * ly + tf.x * lz;
    dst->y = o.y + tx.y * lx + tu.y * ly + tf.y * lz;
    dst->z = o.z + tx.z * lx + tu.z * ly + tf.z * lz;
    dst->u = 0.0f; dst->v = 0.0f;
    dst->r = r; dst->g = g; dst->b = b; dst->a = alpha;
}

static const char *const kDefaultPurpleSignals[CTRL_COUNT] = {
    "4", "5", "10", "7",
    "2", "3", "4", "0", "1", "5", "514;o;0.500000", "517;o;0.500000",
    "6", "258", "8", "0", "259", "9", "256", "257",
    "515;x;-0.500000", "515;o;0.500000"
};

static HANDLE g_iniWatch = INVALID_HANDLE_VALUE;
static wchar_t g_iniWatchDir[32768];

static wchar_t g_profilePath[32768];
static wchar_t g_logPath[32768];
static CabinetSettings g_settings;
static CabinetAnchor g_anchor;
static float panelHeightOffset;
static void resetPanelHeight(void){
    panelHeightOffset=0;
    SetEnvironmentVariableA("DOCKALIGN_REBASE_HEIGHT","1");
    SetEnvironmentVariableA("DOCKALIGN_PANEL_DY",NULL);
}

// Per-control resolved label text (from settings/wheel-labels.txt or defaults).
static wchar_t g_ctrlLabels[CTRL_COUNT][64];
static uint32_t g_labelVersion = 1;
static uint32_t g_atlasVersion = 0;

// Cached geometry state (only rebuilt when anchor/settings/labels change).
static OverlayVertex g_cachedVerts[MAX_OVERLAY_VERTS];
static uint32_t g_cachedTotal = 0;
static uint32_t g_cachedOpaque = 0;
static uint32_t g_cachedTrans = 0;
static uint32_t g_cachedAtlasOff = 0;
static uint32_t g_cachedAtlasCount = 0;

// OpenXR view state captured in onViews().
static XrSpace g_viewSpace = XR_NULL_HANDLE;
static XrTime g_viewTime = 0;
static uint32_t g_viewCount = 0;
static XrView g_views[2];
static bool g_viewsValid = false;

// OpenXR + D3D11 session state.
static XrInstance g_instance = XR_NULL_HANDLE;
static XrSystemId g_systemId = XR_NULL_SYSTEM_ID;
static XrSession g_session = XR_NULL_HANDLE;
static PFN_xrGetInstanceProcAddr g_nextProc = NULL;
static ID3D11Device *g_sessionD3d = NULL;
static bool g_genericCabinet = false;
// Fit check: settings\cabinet-see-through.txt containing 1 drops the deck,
// body and bezels and draws each control as an outline, so the real cabinet
// shows through in passthrough.
static bool g_seeThrough = false;
static bool g_sessionInitTried = false;
static uint32_t g_maxLayerCount = 0;
static uint32_t g_eyeWidth = 0;
static uint32_t g_eyeHeight = 0;
static int64_t g_colorFormat = 0;
static XrSwapchain g_swapchain = XR_NULL_HANDLE;
static bool imagePending;
static uint32_t pendingImage;
static uint32_t g_imageCount = 0;
static XrSwapchainImageD3D11KHR g_images[MAX_SWAPCHAIN_IMAGES];
static ID3D11RenderTargetView *g_rtvs[MAX_SWAPCHAIN_IMAGES][2];

static ID3D11Device *g_device = NULL;
static ID3D11Device1 *g_device1 = NULL;
static ID3D11DeviceContext *g_context = NULL;
static ID3D11DeviceContext1 *g_context1 = NULL;
static ID3DDeviceContextState *g_contextState = NULL;

static ID3D11Texture2D *g_depthTex = NULL;
static ID3D11DepthStencilView *g_dsv = NULL;
static ID3D11VertexShader *g_vs = NULL;
static ID3D11PixelShader *g_psColor = NULL;
static ID3D11PixelShader *g_psTex = NULL;
static ID3D11InputLayout *g_layout = NULL;
static ID3D11Buffer *g_vb = NULL;
static ID3D11Buffer *g_cb = NULL;
static ID3D11RasterizerState *g_rs = NULL;
static ID3D11DepthStencilState *g_dssWrite = NULL;
static ID3D11DepthStencilState *g_dssNoWrite = NULL;
static ID3D11BlendState *g_blend = NULL;
static ID3D11BlendState *g_blendDepthOnly = NULL;
static ID3D11SamplerState *g_sampler = NULL;
static ID3D11Texture2D *g_atlasTex = NULL;
static ID3D11ShaderResourceView *g_atlasSrv = NULL;

static bool g_d3dReady = false;
static bool g_xrReady = false;
static bool g_loggedInit = false;


static PFN_xrAcquireSwapchainImage g_acquireImage = NULL;
static PFN_xrWaitSwapchainImage g_waitImage = NULL;
static PFN_xrReleaseSwapchainImage g_releaseImage = NULL;
static PFN_xrDestroySwapchain g_destroySwapchain = NULL;

static void cabLog(const char *msg) {
    if (!g_logPath[0]) return;
    FILE *f = _wfopen(g_logPath, L"a");
    if (f) {
        fprintf(f, "%s\n", msg);
        fclose(f);
    }
}

static void siblingFile(wchar_t *out, const wchar_t *base, const wchar_t *name) {
    const wchar_t *slash = wcsrchr(base, L'\\');
    const wchar_t *fwd = wcsrchr(base, L'/');
    if (fwd && (!slash || fwd > slash)) slash = fwd;
    out[0] = 0;
    if (!slash) return;
    size_t prefix = (size_t)(slash - base) + 1;
    if (prefix + wcslen(name) >= 32768) return;
    wmemcpy(out, base, prefix);
    wcscpy(out + prefix, name);
}

void cabinetXrSetLogPath(const wchar_t *logPath) {
    if (logPath && wcslen(logPath) < 32768) wcscpy(g_logPath, logPath);
    else g_logPath[0] = 0;
}

void cabinetXrConfigure(const wchar_t *profilePath, const char *logPathUtf8OrNull) {
    (void)logPathUtf8OrNull;
    if (profilePath && wcslen(profilePath) < 32768) wcscpy(g_profilePath, profilePath);
    else g_profilePath[0] = 0;
}

static char *trimSpan(char *s) {
    while (*s == ' ' || *s == '\t' || *s == '\r' || *s == '\n') s++;
    size_t len = strlen(s);
    while (len > 0 && (s[len - 1] == ' ' || s[len - 1] == '\t' || s[len - 1] == '\r' || s[len - 1] == '\n'))
        s[--len] = 0;
    return s;
}

static bool gameLabels,favoriteTable;
static float travel[CTRL_COUNT],plungerTravel;
static ULONGLONG lastTravel;
static const wchar_t *gameLabel(const char *action){
    static const struct {const char *action;const wchar_t *label;} names[]={
        {"LeftFlipper",L"L Flip"},{"RightFlipper",L"R Flip"},{"LeftMagna",L"L Magna"},{"RightMagna",L"R Magna"},
        {"Start",L"Start"},{"LaunchBall",L"Launch"},{"Credit1",L"Coin 1"},{"Credit2",L"Coin 2"},
        {"Credit3",L"Coin 3"},{"Credit4",L"Coin 4"},{"CoinDoor",L"Coin door"},{"Service2",L"ROM Vol -"},
        {"Service3",L"ROM Vol +"},{"VRUp",L"Height +"},{"VRDown",L"Height -"},{"VRCenter",L"VR View"},
        {"VRControllerCalibration",L"DockAlign"},{"InGameUI",L"Tweak"},{"ExitGame",L"Exit game"},
        {"VolumeUp",L"Volume +"},{"VolumeDown",L"Volume -"},{"ShowRules",L"Rules"},{"Pause",L"Pause"},
        {"ExtraBall",L"Extra ball"},{"Lockbar",L"Lockbar"},{"LeftNudge",L"Nudge L"},{"RightNudge",L"Nudge R"},
        {"CenterNudge",L"Nudge"},{"Tilt",L"Tilt"},{"SlamTilt",L"Slam tilt"},{"Reset",L"Reset"},
        {"PerfOverlay",L"Stats"},{"ToggleStereo",L"Stereo"},{"VRFront",L"VR front"},{"VRBack",L"VR back"}
    };
    for(size_t i=0;i<sizeof names/sizeof *names;i++)if(!_stricmp(action,names[i].action))return names[i].label;
    if(!_strnicmp(action,"UI",2) || strstr(action,"StagedFlipper") || strchr(action,'.'))return NULL;
    static wchar_t other[64];
    return MultiByteToWideChar(CP_UTF8,0,action,-1,other,64)>0?other:NULL;
}

static const wchar_t *wheelLabelForAction(const char *action) {
    if (!_stricmp(action, "LeftFlipper") || !_stricmp(action, "UILeft") || !_stricmp(action, "UIUp") || !_stricmp(action, "UIPrev")) return L"Prev";
    if (!_stricmp(action, "RightFlipper") || !_stricmp(action, "UIRight") || !_stricmp(action, "UIDown") || !_stricmp(action, "UINext")) return L"Next";
    if (!_stricmp(action, "LeftMagna")) return L"Letter -";
    if (!_stricmp(action, "RightMagna")) return L"Letter +";
    if (!_stricmp(action, "Start")) return L"Actions";
    if (!_stricmp(action, "LaunchBall")) return L"Play";
    if (!_stricmp(action, "InGameUI")) return L"Settings";
    if (!_stricmp(action, "ExitGame")) return L"Back / Quit";
    if (!_stricmp(action, "VRControllerCalibration")) return L"DockAlign";
    if (!_stricmp(action, "VRUp")) return L"Height +";
    if (!_stricmp(action, "VRDown")) return L"Height -";
    if (!_stricmp(action, "VRCenter")) return L"VR View";
    return NULL;
}

static bool extractCmdFlag(const wchar_t *flag, wchar_t *out, size_t cap) {
    const wchar_t *cmd = GetCommandLineW();
    if (!cmd) return false;
    size_t flen = wcslen(flag);
    for (const wchar_t *p = cmd; *p; p++) {
        if ((p == cmd || p[-1] == L' ' || p[-1] == L'\t') &&
            (*p == L'-' || *p == L'/') && !_wcsnicmp(p + 1, flag, flen) &&
            (p[1 + flen] == L' ' || p[1 + flen] == L'\t' || p[1 + flen] == L'=')) {
            const wchar_t *v = p + 1 + flen;
            while (*v == L' ' || *v == L'\t' || *v == L'=') v++;
            if (!*v) return false;
            bool quoted = (*v == L'"');
            if (quoted) v++;
            size_t i = 0;
            while (*v && i + 1 < cap && (quoted ? *v != L'"' : (*v != L' ' && *v != L'\t')))
                out[i++] = *v++;
            out[i] = 0;
            return i > 0;
        }
    }
    return false;
}

static bool resolveActiveIniPath(wchar_t *outIni, wchar_t *outDir) {
    outIni[0] = outDir[0] = 0;
    wchar_t buf[32768];
    if (extractCmdFlag(L"Ini", buf, 32768)) {
        if (GetFullPathNameW(buf, 32768, outIni, NULL) > 0) {
            wcscpy(outDir, outIni);
            wchar_t *sl = wcsrchr(outDir, L'\\');
            if (sl) *sl = 0; else outDir[0] = 0;
            return true;
        }
    }
    if (GetEnvironmentVariableW(L"DOCKALIGN_PREF_PATH", buf, 32768) > 0 &&
        wcslen(buf) + 16 < 32768) {
        wcscpy(outIni, buf);
        size_t l = wcslen(outIni);
        if (l > 0 && outIni[l - 1] != L'\\' && outIni[l - 1] != L'/') wcscat(outIni, L"\\");
        wcscpy(outDir, outIni);
        if (wcslen(outDir) > 1) outDir[wcslen(outDir) - 1] = 0;
        wcscat(outIni, L"VPinballX.ini");
        return true;
    }
    if (extractCmdFlag(L"PrefPath", buf, 32768) && wcslen(buf) + 16 < 32768) {
        if (GetFullPathNameW(buf, 32768, outIni, NULL) > 0) {
            size_t l = wcslen(outIni);
            if (l > 0 && outIni[l - 1] != L'\\' && outIni[l - 1] != L'/') wcscat(outIni, L"\\");
            wcscpy(outDir, outIni);
            if (wcslen(outDir) > 1) outDir[wcslen(outDir) - 1] = 0;
            wcscat(outIni, L"VPinballX.ini");
            return true;
        }
    }
    if (GetEnvironmentVariableW(L"DOCKALIGN_INPUT_INI", outIni, 32768) > 0) {
        wcscpy(outDir, outIni);
        wchar_t *sl = wcsrchr(outDir, L'\\');
        if (sl) *sl = 0; else outDir[0] = 0;
        return true;
    }
    return false;
}

static void updateIniWatcher(const wchar_t *dir) {
    if (!dir || !dir[0]) return;
    if (g_iniWatch != INVALID_HANDLE_VALUE && !_wcsicmp(g_iniWatchDir, dir)) return;
    if (g_iniWatch != INVALID_HANDLE_VALUE) {
        FindCloseChangeNotification(g_iniWatch);
        g_iniWatch = INVALID_HANDLE_VALUE;
    }
    if (g_xinputLib) {
        FreeLibrary(g_xinputLib);
        g_xinputLib = NULL;
    }
    g_xinputGetState = NULL;
    g_xinputInitTried = false;
    g_iniWatchDir[0] = 0;
    HANDLE h = FindFirstChangeNotificationW(dir, FALSE, FILE_NOTIFY_CHANGE_LAST_WRITE | FILE_NOTIFY_CHANGE_FILE_NAME);
    if (h != INVALID_HANDLE_VALUE) {
        g_iniWatch = h;
        wcsncpy(g_iniWatchDir, dir, 32767);
        g_iniWatchDir[32767] = 0;
    }
}

static bool findNewestFileMatching(const wchar_t *pattern, wchar_t *outName, size_t cap) {
    WIN32_FIND_DATAW fd;
    HANDLE h = FindFirstFileW(pattern, &fd);
    if (h == INVALID_HANDLE_VALUE) return false;
    FILETIME best = {0, 0};
    bool found = false;
    do {
        if (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) continue;
        if (!found || CompareFileTime(&fd.ftLastWriteTime, &best) > 0) {
            best = fd.ftLastWriteTime;
            wcsncpy(outName, fd.cFileName, cap - 1);
            outName[cap - 1] = 0;
            found = true;
        }
    } while (FindNextFileW(h, &fd));
    FindClose(h);
    return found;
}

static bool signalMatches(const char *ctrlSig, const char *iniSig) {
    if (!ctrlSig || !ctrlSig[0] || !iniSig || !iniSig[0]) return false;
    if (!_stricmp(ctrlSig, iniSig)) return true;
    // Axis tokens may format dead/threshold differently (e.g. "514;o;0.5" vs "514;o;0.500000").
    const char *c1 = strchr(ctrlSig, ';'), *i1 = strchr(iniSig, ';');
    if (c1 && i1) {
        const char *c2 = strchr(c1 + 1, ';'), *i2 = strchr(i1 + 1, ';');
        if (c2 && i2 && (c2 - ctrlSig) == (i2 - iniSig) &&
            !_strnicmp(ctrlSig, iniSig, (size_t)(c2 - ctrlSig + 1))) {
            return true;
        }
    }
    return false;
}

static void appendWheelLabel(wchar_t *dst, size_t cap, const wchar_t *add) {
    if (!add || !add[0]) return;
    if (wcsstr(dst, add)) return;
    if (!dst[0]) {
        wcsncpy(dst, add, cap - 1);
        dst[cap - 1] = 0;
    } else if (wcslen(dst) + 3 + wcslen(add) < cap) {
        wcscat(dst, L" / ");
        wcscat(dst, add);
    }
}

static bool resolveLabelsFromIni(void) {
    // Label resolution is serialized by the layer lock. Keep large buffers off the VPX render stack.
    static wchar_t iniPath[32768], iniDir[32768];
    if (!resolveActiveIniPath(iniPath, iniDir)) return false;
    updateIniWatcher(iniDir);

    FILE *f = _wfopen(iniPath, L"rb");
    if (!f) return false;

    // A .preset contains the plunger device, which can be a different port.
    // The XR signal filename identifies the actual button device.
    char devId[128] = {0};
    static wchar_t settings109[32768];
    wchar_t matchedName[MAX_PATH] = {0};
    siblingFile(settings109,g_profilePath,L"10.9\\arcade2tv-xr-purple-v1-*.inputs");
    if(findNewestFileMatching(settings109,matchedName,MAX_PATH)){
        const size_t prefix=wcslen(L"arcade2tv-xr-purple-v1-");
        size_t len=wcslen(matchedName);
        if(len>prefix+7){
            matchedName[len-7]=0;
            if(!WideCharToMultiByte(CP_UTF8,0,matchedName+prefix,-1,devId,sizeof devId,NULL,NULL))devId[0]=0;
        }
    }

    // Read [Input] section into memory for device discovery + mapping resolution.
    char line[4096];
    bool inInput = false, sawInput = false;
    char devLine[2048] = {0},pullMapping[256]={0};
    static char mapLines[160][4096];
    char mapActions[160][64];
    int mapCount = 0;
    while (fgets(line, sizeof line, f)) {
        char *s = trimSpan(line);
        if (!s[0] || s[0] == ';' || s[0] == '#') continue;
        if (s[0] == '[') {
            inInput = !_stricmp(s, "[Input]");
            if (inInput) sawInput = true;
            continue;
        }
        if (!inInput) continue;
        char *eq = strchr(s, '=');
        if (!eq) continue;
        *eq = 0;
        char *k = trimSpan(s);
        char *v = trimSpan(eq + 1);
        if (!_stricmp(k,"Mapping.Plunger0.Position") && strlen(v)<sizeof pullMapping && !strchr(v,'|'))
            strcpy(pullMapping,v);
        if (!_stricmp(k, "Devices")) {
            strncpy(devLine, v, sizeof devLine - 1);
        } else if (!_strnicmp(k, "Mapping.", 8) && mapCount < 160) {
            const char *act = k + 8;
            {
                strncpy(mapActions[mapCount], act, 63);
                mapActions[mapCount][63] = 0;
                strncpy(mapLines[mapCount], v, 4095);
                mapLines[mapCount][4095] = 0;
                mapCount++;
            }
        }
    }
    fclose(f);
    if (!sawInput) return false;

    if (!devId[0] && devLine[0]) {
        // Fallback: identify Arcade2TV-XR main port GUIDs in INI [Input] Devices.
        char *tok = strtok(devLine, ";");
        while (tok) {
            char *t = trimSpan(tok);
            if (!_strnicmp(t, "SDLJoy_0300fa665e0400008e020000", 31) ||
                !_strnicmp(t, "SDLJoy_0300fa675e0400008e020000", 31)) {
                strncpy(devId, t, sizeof devId - 1);
                devId[sizeof devId-1]=0;
                break;
            }
            tok = strtok(NULL, ";");
        }
    }
    if (!devId[0]) return false;

    // Build signal list per control (defaults + optional learned .inputs overrides).
    char sigs[CTRL_COUNT][64];
    for (int i = 0; i < CTRL_COUNT; i++) {
        strncpy(sigs[i], kDefaultPurpleSignals[i], 63);
        sigs[i][63] = 0;
    }
    static wchar_t inputsPath[32768];
    wchar_t wDevId[128];
    if (MultiByteToWideChar(CP_UTF8, 0, devId, -1, wDevId, 128) > 0) {
        wchar_t rel[256];
        _snwprintf(rel, 256, L"10.9\\arcade2tv-xr-purple-v1-%ls.inputs", wDevId);
        rel[255] = 0;
        siblingFile(inputsPath, g_profilePath, rel);
        FILE *ipf = _wfopen(inputsPath, L"r");
        if (ipf) {
            char iline[256];
            while (fgets(iline, sizeof iline, ipf)) {
                char *nl = strpbrk(iline, "\r\n");
                if (nl) *nl = 0;
                char *eq = strchr(iline, '=');
                if (!eq) continue;
                *eq = 0;
                const char *val = (eq[1] == '@') ? eq + 2 : eq + 1;
                for (int i = 0; i < CTRL_COUNT; i++) {
                    if (!strcmp(iline, kControls[i].id)) {
                        strncpy(sigs[i], val, 63);
                        sigs[i][63] = 0;
                        break;
                    }
                }
            }
            fclose(ipf);
        }
    }

    for (int i = 0; i < CTRL_COUNT; i++) g_ctrlLabels[i][0] = 0;
    bool occupied[CTRL_COUNT]={0},menuBusy[CTRL_COUNT]={0};
    size_t devLen = strlen(devId);
    for (int m = 0; m < mapCount; m++) {
        const wchar_t *wLabel = gameLabels?gameLabel(mapActions[m]):wheelLabelForAction(mapActions[m]);
        char copy[4096];
        strncpy(copy, mapLines[m], sizeof copy - 1);
        copy[sizeof copy - 1] = 0;
        char *tok = strtok(copy, "|");
        while (tok) {
            char *t = trimSpan(tok);
            if (!strchr(t, '&') && !_strnicmp(t, devId, devLen) && t[devLen] == ';') {
                const char *iniSig = t + devLen + 1;
                for (int i = 0; i < CTRL_COUNT; i++) {
                    if (signalMatches(sigs[i], iniSig)) {
                        occupied[i]=true;
                        // R7 and R8 keep their table actions. Only an action the games list uses is in the way.
                        if(wheelLabelForAction(mapActions[m]))menuBusy[i]=true;
                        appendWheelLabel(g_ctrlLabels[i], 64, wLabel);
                    }
                }
            }
            tok = strtok(NULL, "|");
        }
    }
    if(GetEnvironmentVariableA("DOCKALIGN_PANEL_SUPPORTED",NULL,0)){
        unsigned available=0;
        bool favorites=GetEnvironmentVariableA("DOCKALIGN_FAVORITES",NULL,0)!=0;
        for(int i=0;i<CTRL_COUNT;i++){
            if((i!=5 && i!=18 && i!=19) || !sigs[i][0])continue;
            if(i==5?occupied[i]:menuBusy[i] || (i==19 && !favorites))continue;
            bool shared=false;
            for(int j=0;j<CTRL_COUNT;j++)if(i!=j && signalMatches(sigs[i],sigs[j]))shared=true;
            if(shared || !strcmp(sigs[i],"8") || !strcmp(sigs[i],"9"))continue;
            available|=1u<<i;
            if(i==5)wcscpy(g_ctrlLabels[i],gameLabels?L"Show menu / controls":L"Show in-game / controls");
            else if(!gameLabels)wcscpy(g_ctrlLabels[i],i==18?L"Random":favoriteTable?L"\x2665 Favorite / Hold: remove":L"Favorites / Hold: add this table");
        }
        char config[2048];
        snprintf(config,sizeof config,"%s|%u",devId,available);
        for(int i=0;i<CTRL_COUNT;i++){strcat(config,"|");strcat(config,sigs[i][0]?sigs[i]:"-");}
        // Keep the mapped plunger port independent of the button device.
        strcat(config,"|");strcat(config,pullMapping);
        SetEnvironmentVariableA("DOCKALIGN_PANEL",config);
    }
    return true;
}

static void reloadLabelsOnly(void) {
    wchar_t prev[CTRL_COUNT][64];
    memcpy(prev, g_ctrlLabels, sizeof prev);

    for (int i = 0; i < CTRL_COUNT; i++) g_ctrlLabels[i][0] = 0;

    if (!resolveLabelsFromIni()) {
        SetEnvironmentVariableA("DOCKALIGN_PANEL",NULL);
        // Fallback to exported settings/wheel-labels.txt when INI/device is absent.
        wchar_t lblFile[32768];
        siblingFile(lblFile, g_profilePath, L"wheel-labels.txt");
        FILE *lf = _wfopen(lblFile, L"rb");
        if (lf) {
            char line[256];
            while (fgets(line, sizeof line, lf)) {
                char *nl = strpbrk(line, "\r\n");
                if (nl) *nl = 0;
                if (line[0] == '#' || !line[0]) continue;
                char *eq = strchr(line, '=');
                if (!eq) continue;
                *eq = 0;
                for (int i = 0; i < CTRL_COUNT; i++) {
                    if (!strcmp(line, kControls[i].id) && eq[1]) {
                        MultiByteToWideChar(CP_UTF8, 0, eq + 1, -1, g_ctrlLabels[i], 64);
                        g_ctrlLabels[i][63] = 0;
                        break;
                    }
                }
            }
            fclose(lf);
        }
    }

    if (memcmp(prev, g_ctrlLabels, sizeof prev) != 0) {
        g_labelVersion++;
        g_meshDirty = true;
    }
}

void cabinetXrReloadConfig(void) {
    CabinetSettings next = {0};
    next.enabled = true;
    next.opacity = 1.0;
    next.showStand = false;
    g_genericCabinet = false;
    gameLabels=false;memset(travel,0,sizeof travel);lastTravel=0;
    SetEnvironmentVariableA("DOCKALIGN_PANEL",NULL);
    for (int i = 0; i < CTRL_COUNT; i++) g_ctrlLabels[i][0] = 0;

    if (!g_profilePath[0]) {
        g_settings = next;
        g_labelVersion++;
        g_meshDirty = true;
        return;
    }

    wchar_t seeFile[32768];
    siblingFile(seeFile, g_profilePath, L"cabinet-see-through.txt");
    g_seeThrough = false;
    FILE *sf = _wfopen(seeFile, L"r");
    if (sf) {
        int on = 0;
        if (fscanf(sf, "%d", &on) == 1) g_seeThrough = (on == 1);
        fclose(sf);
    }

    wchar_t modeFile[32768];
    siblingFile(modeFile, g_profilePath, L"cabinet-mode.txt");
    FILE *mf = _wfopen(modeFile, L"r");
    if (mf) {
        char mode[64] = {0};
        if (fscanf(mf, "%63s", mode) == 1 && !_stricmp(mode, "generic")) {
            fclose(mf);
            g_genericCabinet = true;
            next.enabled=false;
            g_settings = next;
            g_labelVersion++;
            g_meshDirty = true;
            return;
        }
        fclose(mf);
    }

    wchar_t cfgFile[32768];
    siblingFile(cfgFile, g_profilePath, L"wheel-cabinet.txt");
    FILE *cf = _wfopen(cfgFile, L"r");
    if (cf) {
        int en = 0, st = 0;
        double tr = 0, tf = 0, tu = 0, ty = 0, op = 1.0;
        int n = fscanf(cf, "%d %lf %lf %lf %lf %lf %d", &en, &tr, &tf, &tu, &ty, &op, &st);
        fclose(cf);
        if (n >= 1) next.enabled = (en == 1);
        if (n >= 5 && fabs(tr) <= 0.5 && fabs(tf) <= 0.5 && fabs(tu) <= 0.5 && fabs(ty) <= 45.0) {
            next.trimRight = tr;
            next.trimForward = tf;
            next.trimUp = tu;
            next.trimYawDeg = ty;
        }
        if (n >= 6 && isfinite(op)) {
            if (op < 0.15) op = 0.15;
            if (op > 1.0) op = 1.0;
            next.opacity = op;
        }
        if (n >= 7) {
            next.showStand = (st == 1);
        }
    }
    wchar_t envVal[32] = {0};
    if (GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_CABINET", envVal, 32) == 1) {
        next.enabled = (envVal[0] == L'1');
    }
    envVal[0] = 0;
    if (GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_OPACITY", envVal, 32) > 0) {
        double op = wcstod(envVal, NULL);
        if (isfinite(op) && op >= 0.15 && op <= 1.0) next.opacity = op;
    }
    envVal[0] = 0;
    if (GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_STAND", envVal, 32) == 1) {
        next.showStand = (envVal[0] == L'1');
    }
    g_settings = next;

    reloadLabelsOnly();
    g_labelVersion++;
    g_meshDirty = true;
}

void cabinetXrSyncEnvFlag(void) {
    if (g_genericCabinet) {
        g_settings.enabled = false;
        return;
    }
    wchar_t envVal[32] = {0};
    if (GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_CABINET", envVal, 32) == 1) {
        bool en = (envVal[0] == L'1');
        if (en != g_settings.enabled) {
            g_settings.enabled = en;
            g_meshDirty = true;
        }
    }
    envVal[0] = 0;
    if (GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_OPACITY", envVal, 32) > 0) {
        double op = wcstod(envVal, NULL);
        if (isfinite(op) && op >= 0.15 && op <= 1.0 && fabs(op - g_settings.opacity) > 0.005) {
            g_settings.opacity = op;
            g_meshDirty = true;
        }
    }
    envVal[0] = 0;
    if (GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_STAND", envVal, 32) == 1) {
        bool st = (envVal[0] == L'1');
        if (st != g_settings.showStand) {
            g_settings.showStand = st;
            g_meshDirty = true;
        }
    }
    // Display-only translation. Keep trim, measured grips and saved placement unchanged.
    char follow[4]={0},dy[32]={0};
    GetEnvironmentVariableA("DOCKALIGN_FOLLOW_HEIGHT",follow,sizeof follow);
    DWORD len=GetEnvironmentVariableA("DOCKALIGN_PANEL_DY",dy,sizeof dy);
    panelHeightOffset=follow[0]=='1' && len && len<sizeof dy ? strtol(dy,NULL,10)*1e-6f : 0;
    char pull[16]={0};
    DWORD count=GetEnvironmentVariableA("DOCKALIGN_PULL",pull,sizeof pull);
    float next=count && count<sizeof pull ? fminf(1.f,fmaxf(0.f,atoi(pull)*.001f)) : 0.f;
    if(next!=plungerTravel){plungerTravel=next;g_meshDirty=true;}
    char keys[32]={0};unsigned mask=0;int labels=0;
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_KEYS",keys,sizeof keys);
    if(n && n<sizeof keys)sscanf(keys,"%u %d",&mask,&labels);
    bool keysLive=n && n<sizeof keys;
    if(keysLive!=g_keysLive){g_keysLive=keysLive;g_meshDirty=true;}
    // Set by the plugin while the highlighted table is a favorite.
    bool favorite=GetEnvironmentVariableA("DOCKALIGN_FAVORITE",NULL,0)!=0;
    if(gameLabels!=(labels!=0) || favorite!=favoriteTable){gameLabels=labels!=0;favoriteTable=favorite;reloadLabelsOnly();}
    ULONGLONG now=GetTickCount64();
    float dt=lastTravel?(float)(now-lastTravel):16.f;
    lastTravel=now;
    for(int i=0;i<CTRL_COUNT;i++){
        float old=travel[i];
        travel[i]=(mask&(1u<<i))?fminf(1.f,old+dt/42.f):fmaxf(0.f,old-dt/70.f);
        if(old!=travel[i])g_meshDirty=true;
    }
    if (g_settings.enabled && g_iniWatch != INVALID_HANDLE_VALUE &&
        WaitForSingleObject(g_iniWatch, 0) == WAIT_OBJECT_0) {
        // Rearm once. A busy directory must never trap the render thread here.
        if(!FindNextChangeNotification(g_iniWatch)){FindCloseChangeNotification(g_iniWatch);g_iniWatch=INVALID_HANDLE_VALUE;}
        reloadLabelsOnly();
    }
}

bool cabinetXrIsEnabled(void) { return g_settings.enabled; }

void cabinetXrSetAnchor(const CabinetAnchor *anchor) {
    if(anchor && anchor->fromControllers)resetPanelHeight();
    if (anchor && anchor->valid) g_anchor = *anchor;
    else memset(&g_anchor, 0, sizeof g_anchor);
    g_meshDirty = true;
}

void cabinetXrClearAnchor(void) {
    resetPanelHeight();
    memset(&g_anchor, 0, sizeof g_anchor);
    g_meshDirty = true;
}

bool cabinetXrHasAnchor(void) { return g_anchor.valid; }

const CabinetAnchor *cabinetXrGetAnchor(void) { return &g_anchor; }

__declspec(dllexport) int cabinetXrQueryLabel(const char *id, wchar_t *out, int cap) {
    if (out && cap > 0) out[0] = 0;
    if (!id || !out || cap <= 0) return 0;
    for (int i = 0; i < CTRL_COUNT; i++) {
        if (!strcmp(id, kControls[i].id)) {
            wcsncpy(out, g_ctrlLabels[i], (size_t)cap - 1);
            out[cap - 1] = 0;
            return 1;
        }
    }
    return 0;
}

void cabinetXrUpdateViews(XrSpace space, XrTime displayTime, uint32_t viewCount,
                          const XrView *views, bool viewsValid) {
    g_viewSpace = space;
    g_viewTime = displayTime;
    g_viewCount = viewCount > 2 ? 2 : viewCount;
    if (views && g_viewCount >= 2 && viewsValid) {
        g_views[0] = views[0];
        g_views[1] = views[1];
        g_viewsValid = true;
    } else {
        g_viewsValid = false;
    }
}

static void safeRelease(void *pp) {
    IUnknown **unk = (IUnknown **)pp;
    if (*unk) {
        IUnknown_Release(*unk);
        *unk = NULL;
    }
}

static void releaseLabelAtlas(void) {
    safeRelease(&g_atlasSrv);
    safeRelease(&g_atlasTex);
    g_atlasVersion = 0;
}

static void releaseSessionResources(void) {
    for (uint32_t i = 0; i < MAX_SWAPCHAIN_IMAGES; i++) {
        safeRelease(&g_rtvs[i][0]);
        safeRelease(&g_rtvs[i][1]);
    }
    if (g_swapchain != XR_NULL_HANDLE && g_destroySwapchain) {
        g_destroySwapchain(g_swapchain);
    }
    imagePending=false;
    g_swapchain = XR_NULL_HANDLE;
    g_imageCount = 0;
    g_xrReady = false;

    releaseLabelAtlas();
    safeRelease(&g_dsv);
    safeRelease(&g_depthTex);
    safeRelease(&g_sampler);
    safeRelease(&g_blendDepthOnly);
    safeRelease(&g_blend);
    safeRelease(&g_dssNoWrite);
    safeRelease(&g_dssWrite);
    safeRelease(&g_rs);
    safeRelease(&g_cb);
    safeRelease(&g_vb);
    safeRelease(&g_layout);
    safeRelease(&g_psTex);
    safeRelease(&g_psColor);
    safeRelease(&g_vs);
    safeRelease(&g_contextState);
    safeRelease(&g_context1);
    safeRelease(&g_context);
    safeRelease(&g_device1);
    safeRelease(&g_device);

    g_d3dReady = false;
    g_sessionInitTried = false;
    safeRelease(&g_sessionD3d);
    g_session = XR_NULL_HANDLE;
    g_systemId = XR_NULL_SYSTEM_ID;
    g_loggedInit = false;

    g_viewsValid = false;
    g_viewSpace = XR_NULL_HANDLE;
    g_viewTime = 0;
    cabinetXrClearAnchor();
}

void cabinetXrResetAll(void) {
    releaseSessionResources();
    if (g_iniWatch != INVALID_HANDLE_VALUE) {
        FindCloseChangeNotification(g_iniWatch);
        g_iniWatch = INVALID_HANDLE_VALUE;
    }
    if (g_xinputLib) {
        FreeLibrary(g_xinputLib);
        g_xinputLib = NULL;
    }
    g_xinputGetState = NULL;
    g_xinputInitTried = false;
    g_iniWatchDir[0] = 0;
    g_instance = XR_NULL_HANDLE;
    g_nextProc = NULL;
    g_acquireImage = NULL;
    g_waitImage = NULL;
    g_releaseImage = NULL;
    g_destroySwapchain = NULL;
    g_maxLayerCount = 0;
    g_eyeWidth = 0;
    g_eyeHeight = 0;
    g_colorFormat = 0;
}

static void drawOutlinedText(HDC dc, const wchar_t *text, RECT rc, COLORREF fg) {
    // Fit long live mappings without cutting off the action at the atlas edge.
    HFONT original=(HFONT)GetCurrentObject(dc,OBJ_FONT),fit=NULL;
    LOGFONTW font;SIZE extent;
    if(GetObjectW(original,sizeof font,&font) && GetTextExtentPoint32W(dc,text,(int)wcslen(text),&extent)
       && extent.cx>rc.right-rc.left-4){
        font.lfHeight=MulDiv(font.lfHeight,rc.right-rc.left-4,extent.cx);
        fit=CreateFontIndirectW(&font);
        if(fit)SelectObject(dc,fit);
    }
    SetTextColor(dc, RGB(0, 0, 0));
    const int offs[4][2] = {{-2, 0}, {2, 0}, {0, -2}, {0, 2}};
    for (int i = 0; i < 4; i++) {
        RECT r2 = rc;
        OffsetRect(&r2, offs[i][0], offs[i][1]);
        DrawTextW(dc, text, -1, &r2, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
    }
    SetTextColor(dc, fg);
    DrawTextW(dc, text, -1, &rc, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
    if(fit){SelectObject(dc,original);DeleteObject(fit);}
}

static bool rebuildLabelAtlas(void) {
    if (!g_device) return false;
    releaseLabelAtlas();

    BITMAPINFO bmi = {0};
    bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth = ATLAS_TEX_W;
    bmi.bmiHeader.biHeight = -ATLAS_TEX_H;
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    bmi.bmiHeader.biCompression = BI_RGB;

    void *bits = NULL;
    HDC screenDc = GetDC(NULL);
    HDC memDc = CreateCompatibleDC(screenDc);
    HBITMAP dib = CreateDIBSection(memDc, &bmi, DIB_RGB_COLORS, &bits, NULL, 0);
    if (screenDc) ReleaseDC(NULL, screenDc);
    if (!memDc || !dib || !bits) {
        if (dib) DeleteObject(dib);
        if (memDc) DeleteDC(memDc);
        return false;
    }

    HGDIOBJ oldBmp = SelectObject(memDc, dib);
    uint32_t *px = (uint32_t *)bits;
    memset(px, 0, (size_t)ATLAS_TEX_W * ATLAS_TEX_H * 4);

    HFONT fontBig = CreateFontW(-30, 0, 0, 0, FW_BOLD, FALSE, FALSE, FALSE,
                                DEFAULT_CHARSET, OUT_OUTLINE_PRECIS, CLIP_DEFAULT_PRECIS,
                                ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, L"Segoe UI");
    HFONT fontSmall = CreateFontW(-22, 0, 0, 0, FW_BOLD, FALSE, FALSE, FALSE,
                                  DEFAULT_CHARSET, OUT_OUTLINE_PRECIS, CLIP_DEFAULT_PRECIS,
                                  ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, L"Segoe UI");
    SetBkMode(memDc, TRANSPARENT);
    const COLORREF alignmentText = RGB(137, 255, 213);

    // Slots 0..CTRL_COUNT-1: button/stick labels. Slot CTRL_COUNT (22): "10 cm" bar label.
    for (int s = 0; s <= CTRL_COUNT; s++) {
        int col = s % ATLAS_COLS;
        int row = s / ATLAS_COLS;
        int x0 = col * ATLAS_SLOT_W;
        int y0 = row * ATLAS_SLOT_H;

        bool isBar = (s == CTRL_COUNT);
        bool active = isBar || (g_ctrlLabels[s][0] != 0);
        bool isAlignment = !isBar && wcsstr(g_ctrlLabels[s], L"DockAlign") != NULL;
        // The highlighted table is a favorite: R8 turns rose, readable at a glance.
        bool isFavorite = !isBar && g_ctrlLabels[s][0] == 0x2665;

        uint8_t bgR = active ? 20 : 18, bgG = active ? 28 : 24, bgB = active ? 46 : 36;
        uint8_t bdR = isBar ? 255 : active ? 130 : 62;
        uint8_t bdG = isBar ? 210 : active ? 84  : 75;
        uint8_t bdB = isBar ? 30  : active ? 215 : 98;
        if (isAlignment) {
            bgR = 12; bgG = 37; bgB = 33;
            bdR = 54; bdG = 232; bdB = 181;
        }
        if (isFavorite) {
            bgR = 58; bgG = 14; bgB = 30;
            bdR = 255; bdG = 96; bdB = 136;
        }
        uint8_t alpha = active ? 240 : 175;

        int padX = active ? 4 : 44;
        int padY = active ? 4 : 16;
        for (int y = padY; y < ATLAS_SLOT_H - padY; y++) {
            for (int x = padX; x < ATLAS_SLOT_W - padX; x++) {
                bool edge = (x < padX + 3 || x >= ATLAS_SLOT_W - padX - 3 ||
                             y < padY + 3 || y >= ATLAS_SLOT_H - padY - 3);
                uint8_t r = edge ? bdR : bgR;
                uint8_t g = edge ? bdG : bgG;
                uint8_t b = edge ? bdB : bgB;
                px[(y0 + y) * ATLAS_TEX_W + (x0 + x)] =
                    ((uint32_t)alpha << 24) | ((uint32_t)r << 16) | ((uint32_t)g << 8) | b;
            }
        }

        if (isBar) {
            SelectObject(memDc, fontBig);
            RECT rc = {x0 + 8, y0 + 6, x0 + ATLAS_SLOT_W - 8, y0 + ATLAS_SLOT_H - 6};
            drawOutlinedText(memDc, L"10 cm", rc, RGB(255, 226, 90));
        } else if (!active) {
            SelectObject(memDc, fontSmall);
            RECT rc = {x0 + padX + 4, y0 + padY + 2, x0 + ATLAS_SLOT_W - padX - 4, y0 + ATLAS_SLOT_H - padY - 2};
            drawOutlinedText(memDc, kControls[s].code, rc, RGB(150, 165, 190));
        } else {
            // Check for " / " shared-action split onto second line.
            wchar_t line1[96], line2[64];
            line2[0] = 0;
            const wchar_t *slash = wcsstr(g_ctrlLabels[s], L" / ");
            if (slash) {
                size_t len1 = (size_t)(slash - g_ctrlLabels[s]);
                if (len1 > 40) len1 = 40;
                wchar_t part1[48];
                wmemcpy(part1, g_ctrlLabels[s], len1);
                part1[len1] = 0;
                _snwprintf(line1, 96, L"%ls \x00B7 %ls", kControls[s].code, part1);
                _snwprintf(line2, 64, L"%ls", slash + 3);
            } else {
                _snwprintf(line1, 96, L"%ls \x00B7 %ls", kControls[s].code, g_ctrlLabels[s]);
            }
            line1[95] = 0;
            line2[63] = 0;

            if (line2[0]) {
                SelectObject(memDc, fontSmall);
                RECT r1 = {x0 + 8, y0 + 8, x0 + ATLAS_SLOT_W - 8, y0 + 42};
                RECT r2 = {x0 + 8, y0 + 40, x0 + ATLAS_SLOT_W - 8, y0 + ATLAS_SLOT_H - 8};
                drawOutlinedText(memDc, line1, r1, isAlignment && wcsstr(line1, L"DockAlign") ? alignmentText : isFavorite ? RGB(255, 150, 176) : RGB(255, 215, 70));
                drawOutlinedText(memDc, line2, r2, isAlignment && wcsstr(line2, L"DockAlign") ? alignmentText : RGB(240, 246, 255));
            } else {
                SelectObject(memDc, fontBig);
                RECT rc = {x0 + 8, y0 + 6, x0 + ATLAS_SLOT_W - 8, y0 + ATLAS_SLOT_H - 6};
                drawOutlinedText(memDc, line1, rc, isAlignment ? alignmentText : RGB(248, 250, 255));
            }
        }
    }

    // Restore alpha for GDI-drawn pixels inside active/dimmed boxes while converting BGRA -> RGBA.
    for (int s = 0; s <= CTRL_COUNT; s++) {
        int col = s % ATLAS_COLS, row = s / ATLAS_COLS;
        int x0 = col * ATLAS_SLOT_W, y0 = row * ATLAS_SLOT_H;
        bool isBar = (s == CTRL_COUNT);
        bool active = isBar || (g_ctrlLabels[s][0] != 0);
        uint32_t alpha = (uint32_t)(active ? 240 : 175) << 24;
        int padX = active ? 4 : 44, padY = active ? 4 : 16;
        for (int y = padY; y < ATLAS_SLOT_H - padY; y++) {
            for (int x = padX; x < ATLAS_SLOT_W - padX; x++) {
                uint32_t v = px[(y0 + y) * ATLAS_TEX_W + (x0 + x)];
                uint32_t r = (v >> 16) & 0xFFu, g = (v >> 8) & 0xFFu, b = v & 0xFFu;
                px[(y0 + y) * ATLAS_TEX_W + (x0 + x)] = alpha | (b << 16) | (g << 8) | r;
            }
        }
    }

    D3D11_TEXTURE2D_DESC td = {0};
    td.Width = ATLAS_TEX_W;
    td.Height = ATLAS_TEX_H;
    td.MipLevels = 1;
    td.ArraySize = 1;
    td.Format = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    td.SampleDesc.Count = 1;
    td.Usage = D3D11_USAGE_IMMUTABLE;
    td.BindFlags = D3D11_BIND_SHADER_RESOURCE;

    D3D11_SUBRESOURCE_DATA initData = {0};
    initData.pSysMem = px;
    initData.SysMemPitch = ATLAS_TEX_W * 4;

    HRESULT hr = ID3D11Device_CreateTexture2D(g_device, &td, &initData, &g_atlasTex);
    if (SUCCEEDED(hr) && g_atlasTex) {
        hr = ID3D11Device_CreateShaderResourceView(g_device, (ID3D11Resource *)g_atlasTex, NULL, &g_atlasSrv);
    }

    SelectObject(memDc, oldBmp);
    DeleteObject(fontBig);
    DeleteObject(fontSmall);
    DeleteObject(dib);
    DeleteDC(memDc);

    if (FAILED(hr) || !g_atlasTex || !g_atlasSrv) {
        releaseLabelAtlas();
        return false;
    }
    g_atlasVersion = g_labelVersion;
    return true;
}

static bool initD3D11Resources(ID3D11Device *device, uint32_t width, uint32_t height) {
    if (!device || !width || !height) return false;

    g_device = device;
    ID3D11Device_AddRef(g_device);
    if (FAILED(ID3D11Device_QueryInterface(g_device, &kIID_ID3D11Device1, (void **)&g_device1)))
        return false;
    ID3D11Device_GetImmediateContext(g_device, &g_context);
    if (!g_context || FAILED(ID3D11DeviceContext_QueryInterface(g_context, &kIID_ID3D11DeviceContext1, (void **)&g_context1)))
        return false;

    D3D_FEATURE_LEVEL fl = ID3D11Device_GetFeatureLevel(g_device);
    if (FAILED(ID3D11Device1_CreateDeviceContextState(g_device1, 0, &fl, 1, D3D11_SDK_VERSION,
                                                      &kIID_ID3D11Device, NULL, &g_contextState)))
        return false;

    if (FAILED(ID3D11Device_CreateVertexShader(g_device, g_cabinet_vs, sizeof g_cabinet_vs, NULL, &g_vs)))
        return false;
    if (FAILED(ID3D11Device_CreatePixelShader(g_device, g_cabinet_ps_color, sizeof g_cabinet_ps_color, NULL, &g_psColor)))
        return false;
    if (FAILED(ID3D11Device_CreatePixelShader(g_device, g_cabinet_ps_tex, sizeof g_cabinet_ps_tex, NULL, &g_psTex)))
        return false;

    D3D11_INPUT_ELEMENT_DESC elems[3] = {
        {"POSITION", 0, DXGI_FORMAT_R32G32B32_FLOAT, 0, 0, D3D11_INPUT_PER_VERTEX_DATA, 0},
        {"TEXCOORD", 0, DXGI_FORMAT_R32G32_FLOAT, 0, 12, D3D11_INPUT_PER_VERTEX_DATA, 0},
        {"COLOR", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 20, D3D11_INPUT_PER_VERTEX_DATA, 0},
    };
    if (FAILED(ID3D11Device_CreateInputLayout(g_device, elems, 3, g_cabinet_vs, sizeof g_cabinet_vs, &g_layout)))
        return false;

    D3D11_BUFFER_DESC vbd = {0};
    vbd.ByteWidth = MAX_OVERLAY_VERTS * (UINT)sizeof(OverlayVertex);
    vbd.Usage = D3D11_USAGE_DYNAMIC;
    vbd.BindFlags = D3D11_BIND_VERTEX_BUFFER;
    vbd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    if (FAILED(ID3D11Device_CreateBuffer(g_device, &vbd, NULL, &g_vb)))
        return false;

    D3D11_BUFFER_DESC cbd = {0};
    cbd.ByteWidth = sizeof(Mat4);
    cbd.Usage = D3D11_USAGE_DYNAMIC;
    cbd.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    cbd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    if (FAILED(ID3D11Device_CreateBuffer(g_device, &cbd, NULL, &g_cb)))
        return false;

    D3D11_TEXTURE2D_DESC dtd = {0};
    dtd.Width = width;
    dtd.Height = height;
    dtd.MipLevels = 1;
    dtd.ArraySize = 1;
    dtd.Format = DXGI_FORMAT_D24_UNORM_S8_UINT;
    dtd.SampleDesc.Count = 1;
    dtd.Usage = D3D11_USAGE_DEFAULT;
    dtd.BindFlags = D3D11_BIND_DEPTH_STENCIL;
    if (FAILED(ID3D11Device_CreateTexture2D(g_device, &dtd, NULL, &g_depthTex)))
        return false;
    if (FAILED(ID3D11Device_CreateDepthStencilView(g_device, (ID3D11Resource *)g_depthTex, NULL, &g_dsv)))
        return false;

    D3D11_RASTERIZER_DESC rsd = {0};
    rsd.FillMode = D3D11_FILL_SOLID;
    rsd.CullMode = D3D11_CULL_NONE;
    rsd.DepthClipEnable = TRUE;
    if (FAILED(ID3D11Device_CreateRasterizerState(g_device, &rsd, &g_rs)))
        return false;

    D3D11_DEPTH_STENCIL_DESC dsd = {0};
    dsd.DepthEnable = TRUE;
    dsd.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ALL;
    dsd.DepthFunc = D3D11_COMPARISON_LESS_EQUAL;
    if (FAILED(ID3D11Device_CreateDepthStencilState(g_device, &dsd, &g_dssWrite)))
        return false;
    dsd.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ZERO;
    if (FAILED(ID3D11Device_CreateDepthStencilState(g_device, &dsd, &g_dssNoWrite)))
        return false;

    D3D11_BLEND_DESC bld = {0};
    bld.RenderTarget[0].BlendEnable = TRUE;
    bld.RenderTarget[0].SrcBlend = D3D11_BLEND_ONE;
    bld.RenderTarget[0].DestBlend = D3D11_BLEND_INV_SRC_ALPHA;
    bld.RenderTarget[0].BlendOp = D3D11_BLEND_OP_ADD;
    bld.RenderTarget[0].SrcBlendAlpha = D3D11_BLEND_ONE;
    bld.RenderTarget[0].DestBlendAlpha = D3D11_BLEND_INV_SRC_ALPHA;
    bld.RenderTarget[0].BlendOpAlpha = D3D11_BLEND_OP_ADD;
    bld.RenderTarget[0].RenderTargetWriteMask = D3D11_COLOR_WRITE_ENABLE_ALL;
    if (FAILED(ID3D11Device_CreateBlendState(g_device, &bld, &g_blend)))
        return false;

    D3D11_BLEND_DESC dbld = {0};
    dbld.RenderTarget[0].BlendEnable = FALSE;
    dbld.RenderTarget[0].RenderTargetWriteMask = 0;
    if (FAILED(ID3D11Device_CreateBlendState(g_device, &dbld, &g_blendDepthOnly)))
        return false;

    D3D11_SAMPLER_DESC smpd = {0};
    smpd.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR;
    smpd.AddressU = D3D11_TEXTURE_ADDRESS_CLAMP;
    smpd.AddressV = D3D11_TEXTURE_ADDRESS_CLAMP;
    smpd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
    smpd.MaxLOD = D3D11_FLOAT32_MAX;
    if (FAILED(ID3D11Device_CreateSamplerState(g_device, &smpd, &g_sampler)))
        return false;

    if (!rebuildLabelAtlas()) return false;

    g_d3dReady = true;
    return true;
}

static int64_t pickColorFormat(const int64_t *formats, uint32_t count) {
    const int64_t preferred[4] = {
        DXGI_FORMAT_R8G8B8A8_UNORM_SRGB,
        DXGI_FORMAT_B8G8R8A8_UNORM_SRGB,
        DXGI_FORMAT_R8G8B8A8_UNORM,
        DXGI_FORMAT_B8G8R8A8_UNORM,
    };
    for (int p = 0; p < 4; p++) {
        for (uint32_t i = 0; i < count; i++) {
            if (formats[i] == preferred[p]) return preferred[p];
        }
    }
    return 0;
}

static void ensureSessionResources(void) {
    if (g_xrReady || g_sessionInitTried || !g_settings.enabled || !g_instance ||
        !g_session || !g_sessionD3d || !g_nextProc) {
        return;
    }
    g_sessionInitTried = true;

    XrInstance instance = g_instance;
    XrSystemId systemId = g_systemId;
    XrSession session = g_session;
    PFN_xrGetInstanceProcAddr nextProc = g_nextProc;
    ID3D11Device *d3dDevice = g_sessionD3d;

    PFN_xrGetSystemProperties getSysProps = NULL;
    PFN_xrEnumerateViewConfigurationViews enumViews = NULL;
    PFN_xrEnumerateSwapchainFormats enumFormats = NULL;
    PFN_xrCreateSwapchain createSwapchain = NULL;
    PFN_xrEnumerateSwapchainImages enumImages = NULL;
    nextProc(instance, "xrGetSystemProperties", (PFN_xrVoidFunction *)&getSysProps);
    nextProc(instance, "xrEnumerateViewConfigurationViews", (PFN_xrVoidFunction *)&enumViews);
    nextProc(instance, "xrEnumerateSwapchainFormats", (PFN_xrVoidFunction *)&enumFormats);
    nextProc(instance, "xrCreateSwapchain", (PFN_xrVoidFunction *)&createSwapchain);
    nextProc(instance, "xrEnumerateSwapchainImages", (PFN_xrVoidFunction *)&enumImages);
    nextProc(instance, "xrAcquireSwapchainImage", (PFN_xrVoidFunction *)&g_acquireImage);
    nextProc(instance, "xrWaitSwapchainImage", (PFN_xrVoidFunction *)&g_waitImage);
    nextProc(instance, "xrReleaseSwapchainImage", (PFN_xrVoidFunction *)&g_releaseImage);
    nextProc(instance, "xrDestroySwapchain", (PFN_xrVoidFunction *)&g_destroySwapchain);
    if (!getSysProps || !enumViews || !enumFormats || !createSwapchain || !enumImages ||
        !g_acquireImage || !g_waitImage || !g_releaseImage || !g_destroySwapchain) {
        cabLog("VR cabinet overlay inactive: required OpenXR swapchain functions missing.");
        return;
    }

    XrSystemProperties sysProps = {XR_TYPE_SYSTEM_PROPERTIES};
    if (getSysProps(instance, systemId, &sysProps) != XR_SUCCESS) return;
    g_maxLayerCount = sysProps.graphicsProperties.maxLayerCount;
    if (g_maxLayerCount < 3) {
        cabLog("VR cabinet overlay inactive: OpenXR runtime maxLayerCount < 3.");
        return;
    }

    uint32_t viewCount = 0;
    XrViewConfigurationView viewConfigs[2] = {
        {XR_TYPE_VIEW_CONFIGURATION_VIEW},
        {XR_TYPE_VIEW_CONFIGURATION_VIEW},
    };
    if (enumViews(instance, systemId, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO, 2, &viewCount, viewConfigs) != XR_SUCCESS ||
        viewCount < 2) {
        cabLog("VR cabinet overlay inactive: stereo view configuration unavailable.");
        return;
    }
    uint32_t w = viewConfigs[0].recommendedImageRectWidth;
    uint32_t h = viewConfigs[0].recommendedImageRectHeight;
    if (w > sysProps.graphicsProperties.maxSwapchainImageWidth) w = sysProps.graphicsProperties.maxSwapchainImageWidth;
    if (h > sysProps.graphicsProperties.maxSwapchainImageHeight) h = sysProps.graphicsProperties.maxSwapchainImageHeight;
    if (!w || !h) return;
    g_eyeWidth = w;
    g_eyeHeight = h;

    uint32_t fmtCount = 0;
    if (enumFormats(session, 0, &fmtCount, NULL) != XR_SUCCESS || !fmtCount) return;
    int64_t formats[64];
    if (fmtCount > 64) fmtCount = 64;
    if (enumFormats(session, fmtCount, &fmtCount, formats) != XR_SUCCESS) return;
    g_colorFormat = pickColorFormat(formats, fmtCount);
    if (!g_colorFormat) {
        cabLog("VR cabinet overlay inactive: no compatible RGBA/BGRA swapchain format.");
        return;
    }

    if (!initD3D11Resources(d3dDevice, g_eyeWidth, g_eyeHeight)) {
        cabLog("VR cabinet overlay inactive: D3D11 resource initialization failed.");
        return;
    }

    XrSwapchainCreateInfo sci = {XR_TYPE_SWAPCHAIN_CREATE_INFO};
    sci.usageFlags = XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT | XR_SWAPCHAIN_USAGE_SAMPLED_BIT;
    sci.format = g_colorFormat;
    sci.sampleCount = 1;
    sci.width = g_eyeWidth;
    sci.height = g_eyeHeight;
    sci.faceCount = 1;
    sci.arraySize = 2;
    sci.mipCount = 1;
    if (createSwapchain(session, &sci, &g_swapchain) != XR_SUCCESS || g_swapchain == XR_NULL_HANDLE) {
        cabLog("VR cabinet overlay inactive: xrCreateSwapchain failed.");
        return;
    }

    if (enumImages(g_swapchain, 0, &g_imageCount, NULL) != XR_SUCCESS || !g_imageCount || g_imageCount > MAX_SWAPCHAIN_IMAGES) {
        return;
    }
    for (uint32_t i = 0; i < g_imageCount; i++) {
        g_images[i].type = XR_TYPE_SWAPCHAIN_IMAGE_D3D11_KHR;
        g_images[i].next = NULL;
        g_images[i].texture = NULL;
    }
    if (enumImages(g_swapchain, g_imageCount, &g_imageCount, (XrSwapchainImageBaseHeader *)g_images) != XR_SUCCESS) {
        return;
    }

    for (uint32_t i = 0; i < g_imageCount; i++) {
        for (uint32_t eye = 0; eye < 2; eye++) {
            D3D11_RENDER_TARGET_VIEW_DESC rtvd = {0};
            rtvd.Format = (DXGI_FORMAT)g_colorFormat;
            rtvd.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2DARRAY;
            rtvd.Texture2DArray.MipSlice = 0;
            rtvd.Texture2DArray.FirstArraySlice = eye;
            rtvd.Texture2DArray.ArraySize = 1;
            if (FAILED(ID3D11Device_CreateRenderTargetView(g_device, (ID3D11Resource *)g_images[i].texture, &rtvd, &g_rtvs[i][eye]))) {
                return;
            }
        }
    }

    g_xrReady = true;
    g_meshDirty = true;
    if (!g_loggedInit) {
        char buf[192];
        snprintf(buf, sizeof buf, "VR cabinet overlay ready (%ux%u, fmt %lld, maxLayers %u).",
                 g_eyeWidth, g_eyeHeight, (long long)g_colorFormat, g_maxLayerCount);
        cabLog(buf);
        g_loggedInit = true;
    }
}

void cabinetXrOnCreateSession(XrInstance instance, XrSystemId systemId, XrSession session,
                              const XrSessionCreateInfo *createInfo, PFN_xrGetInstanceProcAddr nextProc) {
    releaseSessionResources();
    g_instance = instance;
    g_systemId = systemId;
    g_session = session;
    g_nextProc = nextProc;
    if (!instance || !session || !createInfo || !nextProc) return;

    ID3D11Device *d3dDevice = NULL;
    const XrBaseInStructure *ext = (const XrBaseInStructure *)createInfo->next;
    while (ext) {
        if (ext->type == XR_TYPE_GRAPHICS_BINDING_D3D11_KHR) {
            d3dDevice = ((const XrGraphicsBindingD3D11KHR *)ext)->device;
            break;
        }
        ext = ext->next;
    }
    if (!d3dDevice) {
        cabLog("VR cabinet overlay inactive: session does not use D3D11.");
        return;
    }
    g_sessionD3d = d3dDevice;
    ID3D11Device_AddRef(g_sessionD3d);
    // Allocate render targets only after a supported wheel has a valid anchor.
}

void cabinetXrOnDestroySession(XrSession session) {
    if (session == g_session || session == XR_NULL_HANDLE) {
        releaseSessionResources();
    }
}

void cabinetXrOnDestroyInstance(XrInstance instance) {
    if (instance == g_instance || instance == XR_NULL_HANDLE) {
        cabinetXrResetAll();
    }
}

static XrVector3f vAdd(XrVector3f a, XrVector3f b) { return (XrVector3f){a.x + b.x, a.y + b.y, a.z + b.z}; }
static XrVector3f vScale(XrVector3f a, float s) { return (XrVector3f){a.x * s, a.y * s, a.z * s}; }

static bool placeCabinetPreview(void) {
    XrVector3f center = vScale(vAdd(g_views[0].pose.position, g_views[1].pose.position), 0.5f);
    if (!isfinite(center.x) || !isfinite(center.y) || !isfinite(center.z)) return false;

    // Project the headset's right axis onto the floor so looking up or down leaves the model level.
    XrQuaternionf q = g_views[0].pose.orientation;
    XrVector3f right = {1.f - 2.f * (q.y * q.y + q.z * q.z), 0.f, 2.f * (q.x * q.z - q.w * q.y)};
    float length = hypotf(right.x, right.z);
    right = isfinite(length) && length > 0.001f ? vScale(right, 1.f / length) : (XrVector3f){1.f, 0.f, 0.f};

    CabinetAnchor preview = {0};
    preview.valid = true;
    preview.space = g_viewSpace;
    preview.axisX = right;
    preview.axisU = (XrVector3f){0.f, 1.f, 0.f};
    preview.axisF = (XrVector3f){right.z, 0.f, -right.x};
    preview.midpoint = cabinetPreviewPosition(center,preview.axisF);
    cabinetXrSetAnchor(&preview);
    return true;
}

static void trimmedBasis(XrVector3f *outOrigin, XrVector3f *outX, XrVector3f *outU, XrVector3f *outF) {
    float yawRad = (float)(g_settings.trimYawDeg * 3.14159265358979323846 / 180.0);
    float c = cosf(yawRad), s = sinf(yawRad);
    *outX = vAdd(vScale(g_anchor.axisX, c), vScale(g_anchor.axisF, -s));
    *outU = g_anchor.axisU;
    *outF = vAdd(vScale(g_anchor.axisX, s), vScale(g_anchor.axisF, c));
    XrVector3f o = g_anchor.midpoint;
    o = vAdd(o, vScale(g_anchor.axisX, (float)g_settings.trimRight));
    o = vAdd(o, vScale(g_anchor.axisU, CAB_BASE_UP_M + (float)g_settings.trimUp));
    o = vAdd(o, vScale(g_anchor.axisF, CAB_BASE_FWD_M + (float)g_settings.trimForward));
    *outOrigin = o;
}

static XrVector3f localToWorld(float rightM, float upM, float fwdM) {
    XrVector3f o, tx, tu, tf;
    trimmedBasis(&o, &tx, &tu, &tf);
    o = vAdd(o, vScale(tx, rightM));
    o = vAdd(o, vScale(tu, upM));
    o = vAdd(o, vScale(tf, fwdM));
    return o;
}

static void deckPoint(float xM, float sSlopeM, float normalOffM, float *outX, float *outY, float *outZ) {
    *outX = xM;
    *outY = CAB_SHELF_Y - sSlopeM * CAB_SLOPE_SIN + normalOffM * CAB_SLOPE_COS;
    *outZ = CAB_CREASE_Z - sSlopeM * CAB_SLOPE_COS - normalOffM * CAB_SLOPE_SIN;
}

typedef struct {
    OverlayVertex *verts;
    uint32_t count;
} MeshBuilder;

static void pushTri(MeshBuilder *mb, XrVector3f a, XrVector3f b, XrVector3f c,
                    float r, float g, float bl, float al) {
    if (mb->count + 3 > MAX_OVERLAY_VERTS) return;
    OverlayVertex v[3] = {
        {a.x, a.y, a.z, 0.f, 0.f, r, g, bl, al},
        {b.x, b.y, b.z, 0.f, 0.f, r, g, bl, al},
        {c.x, c.y, c.z, 0.f, 0.f, r, g, bl, al},
    };
    memcpy(&mb->verts[mb->count], v, sizeof v);
    mb->count += 3;
}

static void pushQuadColor(MeshBuilder *mb, XrVector3f p0, XrVector3f p1, XrVector3f p2, XrVector3f p3,
                          float r, float g, float b, float a) {
    pushTri(mb, p0, p1, p2, r, g, b, a);
    pushTri(mb, p0, p2, p3, r, g, b, a);
}

static void pushBoxWorld(MeshBuilder *mb, XrVector3f center, XrVector3f ax, XrVector3f ay, XrVector3f az,
                         float hx, float hy, float hz, float r, float g, float b, float a) {
    XrVector3f dx = vScale(ax, hx), dy = vScale(ay, hy), dz = vScale(az, hz);
    XrVector3f p000 = vAdd(vAdd(vAdd(center, vScale(dx, -1)), vScale(dy, -1)), vScale(dz, -1));
    XrVector3f p100 = vAdd(vAdd(vAdd(center, dx), vScale(dy, -1)), vScale(dz, -1));
    XrVector3f p110 = vAdd(vAdd(vAdd(center, dx), dy), vScale(dz, -1));
    XrVector3f p010 = vAdd(vAdd(vAdd(center, vScale(dx, -1)), dy), vScale(dz, -1));
    XrVector3f p001 = vAdd(vAdd(vAdd(center, vScale(dx, -1)), vScale(dy, -1)), dz);
    XrVector3f p101 = vAdd(vAdd(vAdd(center, dx), vScale(dy, -1)), dz);
    XrVector3f p111 = vAdd(vAdd(vAdd(center, dx), dy), dz);
    XrVector3f p011 = vAdd(vAdd(vAdd(center, vScale(dx, -1)), dy), dz);

    pushQuadColor(mb, p001, p101, p111, p011, r, g, b, a);
    pushQuadColor(mb, p100, p000, p010, p110, r, g, b, a);
    pushQuadColor(mb, p000, p001, p011, p010, r, g, b, a);
    pushQuadColor(mb, p101, p100, p110, p111, r, g, b, a);
    pushQuadColor(mb, p011, p111, p110, p010, r, g, b, a);
    pushQuadColor(mb, p000, p100, p101, p001, r, g, b, a);
}

static void pushBeamWorld(MeshBuilder *mb, XrVector3f p0, XrVector3f p1, float halfThick,
                          float r, float g, float b, float a) {
    XrVector3f d = {p1.x - p0.x, p1.y - p0.y, p1.z - p0.z};
    float len = sqrtf(d.x * d.x + d.y * d.y + d.z * d.z);
    if (len < 1e-5f) return;
    XrVector3f dir = {d.x / len, d.y / len, d.z / len};
    XrVector3f up = fabsf(dir.y) > 0.9f ? (XrVector3f){1.f, 0.f, 0.f} : (XrVector3f){0.f, 1.f, 0.f};
    XrVector3f side = {
        dir.y * up.z - dir.z * up.y,
        dir.z * up.x - dir.x * up.z,
        dir.x * up.y - dir.y * up.x,
    };
    float sl = sqrtf(side.x * side.x + side.y * side.y + side.z * side.z);
    side = (XrVector3f){side.x / sl, side.y / sl, side.z / sl};
    XrVector3f perp = {
        side.y * dir.z - side.z * dir.y,
        side.z * dir.x - side.x * dir.z,
        side.x * dir.y - side.y * dir.x,
    };
    XrVector3f mid = {0.5f * (p0.x + p1.x), 0.5f * (p0.y + p1.y), 0.5f * (p0.z + p1.z)};
    pushBoxWorld(mb, mid, side, perp, dir, halfThick, halfThick, 0.5f * len, r, g, b, a);
}

static void pushBeamLocal(MeshBuilder *mb, float x0, float y0, float z0, float x1, float y1, float z1,
                          float halfThick, float r, float g, float b, float a) {
    pushBeamWorld(mb, localToWorld(x0, y0, z0), localToWorld(x1, y1, z1), halfThick, r, g, b, a);
}

static void pushCylinder(MeshBuilder *mb, XrVector3f baseCenter, XrVector3f axisDir,
                         XrVector3f orthoU, XrVector3f orthoV, float radius, float height,
                         int segs, float rTop, float gTop, float bTop, float rSide, float gSide, float bSide, float a) {
    XrVector3f topCenter = vAdd(baseCenter, vScale(axisDir, height));
    const float twoPi = 6.28318530718f;
    for (int i = 0; i < segs; i++) {
        float a0 = twoPi * i / segs;
        float a1 = twoPi * (i + 1) / segs;
        XrVector3f rad0 = vAdd(vScale(orthoU, cosf(a0) * radius), vScale(orthoV, sinf(a0) * radius));
        XrVector3f rad1 = vAdd(vScale(orthoU, cosf(a1) * radius), vScale(orthoV, sinf(a1) * radius));
        XrVector3f b0 = vAdd(baseCenter, rad0), b1 = vAdd(baseCenter, rad1);
        XrVector3f t0 = vAdd(topCenter, rad0), t1 = vAdd(topCenter, rad1);
        pushQuadColor(mb, b0, b1, t1, t0, rSide, gSide, bSide, a);
        pushTri(mb, topCenter, t0, t1, rTop, gTop, bTop, a);
    }
}

static void pushRingLocal(MeshBuilder *mb, float cx, float cy, float cz, float radius, int segs,
                          float thick, float r, float g, float b, float a) {
    const float twoPi = 6.28318530718f;
    for (int i = 0; i < segs; i++) {
        float a0 = twoPi * i / segs, a1 = twoPi * (i + 1) / segs;
        pushBeamLocal(mb,
                      cx + cosf(a0) * radius, cy, cz + sinf(a0) * radius,
                      cx + cosf(a1) * radius, cy, cz + sinf(a1) * radius,
                      thick, r, g, b, a);
    }
}

__attribute__((unused)) static void pushSphere(MeshBuilder *mb, XrVector3f center, XrVector3f ax, XrVector3f ay, XrVector3f az,
                       float radius, int slices, int stacks, float r, float g, float b, float a) {
    const float pi = 3.14159265359f;
    for (int st = 0; st < stacks; st++) {
        float p0 = -0.5f * pi + pi * st / stacks;
        float p1 = -0.5f * pi + pi * (st + 1) / stacks;
        float cp0 = cosf(p0), sp0 = sinf(p0);
        float cp1 = cosf(p1), sp1 = sinf(p1);
        float shade = 0.72f + 0.28f * (0.5f + 0.5f * sp1);
        for (int sl = 0; sl < slices; sl++) {
            float t0 = 2.f * pi * sl / slices;
            float t1 = 2.f * pi * (sl + 1) / slices;
            XrVector3f v00 = vAdd(center, vScale(vAdd(vAdd(vScale(ax, cp0 * cosf(t0)), vScale(az, cp0 * sinf(t0))), vScale(ay, sp0)), radius));
            XrVector3f v10 = vAdd(center, vScale(vAdd(vAdd(vScale(ax, cp0 * cosf(t1)), vScale(az, cp0 * sinf(t1))), vScale(ay, sp0)), radius));
            XrVector3f v11 = vAdd(center, vScale(vAdd(vAdd(vScale(ax, cp1 * cosf(t1)), vScale(az, cp1 * sinf(t1))), vScale(ay, sp1)), radius));
            XrVector3f v01 = vAdd(center, vScale(vAdd(vAdd(vScale(ax, cp1 * cosf(t0)), vScale(az, cp1 * sinf(t0))), vScale(ay, sp1)), radius));
            pushQuadColor(mb, v00, v10, v11, v01, r * shade, g * shade, b * shade, a);
        }
    }
}

// Flat outline and centre dot on a surface, used by the see-through fit check.
// Both windings are pushed so it shows whichever way the surface faces.
static void pushOutline(MeshBuilder *mb, XrVector3f center, XrVector3f ax, XrVector3f af, XrVector3f an,
                        float radius, float r, float g, float b) {
    const float w = 0.0009f;
    XrVector3f c = vAdd(center, vScale(an, 0.001f));
    XrVector3f in0 = vAdd(c, vScale(ax, radius - w)), out0 = vAdd(c, vScale(ax, radius + w));
    for (int k = 1; k <= 24; k++) {
        float a = (float)k * 6.2831853f / 24.f, ca = cosf(a), sa = sinf(a);
        XrVector3f in1  = vAdd(c, vAdd(vScale(ax, (radius - w) * ca), vScale(af, (radius - w) * sa)));
        XrVector3f out1 = vAdd(c, vAdd(vScale(ax, (radius + w) * ca), vScale(af, (radius + w) * sa)));
        pushQuadColor(mb, in0, out0, out1, in1, r, g, b, 1.0f);
        pushQuadColor(mb, in1, out1, out0, in0, r, g, b, 1.0f);
        in0 = in1; out0 = out1;
    }
    XrVector3f dx = vScale(ax, 0.0025f), df = vScale(af, 0.0025f);
    XrVector3f p0 = vAdd(c, vAdd(vScale(dx, -1.f), vScale(df, -1.f))), p1 = vAdd(c, vAdd(dx, vScale(df, -1.f)));
    XrVector3f p2 = vAdd(c, vAdd(dx, df)), p3 = vAdd(c, vAdd(vScale(dx, -1.f), df));
    pushQuadColor(mb, p0, p1, p2, p3, r, g, b, 1.0f);
    pushQuadColor(mb, p3, p2, p1, p0, r, g, b, 1.0f);
}

static void pushAtlasLabelQuad(MeshBuilder *mb, int slot, XrVector3f center, float halfW, float halfH) {
    if (mb->count + 6 > MAX_OVERLAY_VERTS) return;
    int col = slot % ATLAS_COLS, row = slot / ATLAS_COLS;
    float u0 = (float)col / ATLAS_COLS;
    float u1 = (float)(col + 1) / ATLAS_COLS;
    float v0 = (float)row / ATLAS_ROWS;
    float v1 = (float)(row + 1) / ATLAS_ROWS;

    XrVector3f o, tx, tu, tf;
    trimmedBasis(&o, &tx, &tu, &tf);
    (void)o;

    // Tilt 38 deg toward player so labels face downward-looking headset cleanly.
    const float tiltUp = 0.788f, tiltBack = 0.616f;
    XrVector3f rightVec = vScale(tx, halfW);
    XrVector3f upVec = vAdd(vScale(tu, halfH * tiltUp), vScale(tf, halfH * tiltBack));

    XrVector3f c0 = vAdd(vAdd(center, vScale(rightVec, -1.f)), vScale(upVec, -1.f));
    XrVector3f c1 = vAdd(vAdd(center, rightVec), vScale(upVec, -1.f));
    XrVector3f c2 = vAdd(vAdd(center, rightVec), upVec);
    XrVector3f c3 = vAdd(vAdd(center, vScale(rightVec, -1.f)), upVec);

    OverlayVertex q[6] = {
        {c0.x, c0.y, c0.z, u0, v1, 1.f, 1.f, 1.f, 1.f},
        {c1.x, c1.y, c1.z, u1, v1, 1.f, 1.f, 1.f, 1.f},
        {c2.x, c2.y, c2.z, u1, v0, 1.f, 1.f, 1.f, 1.f},
        {c0.x, c0.y, c0.z, u0, v1, 1.f, 1.f, 1.f, 1.f},
        {c2.x, c2.y, c2.z, u1, v0, 1.f, 1.f, 1.f, 1.f},
        {c3.x, c3.y, c3.z, u0, v0, 1.f, 1.f, 1.f, 1.f},
    };
    memcpy(&mb->verts[mb->count], q, sizeof q);
    mb->count += 6;
}

static void rebuildGeometryCache(void) {
    MeshBuilder mb = {g_cachedVerts, 0};

    XrVector3f o, tx, tu, tf;
    trimmedBasis(&o, &tx, &tu, &tf);
    (void)o;

    // Deck tangent & surface normal on the 20 deg sloped front panel.
    XrVector3f deckTanX = tx;
    XrVector3f deckTanF = vAdd(vScale(tf, CAB_SLOPE_COS), vScale(tu, CAB_SLOPE_SIN)); // up the slope
    XrVector3f deckNorm = vAdd(vScale(tu, CAB_SLOPE_COS), vScale(tf, -CAB_SLOPE_SIN));

    float fxC, fyC, fzC, fxS, fyS, fzS;
    deckPoint(0.f, CAB_SLOPE_LEN, 0.f, &fxC, &fyC, &fzC);
    deckPoint(0.f, CAB_SLOPE_SIDE, 0.f, &fxS, &fyS, &fzS);

    if (!g_seeThrough) {
        // Render exact Build123d Arcade2TV-XR console mesh (console-only by default, optional stand).
        pollCabinetXInput();

        float shellAlpha = (float)g_settings.opacity;
        if (shellAlpha < 0.15f) shellAlpha = 0.15f;
        if (shellAlpha > 1.0f) shellAlpha = 1.0f;
        // Keep interactive caps, joysticks, and plunger slightly crisper when translucent in passthrough
        float ctrlAlpha = (shellAlpha < 0.98f) ? fminf(1.0f, shellAlpha + 0.18f) : 1.0f;

        // 1a. Static console body, lid, trims, bezels, speakers, screws, jack plate, washers, plunger boss/flange
        for (uint32_t k = 0; k < CAB_MESH_STATIC_COUNT && mb.count < MAX_OVERLAY_VERTS; k++) {
            const CabMeshVert *mv = &g_cabMeshVerts[k];
            emitCadMeshVert(&mb.verts[mb.count++], o, tx, tu, tf,
                            mv->px, mv->py, mv->pz, mv->nx, mv->ny, mv->nz,
                            mv->r, mv->g, mv->b, mv->spec, 0.0f, shellAlpha);
        }

        // 1b. Pressable 2-piece button caps (combine DOCKALIGN_KEYS travel[i] and live XInput)
        for (uint32_t i = 0; i < CAB_MESH_BTN_COUNT; i++) {
            const CabBtnCapSlice *bc = &g_cabBtnCaps[i];
            float p = 0.0f;
            if (bc->ctrlIdx >= 0 && bc->ctrlIdx < CTRL_COUNT) {
                p = travel[bc->ctrlIdx];
                if (!g_keysLive && g_xiBtn[bc->ctrlIdx] > p) p = g_xiBtn[bc->ctrlIdx];
            }
            float disp = -bc->maxStrokeM * p;
            float dx = bc->nx * disp, dy = bc->ny * disp, dz = bc->nz * disp;
            for (uint32_t k = 0; k < bc->count && mb.count < MAX_OVERLAY_VERTS; k++) {
                const CabMeshVert *mv = &g_cabMeshVerts[bc->start + k];
                emitCadMeshVert(&mb.verts[mb.count++], o, tx, tu, tf,
                                mv->px + dx, mv->py + dy, mv->pz + dz,
                                mv->nx, mv->ny, mv->nz,
                                mv->r, mv->g, mv->b, mv->spec, p, ctrlAlpha);
            }
        }

        // 1c. Both short (58.5 mm / 2.30") ball-top joysticks with live 2-axis tilt
        const float maxTiltRad = 0.27925f; // 16 deg
        for (uint32_t s = 0; s < CAB_MESH_STICK_COUNT; s++) {
            const CabStickSlice *st = &g_cabSticks[s];
            float txAxis = g_xiStick[s][0];
            float tyAxis = g_xiStick[s][1];
            if (s == 1 && fabsf(travel[21] - travel[20]) > fabsf(txAxis))
                txAxis = travel[21] - travel[20];
            float roll  = -txAxis * maxTiltRad;
            float pitch =  tyAxis * maxTiltRad;
            float cr = cosf(roll), sr = sinf(roll);
            float cp = cosf(pitch), sp = sinf(pitch);
            for (uint32_t k = 0; k < st->count && mb.count < MAX_OVERLAY_VERTS; k++) {
                const CabMeshVert *mv = &g_cabMeshVerts[st->start + k];
                float rx = mv->px - st->px, ry = mv->py - st->py, rz = mv->pz - st->pz;
                float y1 = ry * cp - rz * sp, z1 = ry * sp + rz * cp;
                float x2 = rx * cr - y1 * sr, y2 = rx * sr + y1 * cr;
                float ny1 = mv->ny * cp - mv->nz * sp, nz1 = mv->ny * sp + mv->nz * cp;
                float nx2 = mv->nx * cr - ny1 * sr, ny2 = mv->nx * sr + ny1 * cr;
                emitCadMeshVert(&mb.verts[mb.count++], o, tx, tu, tf,
                                st->px + x2, st->py + y2, st->pz + z1,
                                nx2, ny2, nz1,
                                mv->r, mv->g, mv->b, mv->spec, 0.0f, ctrlAlpha);
            }
        }

        // 1d. Movable chrome plunger pull knob + extending steel rod (driven by DOCKALIGN_PULL)
        float plShiftZ = -0.068f * plungerTravel;
        for (uint32_t k = 0; k < CAB_MESH_PLUNGER_COUNT && mb.count < MAX_OVERLAY_VERTS; k++) {
            const CabMeshVert *mv = &g_cabMeshVerts[CAB_MESH_PLUNGER_START + k];
            emitCadMeshVert(&mb.verts[mb.count++], o, tx, tu, tf,
                            mv->px, mv->py, mv->pz + plShiftZ,
                            mv->nx, mv->ny, mv->nz,
                            mv->r, mv->g, mv->b, mv->spec, 0.0f, ctrlAlpha);
        }
        if (plungerTravel > 0.005f) {
            // Solid chrome shaft bridges the gap from the fixed flange to the pulled-out spring/knob!
            float rodLen = 0.005f + 0.068f * plungerTravel;
            XrVector3f rodBase = localToWorld(0.266f, -0.1385f, -0.2750f);
            pushCylinder(&mb, rodBase, vScale(tf, -1.f), tx, tu, 0.0055f, rodLen, 10,
                         0.80f, 0.83f, 0.88f, 0.62f, 0.66f, 0.72f, ctrlAlpha);
        }

        // 1e. Optional pedestal stand steel frame, splice-plate bolts, wheels, and clamp bars
        if (g_settings.showStand) {
            for (uint32_t k = 0; k < CAB_MESH_STAND_SOLID_COUNT && mb.count < MAX_OVERLAY_VERTS; k++) {
                const CabMeshVert *mv = &g_cabStandVerts[k];
                emitCadMeshVert(&mb.verts[mb.count++], o, tx, tu, tf,
                                mv->px, mv->py, mv->pz, mv->nx, mv->ny, mv->nz,
                                mv->r, mv->g, mv->b, mv->spec, 0.0f, shellAlpha);
            }
        }

        // 2. Subtle left & right sensor lock LED pips at raw captured grip poses.
        if (g_anchor.fromControllers) {
            pushBoxWorld(&mb, g_anchor.left,  g_anchor.axisX, g_anchor.axisU, g_anchor.axisF, 0.0045f, 0.0045f, 0.0045f, 0.14f, 0.88f, 0.62f, 0.95f);
            pushBoxWorld(&mb, g_anchor.right, g_anchor.axisX, g_anchor.axisU, g_anchor.axisF, 0.0045f, 0.0045f, 0.0045f, 0.98f, 0.50f, 0.24f, 0.95f);
        }
    } else {
        // See-through passthrough fit-check wireframe outlines (preserved from v1.13.x).
        const float edge = 0.0022f;
        const float er = 0.72f, eg = 0.76f, eb = 0.84f;
        pushBeamLocal(&mb, -CAB_HALF_W, CAB_SHELF_Y, CAB_REAR_Z,  CAB_HALF_W, CAB_SHELF_Y, CAB_REAR_Z, edge, er, eg, eb, 0.85f);
        pushBeamLocal(&mb, -CAB_HALF_W, CAB_SHELF_Y, CAB_CREASE_Z, CAB_HALF_W, CAB_SHELF_Y, CAB_CREASE_Z, edge, 0.82f, 0.86f, 0.94f, 0.92f);
        pushBeamLocal(&mb, -CAB_HALF_W, CAB_SHELF_Y, CAB_REAR_Z, -CAB_HALF_W, CAB_SHELF_Y, CAB_CREASE_Z, edge, er, eg, eb, 0.85f);
        pushBeamLocal(&mb,  CAB_HALF_W, CAB_SHELF_Y, CAB_REAR_Z,  CAB_HALF_W, CAB_SHELF_Y, CAB_CREASE_Z, edge, er, eg, eb, 0.85f);
        pushBeamLocal(&mb, -CAB_HALF_W, CAB_SHELF_Y, CAB_CREASE_Z, -CAB_HALF_W, fyS, fzS, edge, er, eg, eb, 0.90f);
        pushBeamLocal(&mb,  CAB_HALF_W, CAB_SHELF_Y, CAB_CREASE_Z,  CAB_HALF_W, fyS, fzS, edge, er, eg, eb, 0.90f);
        pushBeamLocal(&mb, -CAB_HALF_W, fyS, fzS, -0.192f, fyC, fzC, edge, 0.92f, 0.82f, 0.36f, 0.95f);
        pushBeamLocal(&mb, -0.192f,     fyC, fzC,  0.192f, fyC, fzC, edge, 0.92f, 0.82f, 0.36f, 0.95f);
        pushBeamLocal(&mb,  0.192f,     fyC, fzC,  CAB_HALF_W, fyS, fzS, edge, 0.92f, 0.82f, 0.36f, 0.95f);
        pushBeamLocal(&mb, -CAB_BODY_HALF_W, CAB_BODY_BOT_Y, fzS + 0.025f,  CAB_BODY_HALF_W, CAB_BODY_BOT_Y, fzS + 0.025f, edge, 0.28f, 0.36f, 0.55f, 0.70f);
        pushBeamLocal(&mb, -CAB_BODY_HALF_W, CAB_BODY_BOT_Y, fzS + 0.025f, -CAB_BODY_HALF_W, fyS - 0.004f, fzS + 0.012f, edge, 0.28f, 0.36f, 0.55f, 0.70f);
        pushBeamLocal(&mb,  CAB_BODY_HALF_W, CAB_BODY_BOT_Y, fzS + 0.025f,  CAB_BODY_HALF_W, fyS - 0.004f, fzS + 0.012f, edge, 0.28f, 0.36f, 0.55f, 0.70f);

        pushOutline(&mb, localToWorld(-0.079f, CAB_SHELF_Y, 0.0015f), tx, tf, tu, 0.047f, 0.20f, 0.95f, 0.45f);
        pushOutline(&mb, localToWorld( 0.079f, CAB_SHELF_Y, 0.0015f), tx, tf, tu, 0.047f, 0.20f, 0.95f, 0.45f);
        pushRingLocal(&mb, -0.079f, CAB_SHELF_Y + 0.002f, 0.0015f, 0.061f, 16, 0.0018f, 0.72f, 0.76f, 0.82f, 0.90f);
        pushRingLocal(&mb,  0.079f, CAB_SHELF_Y + 0.002f, 0.0015f, 0.061f, 16, 0.0018f, 0.72f, 0.76f, 0.82f, 0.90f);
        for (int side = -1; side <= 1; side += 2) {
            float dx = side * 0.1975f;
            pushBeamLocal(&mb, dx - 0.040f, CAB_SHELF_Y + 0.001f, -0.0415f, dx + 0.040f, CAB_SHELF_Y + 0.001f, -0.0415f, 0.0016f, 0.45f, 0.52f, 0.68f, 0.75f);
            pushBeamLocal(&mb, dx - 0.040f, CAB_SHELF_Y + 0.001f,  0.065f, dx + 0.040f, CAB_SHELF_Y + 0.001f,  0.065f, 0.0016f, 0.45f, 0.52f, 0.68f, 0.75f);
            pushBeamLocal(&mb, dx - 0.040f, CAB_SHELF_Y + 0.001f, -0.0415f, dx - 0.040f, CAB_SHELF_Y + 0.001f,  0.065f, 0.0016f, 0.45f, 0.52f, 0.68f, 0.75f);
            pushBeamLocal(&mb, dx + 0.040f, CAB_SHELF_Y + 0.001f, -0.0415f, dx + 0.040f, CAB_SHELF_Y + 0.001f,  0.065f, 0.0016f, 0.45f, 0.52f, 0.68f, 0.75f);
        }

        if (g_anchor.fromControllers) {
            pushBoxWorld(&mb, g_anchor.left,  g_anchor.axisX, g_anchor.axisU, g_anchor.axisF, 0.0045f, 0.0045f, 0.0045f, 0.14f, 0.88f, 0.62f, 0.95f);
            pushBoxWorld(&mb, g_anchor.right, g_anchor.axisX, g_anchor.axisU, g_anchor.axisF, 0.0045f, 0.0045f, 0.0045f, 0.98f, 0.50f, 0.24f, 0.95f);
        }

        float tx0, ty0, tz0;
        deckPoint(0.f, 0.1205f, 0.f, &tx0, &ty0, &tz0);
        pushOutline(&mb, localToWorld(tx0, ty0, tz0), deckTanX, deckTanF, deckNorm, 0.0381f, 0.20f, 0.95f, 0.45f);
        const float stickXs[2] = {-0.244f, 0.120f};
        const float stickSs[2] = {0.101f, 0.098f};
        for (int i = 0; i < 2; i++) {
            float sx, sy, sz;
            deckPoint(stickXs[i], stickSs[i], 0.f, &sx, &sy, &sz);
            pushOutline(&mb, localToWorld(sx, sy, sz), deckTanX, deckTanF, deckNorm, 0.024f, 0.20f, 0.95f, 0.45f);
        }
        for (int i = 0; i < 20; i++) {
            const ControlDef *c = &kControls[i];
            if (c->kind != KIND_TOP_BUTTON) continue;
            float bx, by, bz;
            deckPoint(c->x, c->sOrZ, 0.f, &bx, &by, &bz);
            pushOutline(&mb, localToWorld(bx, by, bz), deckTanX, deckTanF, deckNorm, 0.0165f, 0.20f, 0.95f, 0.45f);
        }
        float shaft = .050f + .068f * plungerTravel;
        XrVector3f plBase = localToWorld(0.270f, -0.142f, fzS);
        pushCylinder(&mb, plBase, vScale(tf, -1.f), tx, tu, 0.006f, shaft, 8,
                     0.75f, 0.78f, 0.84f, 0.62f, 0.65f, 0.70f, 0.95f);
        pushCylinder(&mb, vAdd(plBase, vScale(tf, -shaft)), vScale(tf, -1.f), tx, tu, 0.016f, 0.012f, 10,
                     0.85f, 0.88f, 0.94f, 0.58f, 0.62f, 0.68f, 0.95f);
    }

    // 3. Label anchors & leader stems for active VPX wheel bindings (same organized rows in both modes!).
    XrVector3f labelAnchors[CTRL_COUNT];
    for (int i = 0; i < CTRL_COUNT; i++) {
        const ControlDef *c = &kControls[i];
        bool active = (g_ctrlLabels[i][0] != 0);
        XrVector3f capPos = {0};

        if (c->kind == KIND_TOP_BUTTON) {
            float bx, by, bz;
            deckPoint(c->x, c->sOrZ, 0.f, &bx, &by, &bz);
            capPos = vAdd(localToWorld(bx, by, bz), vScale(deckNorm, 0.009f));
        } else if (c->kind == KIND_SIDE_LEFT || c->kind == KIND_SIDE_RIGHT) {
            float dirSign = (c->kind == KIND_SIDE_LEFT) ? -1.f : 1.f;
            XrVector3f outAxis = vScale(tx, dirSign);
            capPos = vAdd(localToWorld(c->x, c->ySide, c->sOrZ), vScale(outAxis, 0.0085f));
        } else {
            // Tape-verified 58.5 mm / 2.30 in ball-top height along deck normal!
            float sx, sy, sz;
            deckPoint(c->x, c->sOrZ, 0.f, &sx, &sy, &sz);
            capPos = vAdd(localToWorld(sx, sy, sz), vScale(deckNorm, 0.0585f));
        }

        XrVector3f lblPos = vAdd(capPos, vScale(tu, c->labelLift));
        lblPos = vAdd(lblPos, vScale(tx, c->labelXOff));
        lblPos = vAdd(lblPos, vScale(tf, c->labelZOff));
        if(i>=4 && i<20){
            int k=(i-4)%8;
            float bank=i<12?-.157f:.210f;
            float x=bank+(k<6?(k%3-1)*.090f:(k==6?-.045f:.045f));
            if(k<3)lblPos=localToWorld(x,.080f,-.121f);
            else if(k<6)lblPos=localToWorld(x,.044f,-.148f);
            else lblPos=localToWorld(x,-.072f,-.287f);
        }else if(i==2 || i==3)lblPos=localToWorld(i==2?-.086f:.086f,.104f,-.074f);
        else if(i>=20)lblPos=localToWorld(.030f,i==20?.074f:.036f,i==20?-.136f:-.163f);
        labelAnchors[i] = lblPos;

        if (active) {
            XrVector3f stemEnd = vAdd(lblPos, vScale(tu, -0.012f));
            pushBeamWorld(&mb, capPos, stemEnd, 0.0007f, 0.78f, 0.68f, 0.98f, 0.92f);
        }
    }

    g_cachedOpaque = mb.count;
    // Translucent clear acrylic front panel on the optional pedestal stand
    if (!g_seeThrough && g_settings.showStand) {
        float glassAlpha = 0.26f * (float)g_settings.opacity;
        for (uint32_t k = 0; k < CAB_MESH_STAND_GLASS_COUNT && mb.count < MAX_OVERLAY_VERTS; k++) {
            const CabMeshVert *mv = &g_cabStandVerts[CAB_MESH_STAND_GLASS_START + k];
            emitCadMeshVert(&mb.verts[mb.count++], o, tx, tu, tf,
                            mv->px, mv->py, mv->pz, mv->nx, mv->ny, mv->nz,
                            mv->r, mv->g, mv->b, mv->spec, 0.0f, glassAlpha);
        }
    }
    g_cachedTrans = mb.count - g_cachedOpaque;

    // 8. Stereo label quads from the single shared atlas (only controls active on the VPX wheel).
    g_cachedAtlasOff = mb.count;
    for (int i = 0; i < CTRL_COUNT; i++) {
        if (!g_ctrlLabels[i][0]) continue;
        pushAtlasLabelQuad(&mb, i, labelAnchors[i], 0.040f, 0.014f);
    }

    g_cachedAtlasCount = mb.count - g_cachedAtlasOff;
    g_cachedTotal = mb.count;
    g_meshDirty = false;
}

static Mat4 buildEyeMVP(const XrView *view) {
    float qx = view->pose.orientation.x, qy = view->pose.orientation.y;
    float qz = view->pose.orientation.z, qw = view->pose.orientation.w;
    float rx[3] = {1.f - 2.f * (qy * qy + qz * qz), 2.f * (qx * qy + qz * qw), 2.f * (qx * qz - qy * qw)};
    float ry[3] = {2.f * (qx * qy - qz * qw), 1.f - 2.f * (qx * qx + qz * qz), 2.f * (qy * qz + qx * qw)};
    float rz[3] = {2.f * (qx * qz + qy * qw), 2.f * (qy * qz - qx * qw), 1.f - 2.f * (qx * qx + qy * qy)};
    float px = view->pose.position.x, py = view->pose.position.y - panelHeightOffset, pz = view->pose.position.z;

    Mat4 V = {{
        {rx[0], ry[0], rz[0], 0.f},
        {rx[1], ry[1], rz[1], 0.f},
        {rx[2], ry[2], rz[2], 0.f},
        {-(px * rx[0] + py * rx[1] + pz * rx[2]),
         -(px * ry[0] + py * ry[1] + pz * ry[2]),
         -(px * rz[0] + py * rz[1] + pz * rz[2]), 1.f},
    }};

    float tanL = tanf(view->fov.angleLeft), tanR = tanf(view->fov.angleRight);
    float tanD = tanf(view->fov.angleDown), tanU = tanf(view->fov.angleUp);
    float w = tanR - tanL, h = tanU - tanD;
    const float zNear = 0.05f, zFar = 10.0f;

    Mat4 P = {{
        {2.f / w, 0.f, 0.f, 0.f},
        {0.f, 2.f / h, 0.f, 0.f},
        {(tanR + tanL) / w, (tanU + tanD) / h, -zFar / (zFar - zNear), -1.f},
        {0.f, 0.f, -(zFar * zNear) / (zFar - zNear), 0.f},
    }};

    Mat4 MVP = {0};
    for (int r = 0; r < 4; r++) {
        for (int c = 0; c < 4; c++) {
            MVP.m[r][c] = V.m[r][0] * P.m[0][c] + V.m[r][1] * P.m[1][c] +
                          V.m[r][2] * P.m[2][c] + V.m[r][3] * P.m[3][c];
        }
    }
    return MVP;
}

static bool renderEyeImage(uint32_t imageIndex) {
    if (g_atlasVersion != g_labelVersion || !g_atlasSrv) {
        if (!rebuildLabelAtlas()) return false;
    }

    ID3DDeviceContextState *prevState = NULL;
    ID3D11DeviceContext1_SwapDeviceContextState(g_context1, g_contextState, &prevState);

    D3D11_MAPPED_SUBRESOURCE mapped;
    if (g_meshDirty) {
        rebuildGeometryCache();
        if (!g_cachedTotal) {
            ID3D11DeviceContext1_SwapDeviceContextState(g_context1, prevState, NULL);
            safeRelease(&prevState);
            return false;
        }
        if (SUCCEEDED(ID3D11DeviceContext_Map(g_context, (ID3D11Resource *)g_vb, 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped))) {
            memcpy(mapped.pData, g_cachedVerts, g_cachedTotal * sizeof(OverlayVertex));
            ID3D11DeviceContext_Unmap(g_context, (ID3D11Resource *)g_vb, 0);
        } else {
            g_meshDirty=true;
            ID3D11DeviceContext1_SwapDeviceContextState(g_context1, prevState, NULL);
            safeRelease(&prevState);
            return false;
        }
    }

    D3D11_VIEWPORT vp = {0.f, 0.f, (float)g_eyeWidth, (float)g_eyeHeight, 0.f, 1.f};
    UINT stride = (UINT)sizeof(OverlayVertex), offset = 0;
    float blendFactor[4] = {0.f, 0.f, 0.f, 0.f};

    ID3D11DeviceContext_RSSetViewports(g_context, 1, &vp);
    ID3D11DeviceContext_RSSetState(g_context, g_rs);
    ID3D11DeviceContext_OMSetBlendState(g_context, g_blend, blendFactor, 0xFFFFFFFFu);
    ID3D11DeviceContext_IASetInputLayout(g_context, g_layout);
    ID3D11DeviceContext_IASetVertexBuffers(g_context, 0, 1, &g_vb, &stride, &offset);
    ID3D11DeviceContext_IASetPrimitiveTopology(g_context, D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    ID3D11DeviceContext_VSSetShader(g_context, g_vs, NULL, 0);
    ID3D11DeviceContext_VSSetConstantBuffers(g_context, 0, 1, &g_cb);
    ID3D11DeviceContext_PSSetSamplers(g_context, 0, 1, &g_sampler);

    const float clearColor[4] = {0.f, 0.f, 0.f, 0.f};
    for (uint32_t eye = 0; eye < 2; eye++) {
        ID3D11RenderTargetView *rtv = g_rtvs[imageIndex][eye];
        ID3D11DeviceContext_ClearRenderTargetView(g_context, rtv, clearColor);
        ID3D11DeviceContext_ClearDepthStencilView(g_context, g_dsv, D3D11_CLEAR_DEPTH, 1.0f, 0);
        ID3D11DeviceContext_OMSetRenderTargets(g_context, 1, &rtv, g_dsv);

        Mat4 mvp = buildEyeMVP(&g_views[eye]);
        if (SUCCEEDED(ID3D11DeviceContext_Map(g_context, (ID3D11Resource *)g_cb, 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped))) {
            memcpy(mapped.pData, &mvp, sizeof mvp);
            ID3D11DeviceContext_Unmap(g_context, (ID3D11Resource *)g_cb, 0);
        } else {
            ID3D11DeviceContext1_SwapDeviceContextState(g_context1,prevState,NULL);
            safeRelease(&prevState);
            return false;
        }

        ID3D11DeviceContext_PSSetShader(g_context, g_psColor, NULL, 0);
        if (g_cachedOpaque) {
            if (!g_seeThrough && g_settings.opacity < 0.98 && g_blendDepthOnly) {
                // Depth pre-pass prevents internal back-face bleed on translucent multi-part CAD geometry.
                ID3D11DeviceContext_OMSetBlendState(g_context, g_blendDepthOnly, blendFactor, 0xFFFFFFFFu);
                ID3D11DeviceContext_OMSetDepthStencilState(g_context, g_dssWrite, 0);
                ID3D11DeviceContext_Draw(g_context, g_cachedOpaque, 0);
                ID3D11DeviceContext_OMSetBlendState(g_context, g_blend, blendFactor, 0xFFFFFFFFu);
                ID3D11DeviceContext_Draw(g_context, g_cachedOpaque, 0);
            } else {
                ID3D11DeviceContext_OMSetDepthStencilState(g_context, g_dssWrite, 0);
                ID3D11DeviceContext_Draw(g_context, g_cachedOpaque, 0);
            }
        }
        if (g_cachedTrans) {
            ID3D11DeviceContext_OMSetDepthStencilState(g_context, g_dssNoWrite, 0);
            ID3D11DeviceContext_Draw(g_context, g_cachedTrans, g_cachedOpaque);
        }
        if (g_atlasSrv && g_cachedAtlasCount) {
            ID3D11DeviceContext_OMSetDepthStencilState(g_context, g_dssNoWrite, 0);
            ID3D11DeviceContext_PSSetShader(g_context, g_psTex, NULL, 0);
            ID3D11DeviceContext_PSSetShaderResources(g_context, 0, 1, &g_atlasSrv);
            ID3D11DeviceContext_Draw(g_context, g_cachedAtlasCount, g_cachedAtlasOff);
        }
    }

    ID3D11DeviceContext1_SwapDeviceContextState(g_context1, prevState, NULL);
    safeRelease(&prevState);
    return true;
}

const XrFrameEndInfo *cabinetXrPrepareFrame(XrSession session,const XrFrameEndInfo *frameEndInfo,
                           bool shouldRender,bool wheelActive,CabinetFrame *out) {
    if (!frameEndInfo || !shouldRender || !wheelActive || !g_settings.enabled ||
        session != g_session || !g_viewsValid || g_viewCount < 2 ||
        g_viewSpace == XR_NULL_HANDLE || frameEndInfo->displayTime != g_viewTime ||
        !frameEndInfo->layers || !frameEndInfo->layerCount || frameEndInfo->layerCount >= MAX_LAYERS_OUT)
        return frameEndInfo;
    if (!g_xrReady && !g_sessionInitTried)ensureSessionResources();
    if (!g_d3dReady || !g_xrReady || frameEndInfo->layerCount >= g_maxLayerCount)return frameEndInfo;
    if ((!g_anchor.valid || g_anchor.space != g_viewSpace) && !placeCabinetPreview()) return frameEndInfo;
    if (!g_seeThrough) pollCabinetXInput();

    // A timed-out image is still acquired. Retry the same wait next frame.
    // Never stall VPX waiting for this optional overlay.
    if(!imagePending){
        XrSwapchainImageAcquireInfo acq={XR_TYPE_SWAPCHAIN_IMAGE_ACQUIRE_INFO};
        if(g_acquireImage(g_swapchain,&acq,&pendingImage)!=XR_SUCCESS)return frameEndInfo;
        imagePending=true;
    }
    XrSwapchainImageWaitInfo wait={XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO};
    wait.timeout=0;
    XrResult waited=g_waitImage(g_swapchain,&wait);
    if(waited==XR_TIMEOUT_EXPIRED)return frameEndInfo;
    if(waited!=XR_SUCCESS){
        g_xrReady=false;
        cabLog("VR cabinet paused until session restart. Swapchain wait failed.");
        return frameEndInfo;
    }
    bool drawn=pendingImage<g_imageCount && renderEyeImage(pendingImage);
    XrSwapchainImageReleaseInfo rel={XR_TYPE_SWAPCHAIN_IMAGE_RELEASE_INFO};
    if(g_releaseImage(g_swapchain,&rel)!=XR_SUCCESS){
        g_xrReady=false;
        cabLog("VR cabinet paused until session restart. Swapchain release failed.");
        return frameEndInfo;
    }
    imagePending=false;
    if(!drawn)return frameEndInfo;

    XrCompositionLayerProjectionView *projViews=out->views;
    for (uint32_t i = 0; i < 2; i++) {
        projViews[i] = (XrCompositionLayerProjectionView){XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW};
        projViews[i].pose = g_views[i].pose;
        projViews[i].fov = g_views[i].fov;
        projViews[i].subImage.swapchain = g_swapchain;
        projViews[i].subImage.imageRect.offset.x = 0;
        projViews[i].subImage.imageRect.offset.y = 0;
        projViews[i].subImage.imageRect.extent.width = (int32_t)g_eyeWidth;
        projViews[i].subImage.imageRect.extent.height = (int32_t)g_eyeHeight;
        projViews[i].subImage.imageArrayIndex = i;
    }

    XrCompositionLayerProjection overlayLayer = {XR_TYPE_COMPOSITION_LAYER_PROJECTION};
    overlayLayer.layerFlags = XR_COMPOSITION_LAYER_BLEND_TEXTURE_SOURCE_ALPHA_BIT;
    overlayLayer.space = g_viewSpace;
    overlayLayer.viewCount = 2;
    overlayLayer.views = projViews;

    const XrCompositionLayerBaseHeader **layers=out->layers;
    for (uint32_t i = 0; i < frameEndInfo->layerCount; i++) {
        layers[i] = frameEndInfo->layers[i];
    }
    out->overlay=overlayLayer;
    layers[frameEndInfo->layerCount] = (const XrCompositionLayerBaseHeader *)&out->overlay;

    XrFrameEndInfo augmented = *frameEndInfo;
    augmented.layerCount = frameEndInfo->layerCount + 1;
    augmented.layers = layers;
    out->info=augmented;
    return &out->info;
}
