#pragma once

#include <stdbool.h>
#include <stdint.h>
#include <openxr/openxr.h>

// Apply once to all model positions, never to measured grips or VPX.
static inline XrVector3f cabinetDisplayPosition(XrVector3f p,XrVector3f forward){
    p.x-=0.0127f*forward.x;
    p.z-=0.0127f*forward.z;
    return p;
}
static inline XrVector3f cabinetPreviewPosition(XrVector3f center,XrVector3f forward){
    center.x+=0.60f*forward.x;
    center.z+=0.60f*forward.z;
    center.y-=0.42f;
    return cabinetDisplayPosition(center,forward);
}

typedef struct {
    bool valid;
    bool fromControllers;
    XrSpace space;
    XrVector3f left;
    XrVector3f right;
    XrVector3f midpoint;
    XrVector3f axisX; // Player's right (unit horizontal)
    XrVector3f axisU; // Gravity up (0, 1, 0)
    XrVector3f axisF; // Forward away from player (U x X)
    double span;
} CabinetAnchor;

typedef struct {
    bool enabled;
    double trimRight;
    double trimForward;
    double trimUp;
    double trimYawDeg;
    double opacity;
    bool showStand;
} CabinetSettings;

// primary is A (right) or X (left), secondary is B or Y. menu exists on the left only.
typedef struct {
    float trigger, squeeze, stickX, stickY;
    bool stickClick, primary, secondary, menu;
} CabinetHandInput;

#define MAX_LAYERS_OUT 16
typedef struct {
    XrCompositionLayerProjectionView views[2];
    XrCompositionLayerProjection overlay;
    const XrCompositionLayerBaseHeader *layers[MAX_LAYERS_OUT];
    XrFrameEndInfo info;
} CabinetFrame;

#ifdef DOCKALIGN_NO_CABINET_XR
static inline void cabinetXrResetAll(void) {}
static inline void cabinetXrConfigure(const wchar_t *profilePath, const char *logPathUtf8OrNull) { (void)profilePath; (void)logPathUtf8OrNull; }
static inline void cabinetXrSetLogPath(const wchar_t *logPath) { (void)logPath; }
static inline void cabinetXrReloadConfig(void) {}
static inline void cabinetXrSyncEnvFlag(void) {}
static inline bool cabinetXrIsEnabled(void) { return false; }
static inline void cabinetXrOnCreateSession(XrInstance instance, XrSystemId systemId, XrSession session, const XrSessionCreateInfo *createInfo, PFN_xrGetInstanceProcAddr nextProc) { (void)instance; (void)systemId; (void)session; (void)createInfo; (void)nextProc; }
static inline void cabinetXrOnDestroySession(XrSession session) { (void)session; }
static inline void cabinetXrOnDestroyInstance(XrInstance instance) { (void)instance; }
static inline void cabinetXrUpdateViews(XrSpace space, XrTime displayTime, uint32_t viewCount, const XrView *views, bool viewsValid) { (void)space; (void)displayTime; (void)viewCount; (void)views; (void)viewsValid; }
static inline void cabinetXrSetAnchor(const CabinetAnchor *anchor) { (void)anchor; }
static inline void cabinetXrSetControllers(XrSpace space, const XrPosef *left, const XrPosef *right) { (void)space; (void)left; (void)right; }
static inline void cabinetXrSetControllerInputs(const CabinetHandInput *left, const CabinetHandInput *right) { (void)left; (void)right; }
static inline void cabinetXrClearAnchor(void) {}
static inline bool cabinetXrHasAnchor(void) { return false; }
static inline const CabinetAnchor *cabinetXrGetAnchor(void) { return NULL; }
static inline int cabinetXrQueryLabel(const char *id, wchar_t *out, int cap) { (void)id; if (out && cap > 0) out[0] = 0; return 0; }
static inline const XrFrameEndInfo *cabinetXrPrepareFrame(XrSession s,const XrFrameEndInfo *f,bool render,bool wheel,CabinetFrame *out){
    (void)s;(void)render;(void)wheel;(void)out;return f;
}
#else
void cabinetXrResetAll(void);
void cabinetXrConfigure(const wchar_t *profilePath, const char *logPathUtf8OrNull);
void cabinetXrSetLogPath(const wchar_t *logPath);
void cabinetXrReloadConfig(void);
void cabinetXrSyncEnvFlag(void);
bool cabinetXrIsEnabled(void);

void cabinetXrOnCreateSession(XrInstance instance, XrSystemId systemId, XrSession session,
                              const XrSessionCreateInfo *createInfo, PFN_xrGetInstanceProcAddr nextProc);
void cabinetXrOnDestroySession(XrSession session);
void cabinetXrOnDestroyInstance(XrInstance instance);

void cabinetXrUpdateViews(XrSpace space, XrTime displayTime, uint32_t viewCount,
                          const XrView *views, bool viewsValid);
void cabinetXrSetAnchor(const CabinetAnchor *anchor);
// Grip poses of the Quest controllers in the view space of the same frame, or
// NULL for one that has no valid pose. Drawn as models in the games list.
void cabinetXrSetControllers(XrSpace space, const XrPosef *left, const XrPosef *right);
// What each Quest controller's controls are doing, for the moving parts of its model.
void cabinetXrSetControllerInputs(const CabinetHandInput *left, const CabinetHandInput *right);
void cabinetXrClearAnchor(void);
bool cabinetXrHasAnchor(void);
const CabinetAnchor *cabinetXrGetAnchor(void);
__declspec(dllexport) int cabinetXrQueryLabel(const char *id, wchar_t *out, int cap);

const XrFrameEndInfo *cabinetXrPrepareFrame(XrSession session,const XrFrameEndInfo *info,
    bool shouldRender,bool wheelActive,CabinetFrame *out);
#endif
