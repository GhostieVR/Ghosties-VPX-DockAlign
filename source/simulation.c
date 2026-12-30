#include <stdbool.h>
#define COBJMACROS
#define XR_USE_GRAPHICS_API_D3D11
#include <assert.h>
#include <math.h>
#include <d3d11.h>
#include <openxr/openxr_loader_negotiation.h>
#include <openxr/openxr_platform.h>
#include <stdio.h>
#include <string.h>
#include <windows.h>
#define EXPORT __declspec(dllexport)
#define OK(x)                                                                                                \
    do {                                                                                                     \
        XrResult code = (x);                                                                                 \
        if (code != XR_SUCCESS) {                                                                            \
            fprintf(stderr, "%s failed %d\n", #x, code);                                                     \
            exit(2);                                                                                         \
        }                                                                                                    \
    } while (0)

typedef struct {
    XrVector3f p[2];
    int tracked, held;
    int forceSkipRender,timeoutOnce,acquires,releases,checkPixels,lookDown;
    int checkAlignmentAccent;
    int queueSpaceReset,queueFocus,localReset,earlyReset;
    double disparity,centerY[2];
    XrTime displayTimeOverride;
    int lastLayerCount;
    XrStructureType lastLayerType;
    XrCompositionLayerFlags lastLayerFlags;
    uint32_t lastLayerViewCount;
    // Where the headset sits in the room origin. Angle of the line between the eyes.
    float headX,headZ,headYaw;
    int vibrations;
} Input;
#ifdef MOCK
static Input input;
static ID3D11Device *mockD3d = NULL;
static ID3D11Texture2D *mockSwapTex[2] = {NULL, NULL};
static uint32_t mockSwapW = 0, mockSwapH = 0;
EXPORT Input *poses(void) { return &input; }
static XrResult XRAPI_CALL extensions(const char *name, uint32_t cap, uint32_t *count,
                                      XrExtensionProperties *props) {
#ifdef NO_HEADSET
    *count = 1;
    if (cap && props) {
        strcpy(props->extensionName, "XR_KHR_D3D11_enable");
        props->extensionVersion = 1;
    }
#else
    *count = 0;
#endif
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL create(const XrInstanceCreateInfo *i, XrInstance *instance) {
    *instance = (XrInstance)101;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL destroy(XrInstance i) { return XR_SUCCESS; }
static XrResult XRAPI_CALL destroySpace(XrSpace s) { return XR_SUCCESS; }
static XrResult XRAPI_CALL destroySession(XrSession s) { return XR_SUCCESS; }
static XrResult XRAPI_CALL resultText(XrInstance i,XrResult r,char *out) {
    snprintf(out,XR_MAX_RESULT_STRING_SIZE,"Mock result %d",(int)r);
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL systemId(XrInstance i, const XrSystemGetInfo *info, XrSystemId *id) {
#ifdef NO_HEADSET
    *id = XR_NULL_SYSTEM_ID;
#else
    *id = 1;
#endif
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL properties(XrInstance i, XrInstanceProperties *props) {
    strcpy(props->runtimeName, "DockAlign test runtime");
    props->runtimeVersion = XR_MAKE_VERSION(1, 0, 0);
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL attach(XrSession s, const XrSessionActionSetsAttachInfo *info) {
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL syncActions(XrSession s, const XrActionsSyncInfo *info) { return XR_SUCCESS; }
static XrResult XRAPI_CALL session(XrInstance i, const XrSessionCreateInfo *ci, XrSession *s) {
    (void)i;
    mockD3d = NULL;
    if (ci) {
        const XrBaseInStructure *ext = (const XrBaseInStructure *)ci->next;
        while (ext) {
            if (ext->type == XR_TYPE_GRAPHICS_BINDING_D3D11_KHR) {
                mockD3d = ((const XrGraphicsBindingD3D11KHR *)ext)->device;
                break;
            }
            ext = ext->next;
        }
    }
    *s = (XrSession)4;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL getSysProps(XrInstance i, XrSystemId id, XrSystemProperties *p) {
    (void)i; (void)id;
    p->graphicsProperties.maxLayerCount = 16;
    p->graphicsProperties.maxSwapchainImageWidth = 4096;
    p->graphicsProperties.maxSwapchainImageHeight = 4096;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL enumViewConfigs(XrInstance i, XrSystemId id, XrViewConfigurationType t,
                                           uint32_t cap, uint32_t *cnt, XrViewConfigurationView *views) {
    (void)i; (void)id; (void)t;
    *cnt = 2;
    if (cap >= 2 && views) {
        for (int k = 0; k < 2; k++) {
            views[k].recommendedImageRectWidth = 1024;
            views[k].recommendedImageRectHeight = 1024;
            views[k].maxImageRectWidth = 4096;
            views[k].maxImageRectHeight = 4096;
            views[k].recommendedSwapchainSampleCount = 1;
            views[k].maxSwapchainSampleCount = 1;
        }
    }
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL enumSwapFmts(XrSession s, uint32_t cap, uint32_t *cnt, int64_t *fmts) {
    (void)s;
    *cnt = 2;
    if (cap >= 2 && fmts) {
        fmts[0] = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
        fmts[1] = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
    }
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL createSwap(XrSession s, const XrSwapchainCreateInfo *ci, XrSwapchain *out) {
    (void)s;
    mockSwapW = ci->width;
    mockSwapH = ci->height;
    for (int k = 0; k < 2; k++) {
        if (mockSwapTex[k]) { ID3D11Texture2D_Release(mockSwapTex[k]); mockSwapTex[k] = NULL; }
        if (mockD3d) {
            D3D11_TEXTURE2D_DESC td = {0};
            td.Width = ci->width;
            td.Height = ci->height;
            td.MipLevels = 1;
            td.ArraySize = ci->arraySize;
            td.Format = (DXGI_FORMAT)ci->format;
            td.SampleDesc.Count = 1;
            td.Usage = D3D11_USAGE_DEFAULT;
            td.BindFlags = D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE;
            ID3D11Device_CreateTexture2D(mockD3d, &td, NULL, &mockSwapTex[k]);
        }
    }
    *out = (XrSwapchain)99;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL enumSwapImages(XrSwapchain sc, uint32_t cap, uint32_t *cnt, XrSwapchainImageBaseHeader *imgs) {
    (void)sc;
    *cnt = 2;
    if (cap >= 2 && imgs) {
        XrSwapchainImageD3D11KHR *d = (XrSwapchainImageD3D11KHR *)imgs;
        d[0].texture = mockSwapTex[0];
        d[1].texture = mockSwapTex[1];
    }
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL acqSwap(XrSwapchain sc, const XrSwapchainImageAcquireInfo *ai, uint32_t *idx) {
    (void)sc; (void)ai; input.acquires++; *idx = 0; return XR_SUCCESS;
}
static XrResult XRAPI_CALL waitSwap(XrSwapchain sc, const XrSwapchainImageWaitInfo *wi) {
    (void)sc; assert(wi->timeout==0); if(input.timeoutOnce){input.timeoutOnce=0;return XR_TIMEOUT_EXPIRED;} return XR_SUCCESS;
}
// Test-only readback verifies actual stereo output, including transparent
// background and horizontal disparity. Submission metadata alone can pass
// when a shader, view transform or render target is broken.
static void verifyStereo(void){
    ID3D11DeviceContext *ctx=NULL;
    ID3D11Device_GetImmediateContext(mockD3d,&ctx);
    D3D11_TEXTURE2D_DESC d;
    ID3D11Texture2D_GetDesc(mockSwapTex[0],&d);
    assert(d.ArraySize==2);
    d.Usage=D3D11_USAGE_STAGING;d.BindFlags=0;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;d.MiscFlags=0;
    ID3D11Texture2D *copy=NULL;
    assert(SUCCEEDED(ID3D11Device_CreateTexture2D(mockD3d,&d,NULL,&copy)));
    ID3D11DeviceContext_CopyResource(ctx,(ID3D11Resource*)copy,(ID3D11Resource*)mockSwapTex[0]);
    double center[2];
    for(UINT eye=0;eye<2;eye++){
        D3D11_MAPPED_SUBRESOURCE map;
        assert(SUCCEEDED(ID3D11DeviceContext_Map(ctx,(ID3D11Resource*)copy,eye,D3D11_MAP_READ,0,&map)));
        double sum=0,vertical=0;unsigned count=0,mint=0;
        for(UINT y=0;y<d.Height;y++){
            unsigned char *row=(unsigned char*)map.pData+y*map.RowPitch;
            for(UINT x=0;x<d.Width;x++){
                const unsigned char *p=row+x*4;
                if(!p[3])continue;
                sum+=x;vertical+=y;count++;
                if(p[1]>=210 && p[0]<155 && p[1]-p[2]>=16 && p[2]-p[0]>=28)mint++;
            }
        }
        assert(count>100 && count<d.Width*d.Height/2);
        if(input.checkAlignmentAccent)assert(mint>12);
        // Save the actual mock eye target for visual inspection. The test
        // runtime exposes RGBA8, while a Windows bitmap stores BGRA8.
        BITMAPFILEHEADER file={0};BITMAPINFOHEADER info={0};
        file.bfType=0x4d42;file.bfOffBits=sizeof file+sizeof info;
        file.bfSize=file.bfOffBits+4*d.Width*d.Height;
        info.biSize=sizeof info;info.biWidth=d.Width;info.biHeight=-(LONG)d.Height;
        info.biPlanes=1;info.biBitCount=32;info.biCompression=BI_RGB;
        const char *eyeFile=input.checkAlignmentAccent?(eye?"alignment-right-eye.bmp":"alignment-left-eye.bmp"):
            (eye?"right-eye.bmp":"left-eye.bmp");
        FILE *bmp=fopen(eyeFile,"wb");assert(bmp);
        fwrite(&file,sizeof file,1,bmp);fwrite(&info,sizeof info,1,bmp);
        for(UINT y=0;y<d.Height;y++){
            const unsigned char *p=(const unsigned char*)map.pData+y*map.RowPitch;
            for(UINT x=0;x<d.Width;x++,p+=4){
                unsigned char pixel[4]={p[2],p[1],p[0],255};
                fwrite(pixel,4,1,bmp);
            }
        }
        assert(!fclose(bmp));
        center[eye]=sum/count;input.centerY[eye]=vertical/count;
        ID3D11DeviceContext_Unmap(ctx,(ID3D11Resource*)copy,eye);
    }
    assert(center[0]>center[1]+1);
    input.disparity=center[0]-center[1];
    printf("PASS stereo pixels, transparency and disparity %.2f px\n",center[0]-center[1]);
    if(input.checkAlignmentAccent){
        puts("PASS mint DockAlign label drawn in both eyes");
        input.checkAlignmentAccent=0;
    }
    ID3D11Texture2D_Release(copy);ID3D11DeviceContext_Release(ctx);
}
static XrResult XRAPI_CALL relSwap(XrSwapchain sc, const XrSwapchainImageReleaseInfo *ri) {
    (void)sc; (void)ri; input.releases++; if(input.checkPixels){verifyStereo();input.checkPixels=0;} return XR_SUCCESS;
}
static XrResult XRAPI_CALL destSwap(XrSwapchain sc) {
    (void)sc;
    for (int k = 0; k < 2; k++) {
        if (mockSwapTex[k]) { ID3D11Texture2D_Release(mockSwapTex[k]); mockSwapTex[k] = NULL; }
    }
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL waitFrm(XrSession s, const XrFrameWaitInfo *wi, XrFrameState *fs) {
    (void)s; (void)wi;
    fs->shouldRender = input.forceSkipRender ? XR_FALSE : XR_TRUE;
    fs->predictedDisplayTime = input.displayTimeOverride ? input.displayTimeOverride : 2000000000LL;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL beginFrm(XrSession s, const XrFrameBeginInfo *bi) {
    (void)s; (void)bi; return XR_SUCCESS;
}
static XrResult XRAPI_CALL endFrm(XrSession s, const XrFrameEndInfo *ei) {
    (void)s;
    input.lastLayerCount = (int)ei->layerCount;
    input.lastLayerType = 0;
    input.lastLayerFlags = 0;
    input.lastLayerViewCount = 0;
    if (ei->layerCount >= 2 && ei->layers && ei->layers[1]) {
        input.lastLayerType = ei->layers[1]->type;
        input.lastLayerFlags = ei->layers[1]->layerFlags;
        if (ei->layers[1]->type == XR_TYPE_COMPOSITION_LAYER_PROJECTION) {
            input.lastLayerViewCount = ((const XrCompositionLayerProjection *)ei->layers[1])->viewCount;
        }
    }
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL pollEv(XrInstance i, XrEventDataBuffer *ev) {
    (void)i;
    if(input.queueFocus){
        input.queueFocus=0;
        XrEventDataSessionStateChanged *e=(XrEventDataSessionStateChanged *)ev;
        e->type=XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED;
        e->session=(XrSession)4;
        e->state=XR_SESSION_STATE_FOCUSED;
        return XR_SUCCESS;
    }
    if (input.queueSpaceReset) {
        input.queueSpaceReset = 0;
        XrEventDataReferenceSpaceChangePending *p = (XrEventDataReferenceSpaceChangePending *)ev;
        p->type = XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING;
        p->next = NULL;
        p->session = (XrSession)4;
        p->referenceSpaceType = input.localReset?XR_REFERENCE_SPACE_TYPE_LOCAL:XR_REFERENCE_SPACE_TYPE_STAGE;
        p->changeTime = input.earlyReset?1:2010000000LL;
        p->poseValid = XR_FALSE;
        return XR_SUCCESS;
    }
    return XR_EVENT_UNAVAILABLE;
}
static XrResult XRAPI_CALL actionSet(XrInstance i, const XrActionSetCreateInfo *ci, XrActionSet *s) {
    *s = (XrActionSet)7;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL action(XrActionSet s, const XrActionCreateInfo *i, XrAction *a) {
    *a = (XrAction)(uintptr_t)(strstr(i->actionName, "thumbstick") ? 3
                               : strstr(i->actionName, "left")     ? 1
                                                                   : 2);
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL space(XrSession s, const XrActionSpaceCreateInfo *i, XrSpace *out) {
    *out = (XrSpace)i->action;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL locate(XrSpace s, XrSpace b, XrTime t, XrSpaceLocation *o) {
    if (s == (XrSpace)6) { // The layer's own VIEW space: the headset itself.
        o->locationFlags = XR_SPACE_LOCATION_POSITION_VALID_BIT | XR_SPACE_LOCATION_ORIENTATION_VALID_BIT |
            XR_SPACE_LOCATION_POSITION_TRACKED_BIT | XR_SPACE_LOCATION_ORIENTATION_TRACKED_BIT;
        // Yaw first, then the same downward pitch the eye views report.
        float sy = sinf(-input.headYaw/2), cy = cosf(-input.headYaw/2);
        float px = input.lookDown ? -0.4617486f : 0.f, pw = input.lookDown ? 0.8870108f : 1.f;
        o->pose.orientation = (XrQuaternionf){cy*px, sy*pw, -sy*px, cy*pw};
        o->pose.position = (XrVector3f){input.headX, 1.73f, input.headZ};
        return XR_SUCCESS;
    }
    int hand = s == (XrSpace)2;
    o->locationFlags = XR_SPACE_LOCATION_POSITION_VALID_BIT;
    if (input.tracked & (1 << hand))
        o->locationFlags |= XR_SPACE_LOCATION_POSITION_TRACKED_BIT;
    o->pose.position = input.p[hand];
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL views(XrSession s, const XrViewLocateInfo *i, XrViewState *v, uint32_t n,
                                 uint32_t *c, XrView *out) {
    (void)s; (void)i;
    *c = 2;
    if (v) v->viewStateFlags = XR_VIEW_STATE_POSITION_VALID_BIT | XR_VIEW_STATE_ORIENTATION_VALID_BIT |
        XR_VIEW_STATE_POSITION_TRACKED_BIT | XR_VIEW_STATE_ORIENTATION_TRACKED_BIT;
    for (uint32_t k = 0; k < n && k < 2; k++) {
        float eye = k ? 0.032f : -0.032f;
        out[k].pose.orientation = (XrQuaternionf){0.f, sinf(-input.headYaw/2), 0.f, cosf(-input.headYaw/2)};
        out[k].pose.position = (XrVector3f){input.headX + eye*cosf(input.headYaw), 1.73f, input.headZ + eye*sinf(input.headYaw)};
        out[k].fov = (XrFovf){-0.7f, 0.7f, 0.7f, -0.7f};
        if(input.lookDown){
            out[k].pose.orientation=(XrQuaternionf){-0.4617486f,0,0,0.8870108f};
            out[k].fov=(XrFovf){-.54f,.54f,.54f,-.54f};
        }
    }
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL button(XrSession s, const XrActionStateGetInfo *i, XrActionStateBoolean *o) {
    o->currentState = input.held;
    o->isActive = 1;
    o->changedSinceLastSync = 0;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL reference(XrSession s,const XrReferenceSpaceCreateInfo *ci,XrSpace *out){
    *out=(XrSpace)(uintptr_t)(ci->referenceSpaceType==XR_REFERENCE_SPACE_TYPE_VIEW?6:5);
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL vibration(XrSession s,const XrHapticActionInfo *info,const XrHapticBaseHeader *feedback){
    input.vibrations++;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL proc(XrInstance i, const char *name, PFN_xrVoidFunction *fn) {
#define MAP(api, impl)                                                                                       \
    if (!strcmp(name, #api)) {                                                                               \
        *fn = (PFN_xrVoidFunction)impl;                                                                      \
        return XR_SUCCESS;                                                                                   \
    }
    MAP(xrEnumerateInstanceExtensionProperties, extensions)
    MAP(xrGetInstanceProcAddr, proc)
    MAP(xrCreateInstance, create)
    MAP(xrGetSystem, systemId)
    MAP(xrGetInstanceProperties, properties)
    MAP(xrAttachSessionActionSets, attach)
    MAP(xrSyncActions, syncActions)
    MAP(xrDestroyInstance, destroy)
    MAP(xrDestroySpace, destroySpace)
    MAP(xrDestroySession, destroySession)
    MAP(xrResultToString, resultText)
    MAP(xrCreateReferenceSpace, reference)
    MAP(xrCreateSession, session)
    MAP(xrCreateActionSet, actionSet)
    MAP(xrCreateAction, action)
    MAP(xrCreateActionSpace, space)
    MAP(xrLocateSpace, locate)
    MAP(xrLocateViews, views)
    MAP(xrGetActionStateBoolean, button)
    MAP(xrApplyHapticFeedback, vibration)
    MAP(xrGetSystemProperties, getSysProps)
    MAP(xrEnumerateViewConfigurationViews, enumViewConfigs)
    MAP(xrEnumerateSwapchainFormats, enumSwapFmts)
    MAP(xrCreateSwapchain, createSwap)
    MAP(xrEnumerateSwapchainImages, enumSwapImages)
    MAP(xrAcquireSwapchainImage, acqSwap)
    MAP(xrWaitSwapchainImage, waitSwap)
    MAP(xrReleaseSwapchainImage, relSwap)
    MAP(xrDestroySwapchain, destSwap)
    MAP(xrWaitFrame, waitFrm)
    MAP(xrBeginFrame, beginFrm)
    MAP(xrEndFrame, endFrm)
    MAP(xrPollEvent, pollEv)
    *fn = NULL;
    return XR_ERROR_FUNCTION_UNSUPPORTED;
}
EXPORT XrResult XRAPI_CALL xrNegotiateLoaderRuntimeInterface(const XrNegotiateLoaderInfo *l,
                                                             XrNegotiateRuntimeRequest *r) {
    r->runtimeInterfaceVersion = 1;
    r->runtimeApiVersion = XR_MAKE_VERSION(1, 0, 0);
    r->getInstanceProcAddr = proc;
    return XR_SUCCESS;
}
#else
static PFN_xrLocateSpace locate;
static PFN_xrLocateViews views;
static PFN_xrGetActionStateBoolean button;
static XrTime timeNs = 1000000000;
static Input *input;
static XrVector3f output[2];
static int frame(int align) {
    XrView v[2] = {0};
    uint32_t count;
    XrViewLocateInfo info = {XR_TYPE_VIEW_LOCATE_INFO};
    XrViewState state = {XR_TYPE_VIEW_STATE};
    info.displayTime = timeNs += 10000000;
    info.space = (XrSpace)5;
    OK(views((XrSession)4, &info, &state, 2, &count, v));
    assert(count == 2 && v[0].pose.position.y == 1.73f);
    if (!align)
        return 0;
    int valid = 0;
    for (int h = 0; h < 2; h++) {
        XrSpaceLocation o = {XR_TYPE_SPACE_LOCATION};
        OK(locate((XrSpace)(uintptr_t)(h + 1), (XrSpace)5, timeNs, &o));
        if (o.locationFlags & XR_SPACE_LOCATION_POSITION_VALID_BIT) {
            valid++;
            output[h] = o.pose.position;
        } else if(align==2 && h==0)break; // VPX wheel short-circuits the right grip.
    }
    assert(valid != 1);
    return valid == 2;
}
static void checkPulse(void) {
    XrActionStateGetInfo i = {XR_TYPE_ACTION_STATE_GET_INFO};
    i.action = (XrAction)3;
    XrActionStateBoolean o = {XR_TYPE_ACTION_STATE_BOOLEAN};
    Sleep(150);
    input->held = 1;
    OK(button((XrSession)4, &i, &o));
    assert(o.currentState && !o.changedSinceLastSync);
    input->held = 0;
    OK(button((XrSession)4, &i, &o));
    assert(o.currentState && o.changedSinceLastSync);
    OK(button((XrSession)4, &i, &o));
    assert(!o.currentState && o.changedSinceLastSync);
    OK(button((XrSession)4, &i, &o));
    assert(!o.currentState && !o.changedSinceLastSync);
    frame(0);
    frame(0);
}

// Exercise the plugin's real game-start callback, including an editor reload.
typedef void (*Event)(unsigned,void*,void*);
static Event onStart,onEnd,onFrame;
// Synthetic 7267 layout. Only the test plugin resolves this exported slot.
__declspec(dllexport) void *testPlayer;
static unsigned char playerBytes[0x520d0+sizeof(void*)],deviceBytes[0x520];
static int stopCount,holdAlign;
__declspec(dllexport) bool testWheelStop(uintptr_t player){
    assert(player==(uintptr_t)playerBytes && deviceBytes[0x511]);
    if(holdAlign)return false;
    stopCount++;deviceBytes[0x511]=0;return true;
}
static int startCount;
__declspec(dllexport) bool testWheelStart(uintptr_t player){
    assert(player==(uintptr_t)playerBytes && !deviceBytes[0x511]);
    if(holdAlign)return false;
    startCount++;deviceBytes[0x511]=1;return true;
}
static void closeAdjusted(float dx,float dy,float dz,float yaw){
    assert(onEnd);
    void *device=deviceBytes;
    testPlayer=playerBytes;
    memcpy(playerBytes+0x520d0,&device,sizeof device);
    float room[]={yaw,-50*(output[0].x+output[1].x)+dx,
        -50*(output[0].z+output[1].z)+5+dy,50*(output[0].y+output[1].y)-85+dz};
    memcpy(deviceBytes+0x38,room,sizeof room);
    onEnd(4,NULL,NULL);
}
static unsigned msgId(const char *group,const char *name){
    assert(!strcmp(group,"VPX"));
    int versioned=getenv("TEST_VERSIONED_MESSAGES")!=NULL;
    if(!strcmp(name,versioned?"OnGameStart:1":"OnGameStart"))return 1;
    if(!strcmp(name,versioned?"GetAPI:1":"GetAPI"))return 2;
    if(!strcmp(name,"OnPrepareFrame:1"))return 5;
    if(!strcmp(name,"OnGameEnd:1"))return 4;
    return 3;
}
static void sub(unsigned endpoint,unsigned id,Event cb,void *ctx){if(id==5){assert(!onFrame);onFrame=cb;return;}if(id==4){assert(!onEnd);onEnd=cb;return;}assert(id==1 && !onStart);onStart=cb;}
static void unsub(unsigned id,Event cb,void *ctx){if(id==5){assert(cb==onFrame);onFrame=NULL;return;}if(id==4){assert(cb==onEnd);onEnd=NULL;return;}assert(id==1 && cb==onStart);onStart=NULL;}
static char tablePath[131072];
typedef struct {const char *path;const char *prefPath;} MockVpxInfo;
typedef struct {const char *path;float width,height;} MockInfo;
static void vpxInfoFn(MockVpxInfo *vi){
    static char prefBuf[32768];
    const char *env=getenv("TEST_PREF_DIR");
    if(env)strncpy(prefBuf,env,sizeof prefBuf-1);else prefBuf[0]=0;
    vi->path=".\\";
    vi->prefPath=prefBuf;
}
static void tableInfo(MockInfo *t){t->path=tablePath;}
static struct {void (*info)(MockVpxInfo*);void (*table)(MockInfo*);} mockPlayer={vpxInfoFn,tableInfo};
static struct {int version; void (*info)(MockVpxInfo*);void (*table)(MockInfo*);} playerV1={1,vpxInfoFn,tableInfo};
static void broadcast(unsigned endpoint,unsigned id,void *out){
    assert(id==2);
    *(void**)out=getenv("TEST_VERSIONED_MESSAGES")?(void*)&playerV1:(void*)&mockPlayer;
}
static void releaseId(unsigned id){}
static void (*heightOption)(int);
static void mockRegisterSetting(uint32_t ep, void *defPtr) {
    (void)ep;
    if (!defPtr) return;
    struct {
        const char *propId, *name, *desc;
        int editable, type;
        union {
            struct { float a, b, c, d; void *g, *s; } f;
            struct { int a, b, c; void *v, *g, *s; } i;
            struct { int defVal; int (*Get)(void); void (*Set)(int); } b;
        };
    } *def = defPtr;
    if (def->type == 2 && def->b.Set) {
        if(!strcmp(def->propId,"FollowWheelHeight")){assert(def->b.defVal==1);heightOption=def->b.Set;}
        def->b.Set(def->b.defVal);
    }
}
static void mockSaveSetting(uint32_t ep, void *defPtr) { (void)ep; (void)defPtr; }
static struct {
    void *endpoint,*info;
    unsigned (*id)(const char*,const char*);
    void (*subscribe)(unsigned,unsigned,Event,void*);
    void (*unsubscribe)(unsigned,Event,void*);
    void (*broadcast)(unsigned,unsigned,void*);
    void *send;
    void (*release)(unsigned);
    void (*registerSetting)(uint32_t,void*);
    void (*saveSetting)(uint32_t,void*);
} messages={(void*)msgId,NULL,msgId,sub,unsub,broadcast,NULL,releaseId,mockRegisterSetting,mockSaveSetting};
static struct {int version; __typeof__(messages) functions;} messagesV1;
static void *hostAPI(void){
    if(!getenv("TEST_VERSIONED_MESSAGES"))return &messages;
    messagesV1.version=1;
    messagesV1.functions=messages;
    return &messagesV1;
}
int main(int argc, char **argv) {
    assert(argc == 3 || argc == 4 || argc == 7);
    HMODULE loader = LoadLibraryA(argv[1]), mock = LoadLibraryA(argv[2]);
    assert(loader && mock);
    if (argc == 4) {
        HMODULE plugin = LoadLibraryA(argv[3]);
        assert(plugin && GetProcAddress(plugin,"DockAlignPluginUnload"));
        void (*load)(unsigned,void*) = (void (*)(unsigned,void*))GetProcAddress(plugin,"DockAlignPluginLoad");
        assert(load);
        load(1,hostAPI());
        if(getenv("TEST_SKIPPED")){
            assert(!GetEnvironmentVariableW(L"DOCKALIGN_PROFILE",NULL,0));
            puts("PASS skipped host left untouched");return 0;
        }
        wchar_t file[32768];
        assert(GetEnvironmentVariableW(L"DOCKALIGN_TABLE",file,32768));
        SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
        if(!getenv("TEST_FIRST_HEIGHT")){
            strcpy(tablePath,"first.vpx");
            assert(onStart);onStart(1,NULL,NULL);
            wchar_t captured[32];
            assert(GetEnvironmentVariableW(L"DOCKALIGN_TABLE",captured,32)==9 && !wcscmp(captured,L"first.vpx"));
            void (*unload)(void)=(void (*)(void))GetProcAddress(plugin,"DockAlignPluginUnload");
            unload();
            assert(!onStart && !onEnd && !GetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL,0));
            load(2,hostAPI());
            assert(WideCharToMultiByte(CP_UTF8,0,file,-1,tablePath,sizeof tablePath,NULL,NULL));
            assert(onStart);onStart(1,NULL,NULL);
            puts("PASS game-start table discovery after plugin reload");
        }
        wchar_t layers[256];
        assert(GetEnvironmentVariableW(L"XR_ENABLE_API_LAYERS",layers,256));
        assert(!wcscmp(layers,L"XR_APILAYER_LOCAL_dock_align"));
    }
    input = ((Input * (*)(void)) GetProcAddress(mock, "poses"))();
    PFN_xrGetInstanceProcAddr proc =
        (PFN_xrGetInstanceProcAddr)GetProcAddress(loader, "xrGetInstanceProcAddr");
    PFN_xrCreateInstance create = (PFN_xrCreateInstance)GetProcAddress(loader, "xrCreateInstance");
    XrInstanceCreateInfo ci = {XR_TYPE_INSTANCE_CREATE_INFO};
    strcpy(ci.applicationInfo.applicationName, "Visual Pinball X");
    ci.applicationInfo.applicationVersion = getenv("TEST_NEWER") ? 0x1090 : 0x1081;
    ci.applicationInfo.apiVersion = XR_MAKE_VERSION(1, 0, 0);
    XrInstance instance;
    if(getenv("TEST_LATE_TABLE"))SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
    OK(create(&ci, &instance));
    PFN_xrCreateAction action;
    PFN_xrCreateActionSpace space;
    PFN_xrDestroyInstance destroy;
#define GET(api, target)                                                                                     \
    target = (PFN_##api)GetProcAddress(loader, #api);                                                        \
    assert(target)
    PFN_xrGetSystem systemId;
    GET(xrGetSystem, systemId);
    XrSystemGetInfo systemInfo = {XR_TYPE_SYSTEM_GET_INFO};
    systemInfo.formFactor = XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY;
    XrSystemId id;
    OK(systemId(instance, &systemInfo, &id));
    GET(xrCreateAction, action);
    GET(xrCreateActionSpace, space);
    GET(xrLocateSpace, locate);
    GET(xrLocateViews, views);
    GET(xrGetActionStateBoolean, button);
    GET(xrDestroyInstance, destroy);
    PFN_xrCreateSession session;
    PFN_xrCreateActionSet actionSet;
    GET(xrCreateSession, session);
    GET(xrCreateActionSet, actionSet);
    XrSessionCreateInfo sci = {XR_TYPE_SESSION_CREATE_INFO};
    sci.systemId = 1;
    ID3D11Device *testD3d = NULL;
    ID3D11DeviceContext *testCtx = NULL;
    XrGraphicsBindingD3D11KHR d3dBind = {XR_TYPE_GRAPHICS_BINDING_D3D11_KHR};
    if (getenv("TEST_CABINET_D3D11")) {
        HMODULE d3dMod = LoadLibraryA("d3d11.dll");
        assert(d3dMod);
        PFN_D3D11_CREATE_DEVICE pCreate = (PFN_D3D11_CREATE_DEVICE)GetProcAddress(d3dMod, "D3D11CreateDevice");
        assert(pCreate);
        D3D_FEATURE_LEVEL fl = D3D_FEATURE_LEVEL_11_0;
        HRESULT hr = pCreate(NULL, D3D_DRIVER_TYPE_WARP, NULL, 0, &fl, 1, D3D11_SDK_VERSION, &testD3d, NULL, &testCtx);
        assert(SUCCEEDED(hr) && testD3d);
        d3dBind.device = testD3d;
        sci.next = &d3dBind;
    }
    XrSession sess;
    OK(session(instance, &sci, &sess));
    PFN_xrCreateReferenceSpace ref;
    GET(xrCreateReferenceSpace,ref);
    XrReferenceSpaceCreateInfo origin={XR_TYPE_REFERENCE_SPACE_CREATE_INFO};
    origin.referenceSpaceType=XR_REFERENCE_SPACE_TYPE_STAGE;
    origin.poseInReferenceSpace.orientation.w=1;
    XrSpace world;
    OK(ref(sess,&origin,&world));
    XrActionSetCreateInfo aci = {XR_TYPE_ACTION_SET_CREATE_INFO};
    XrActionSet set;
    strcpy(aci.actionSetName, "vpx_generic_input");
    OK(actionSet(instance, &aci, &set));
    const char *names[] = {"user_hand_left_input_grip_pose", "user_hand_right_input_grip_pose",
                           "user_hand_left_input_thumbstick_click"};
    for (int j = 0; j < 3; j++) {
        XrActionCreateInfo ai = {XR_TYPE_ACTION_CREATE_INFO};
        strcpy(ai.actionName, j==2 && getenv("TEST_MISSING") ? "other_thumbstick" : names[j]);
        ai.actionType = j < 2 ? XR_ACTION_TYPE_POSE_INPUT : XR_ACTION_TYPE_BOOLEAN_INPUT;
        XrActionSpaceCreateInfo si = {XR_TYPE_ACTION_SPACE_CREATE_INFO};
        XrSpace s;
        OK(action((XrActionSet)7, &ai, &si.action));
        if (j < 2)
            OK(space((XrSession)4, &si, &s));
    }
    PFN_xrAttachSessionActionSets attach;
    GET(xrAttachSessionActionSets, attach);
    XrSessionActionSetsAttachInfo ai = {XR_TYPE_SESSION_ACTION_SETS_ATTACH_INFO, NULL, 1, &set};
    OK(attach(sess, &ai));
    PFN_xrSyncActions syncActions;
    GET(xrSyncActions, syncActions);
    XrActiveActionSet active = {set, XR_NULL_PATH};
    XrActionsSyncInfo si = {XR_TYPE_ACTIONS_SYNC_INFO, NULL, 1, &active};
    OK(syncActions(sess, &si));
    if(getenv("TEST_VIBRATION")){
        // VPX 10.9 sends its rumble to the Quest controllers. Only the X-Arcade mutes it.
        PFN_xrApplyHapticFeedback vibrate;
        GET(xrApplyHapticFeedback, vibrate);
        XrHapticActionInfo hi={XR_TYPE_HAPTIC_ACTION_INFO};hi.action=(XrAction)9;
        XrHapticVibration hv={XR_TYPE_HAPTIC_VIBRATION};hv.amplitude=1;hv.duration=150000000;
        for(int j=0;j<3;j++)OK(vibrate(sess,&hi,(const XrHapticBaseHeader*)&hv));
        bool muted=!strcmp(getenv("TEST_VIBRATION"),"muted");
        assert(input->vibrations==(muted?0:3));
        puts(muted?"PASS X-Arcade mutes VPX vibration on the Quest controllers":"PASS other cabinet types keep VPX vibration on the Quest controllers");
        OK(destroy(instance));return 0;
    }
    input->tracked = 3;
    if(getenv("TEST_FIRST_HEIGHT")){
        // Start directly on the games list, before any table, grip lock or SDL panel.
        tablePath[0]=0;onStart(1,NULL,NULL);
        assert(onFrame && heightOption);
        testPlayer=playerBytes;void *vr=deviceBytes;
        memcpy(playerBytes+0x520d0,&vr,sizeof vr);
        deviceBytes[0x171]=deviceBytes[0x1f0]=1;
        float width=1.f;memcpy(deviceBytes+0x488,&width,4);
        memcpy(deviceBytes+0x1e0,&width,4);
        input->lookDown=1;
        PFN_xrWaitFrame wait;PFN_xrBeginFrame begin;PFN_xrEndFrame end;
        GET(xrWaitFrame,wait);GET(xrBeginFrame,begin);GET(xrEndFrame,end);
        XrFrameWaitInfo wi={XR_TYPE_FRAME_WAIT_INFO};
        XrFrameBeginInfo bi={XR_TYPE_FRAME_BEGIN_INFO};
        XrFrameState fs={XR_TYPE_FRAME_STATE};
        XrCompositionLayerProjection scene={XR_TYPE_COMPOSITION_LAYER_PROJECTION};
        const XrCompositionLayerBaseHeader *layers[]={(void*)&scene};
        XrFrameEndInfo ei={XR_TYPE_FRAME_END_INFO};
        ei.environmentBlendMode=XR_ENVIRONMENT_BLEND_MODE_OPAQUE;ei.layerCount=1;ei.layers=layers;
        double baseline[2]={0},raised[2]={0},alignedDepth=0;
        for(int k=0;k<10;k++){
            if(k==2)heightOption(0);
            if(k==3)heightOption(1);
            if(k==5){
                input->p[0]=(XrVector3f){-.19f,1.f,-.61f};
                input->p[1]=(XrVector3f){ .19f,1.f,-.61f};
                for(int j=0;j<40;j++)frame(0);
                deviceBytes[0x511]=1;holdAlign=1;
                assert(frame(2));
                // VPX applies the alignment geometry before leaving positioning.
                float placedY=1.4f;memcpy(deviceBytes+0x1e8,&placedY,4);
                Sleep(150);
                XrActionStateGetInfo click={XR_TYPE_ACTION_STATE_GET_INFO};
                click.action=(XrAction)3;
                XrActionStateBoolean state={XR_TYPE_ACTION_STATE_BOOLEAN};
                OK(button(sess,&click,&state));assert(!state.currentState);
                onFrame(5,NULL,NULL);assert(deviceBytes[0x511] && !stopCount);
                holdAlign=0;onFrame(5,NULL,NULL);onFrame(5,NULL,NULL);
                assert(!deviceBytes[0x511] && stopCount==1);
                char stale[32];snprintf(stale,sizeof stale,"%llu",(unsigned long long)GetTickCount64()-200);
                SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",stale);
                onFrame(5,NULL,NULL);
                assert(stopCount==1 && !GetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL,0));
                frame(0);frame(0);
                puts("PASS held Align waits for release, stops once and sends no second XR toggle");
            }
            if(k==8){strcpy(tablePath,"first.vpx");onStart(1,NULL,NULL);frame(0);tablePath[0]=0;onStart(1,NULL,NULL);}
            float y[]={1,1.06f,1.06f,1.06f,.96f,1.4f,1.46f,1.4f,1.8f,1.86f};
            if(!deviceBytes[0x511])memcpy(deviceBytes+0x1e8,&y[k],4);
            onFrame(5,NULL,NULL);
            if(k==5)assert(!GetEnvironmentVariableA("DOCKALIGN_PANEL_DY",NULL,0));
            input->displayTimeOverride=timeNs+10000000;
            OK(wait(sess,&wi,&fs));OK(begin(sess,&bi));frame(0);
            ei.displayTime=timeNs;input->checkPixels=1;OK(end(sess,&ei));assert(!input->checkPixels);
            if(k==5)alignedDepth=input->disparity;
            if(k==8)assert(fabs(input->disparity-alignedDepth)<.1);
            for(int eye=0;eye<2;eye++){
                double pos=input->centerY[eye];
                if(k==0 || k==5 || k==8)baseline[eye]=pos;
                if(k==1 || k==6 || k==9){assert(pos<baseline[eye]-2);raised[eye]=pos;}
                if(k==2 || k==7)assert(fabs(pos-baseline[eye])<.1);
                if(k==3)assert(fabs(pos-raised[eye])<.1);
                if(k==4)assert(pos>baseline[eye]+2);
            }
        }
        puts("PASS first preview, both eyes up/down, live pin/unpin, Align rebase and table return");
        // The return at k==8 left a remembered dock. VPX drops OpenXR button
        // mappings while a controller points at the games list, so with the
        // plugin's direct action available the restore must never use one.
        PFN_xrPollEvent poll;GET(xrPollEvent,poll);
        XrActionStateGetInfo click={XR_TYPE_ACTION_STATE_GET_INFO};
        click.action=(XrAction)3;
        XrActionStateBoolean state={XR_TYPE_ACTION_STATE_BOOLEAN};
        XrVector3f placed[2]={output[0],output[1]};
        int stops=stopCount;
        input->tracked=0;
        input->queueFocus=1;
        XrEventDataBuffer focus={XR_TYPE_EVENT_DATA_BUFFER};
        OK(poll(instance,&focus));
        for(int j=0;j<80;j++){
            frame(0);
            OK(button(sess,&click,&state));
            assert(!state.currentState && !state.changedSinceLastSync);
        }
        assert(GetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL,0) && !startCount);
        holdAlign=1;onFrame(5,NULL,NULL);
        assert(!startCount && !deviceBytes[0x511] && GetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL,0));
        holdAlign=0;onFrame(5,NULL,NULL);
        assert(startCount==1 && deviceBytes[0x511] && !GetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL,0));
        assert(frame(2));
        for(int h=0;h<2;h++){
            assert(fabs(output[h].x-placed[h].x)<.00001);
            assert(fabs(output[h].y-placed[h].y)<.00001);
            assert(fabs(output[h].z-placed[h].z)<.00001);
        }
        Sleep(150);
        OK(button(sess,&click,&state));assert(!state.currentState && !state.changedSinceLastSync);
        onFrame(5,NULL,NULL);
        assert(!deviceBytes[0x511] && stopCount==stops+1 && startCount==1);
        frame(0);frame(0);
        // A request VPX never honors is withdrawn, never left to fire later.
        strcpy(tablePath,"first.vpx");onStart(1,NULL,NULL);frame(0);tablePath[0]=0;onStart(1,NULL,NULL);
        for(int j=0;j<80;j++){frame(0);OK(button(sess,&click,&state));assert(!state.currentState);}
        assert(GetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL,0));
        for(int j=0;j<210;j++)frame(0);
        assert(!GetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL,0));
        onFrame(5,NULL,NULL);assert(startCount==1 && !deviceBytes[0x511]);
        puts("PASS saved dock restore starts and stops through the plugin with sleeping grips, no OpenXR press, expiry");
        OK(destroy(instance));return 0;
    }
    if(getenv("TEST_LATE_TABLE")){
        frame(0);
        assert(onStart);onStart(1,NULL,NULL);
        puts("PASS table announced after first OpenXR frame");
    }
    if(getenv("TEST_PASSTHROUGH")){
        input->p[0].x=.314f;
        XrSpaceLocation out={XR_TYPE_SPACE_LOCATION};
        OK(locate((XrSpace)1,(XrSpace)7,1000000000,&out));
        assert(out.pose.position.x==.314f && (out.locationFlags&XR_SPACE_LOCATION_POSITION_VALID_BIT));
        puts("PASS native grip tracking preserved");return 0;
    }
    assert(getenv("TEST_NATIVE_M"));
    double native=strtod(getenv("TEST_NATIVE_M"),NULL);
    // standard-height.txt raises every delivery for a table with no position of its own.
    double standard=getenv("TEST_STANDARD")?strtod(getenv("TEST_STANDARD"),NULL):0;
    for (int j = 0; j < 72; j++) {
        double angle = j * 3.141592653589793 / 36, x = cos(angle), z = sin(angle), span = .24 + j * .012;
        for (int k = 0; k <= 30; k++) {
            for (int h = 0; h < 2; h++) {
                double d = (h - .5) * span;
                input->p[h] = (XrVector3f){1 + x * d + (k % 2 ? (k % 4 == 1 ? .002 : -.002) : 0), .9, -2 + z * d};
            }
            assert(frame(1) == (k == 30));
        }
        for (int h = 0; h < 2; h++) {
            double d = (h - .5) * native + .03;
            assert(fabs(output[h].x - (1 + x * d + .05 * z)) < .0001);
            assert(fabs(output[h].z - (-2 + z * d - .05 * x)) < .00001);
            assert(fabs(output[h].y - .88 - standard) < .00001);
        }
        input->p[0].x += 1;
        for (int k = 0; k < 10; k++)
            assert(!frame(1));
        checkPulse();
    }
    puts("PASS 72 headings, variable grip spacing, jitter, native width, offsets, one delivery, removal, held "
         "button, release and repeat.");
    input->p[0] = (XrVector3f){0, 1, 0};
    input->p[1] = (XrVector3f){.5, 1, 0};
    for (int k = 0; k < 20; k++)
        assert(!frame(1));
    input->tracked = 1;
    assert(!frame(1));
    checkPulse();
    input->tracked = 3;
    for (int k = 0; k < 20; k++)
        assert(!frame(1));
    input->p[0].x += .04f;
    for (int k = 0; k <= 30; k++)
        assert(frame(1) == (k == 30));
    checkPulse();
    for (int k = 0; k < 810; k++) {
        input->p[0].x = k % 2 ? NAN : .5f;
        assert(!frame(1));
    }
    checkPulse();
    input->p[0].x = 0;
    for(int k=0;k<40;k++) frame(0);
    assert(frame(1)); // already docked, first frame
    float savedY=output[0].y;
    checkPulse();
    input->p[0].y=input->p[1].y=1.009f;
    for(int k=0;k<40;k++) frame(0);
    assert(frame(1) && output[0].y==savedY);
    // Simulate a held cabinet button masking the first stop pulse.
    XrActionStateGetInfo bi={XR_TYPE_ACTION_STATE_GET_INFO}; bi.action=(XrAction)3;
    XrActionStateBoolean bo={XR_TYPE_ACTION_STATE_BOOLEAN};
    Sleep(150);
    OK(button(sess,&bi,&bo)); assert(bo.currentState);
    OK(button(sess,&bi,&bo)); assert(!bo.currentState);
    assert(!frame(1)); Sleep(490); assert(!frame(1));
    OK(button(sess,&bi,&bo)); assert(bo.currentState);
    OK(button(sess,&bi,&bo)); assert(!bo.currentState);
    frame(0);frame(0);
    // Tracking returns while the player holds both grips still in midair.
    // No pair can be delivered, even if VPX keeps querying until the stop pulse.
    input->tracked=0;
    assert(!frame(1));
    input->tracked=3;
    input->p[0].y=input->p[1].y=1.4f;
    for(int k=0;k<120;k++)assert(!frame(1));
    checkPulse();
    for(int k=0;k<40;k++)frame(0);
    OK(button(sess,&bi,&bo));assert(!bo.currentState);
    // A dropout during an interrupted toggle must also disarm auto-resume.
    input->p[0].x+=.06f;
    assert(!frame(1));
    input->tracked=1;frame(0);
    input->tracked=3;
    for(int k=0;k<50;k++)frame(0);
    OK(button(sess,&bi,&bo));assert(!bo.currentState);
    input->p[0].y=input->p[1].y=1.05f;
    for(int k=0;k<40;k++)frame(0);
    assert(frame(1) && fabs(output[0].y-1.03f-standard)<.00001);
    checkPulse();
    puts("PASS asleep at request, pickup blocked, interrupted loss disarmed, fresh dock request accepted.");
    // Ordinary skipped queries still recover when tracking never dropped.
    input->p[0].x+=.06f;
    assert(!frame(1));
    frame(0);frame(0);
    OK(button(sess,&bi,&bo)); assert(!bo.currentState);
    input->p[0].y=input->p[1].y=1.05f;
    for(int k=0;k<40;k++)frame(0);
    OK(button(sess,&bi,&bo));assert(bo.currentState && bo.changedSinceLastSync);
    OK(button(sess,&bi,&bo));assert(!bo.currentState);
    assert(frame(1) && fabs(output[0].y-1.03f-standard)<.00001);
    checkPulse();
    puts("PASS immediate stable lock, drift suppression, held cabinet retry, interrupted toggle recovery.");
    puts("PASS tracking dropout, motion reset, invalid and coincident grips, timeout, recovery "
         "and headset passthrough.");
    wchar_t path[32768];
    assert(GetEnvironmentVariableW(L"DOCKALIGN_PROFILE", path, 32768));
    // Direct-launch regression can supply a table override distinct from the cabinet.
    if(getenv("TEST_POSITION_FILE"))assert(GetEnvironmentVariableW(L"TEST_POSITION_FILE",path,32768));
    FILE *file = _wfopen(path, L"w");
    assert(file);
    fputs("0.55 0 0 0.02\n", file);
    fclose(file);
    input->p[0].y=input->p[1].y=1.f;
    for(int k=0;k<40;k++)frame(0);
    assert(frame(1));
    assert(fabs(output[1].x - output[0].x - native) < .00001 && fabs(output[0].y - 1.02 - standard) < .00001);
    checkPulse();
    puts("PASS live profile reload and legacy width ignored and height adjustment retained.");
    if(getenv("TEST_BACK_TO_BACK")){
        static char first[sizeof tablePath];
        strcpy(first,tablePath);
        closeAdjusted(1,-2,3,0);
        tablePath[0]=0;onStart(1,NULL,NULL);frame(0);onEnd(4,NULL,NULL);
        wchar_t second[32768];
        assert(GetEnvironmentVariableW(L"TEST_SECOND",second,32768));
        assert(WideCharToMultiByte(CP_UTF8,0,second,-1,tablePath,sizeof tablePath,NULL,NULL));
        onStart(1,NULL,NULL);
        for(int k=0;k<40;k++)frame(0);
        assert(frame(1));checkPulse();
        closeAdjusted(-4,1,-2,0);
        tablePath[0]=0;onStart(1,NULL,NULL);frame(0);onEnd(4,NULL,NULL);
        strcpy(tablePath,first);onStart(1,NULL,NULL);
        for(int k=0;k<40;k++)frame(0);
        assert(frame(1));checkPulse();
        if(!strcmp(getenv("TEST_BACK_TO_BACK"),"table"))
            assert(fabs(output[0].y-1.05f)<.0001);
        // No movement should create no backup. Replay the same file directly.
        closeAdjusted(0,0,0,0);
        onStart(1,NULL,NULL);
        for(int k=0;k<40;k++)frame(0);
        assert(frame(1));checkPulse();
        // Reject an unrelated room rotation on replay, retaining both prior saves.
        closeAdjusted(5,5,5,22);
        tablePath[0]=0;onStart(1,NULL,NULL);frame(0);
        puts("PASS game/end/wheel/second game/wheel/replay in one process");
        OK(destroy(instance));return 0;
    }
    if(getenv("TEST_WHEEL")){
        tablePath[0]=0;
        onStart(1,NULL,NULL);
        if(getenv("TEST_CABINET_D3D11")){
            input->lookDown=1;
            input->p[0]=(XrVector3f){-.19f,1.f,-.61f};
            input->p[1]=(XrVector3f){ .19f,1.f,-.61f};
            input->checkPixels=1;
            input->checkAlignmentAccent=getenv("TEST_PREF_DIR")!=NULL;
        }
        const char *setting=getenv("TEST_WHEEL_LIFT");
        wchar_t before[32],after[32];
        assert(GetEnvironmentVariableW(L"DOCKALIGN_PENDING",before,32));
        if(setting && !strcmp(setting,"native") && getenv("TEST_CABINET_D3D11")){
            input->tracked=0;
            frame(0);
        }else if(setting && !strcmp(setting,"native")){
            assert(frame(2));
            assert(fabs(output[0].y-input->p[0].y)<.00001);
            puts("PASS optional native two-press wheel");
        }else{
            int cm=40,pct=160;
            if(setting)sscanf(setting,"%d %d",&cm,&pct);
            double dx=input->p[1].x-input->p[0].x,dz=input->p[1].z-input->p[0].z;
            double extra=(pct/100.-1)/2;
            double lift=cm/100.-hypot(dx,dz)*extra*9/16;
            for(int k=0;k<30;k++)assert(!frame(2));
            assert(frame(2));
            for(int h=0;h<2;h++){
                assert(fabs(output[h].y-input->p[h].y-lift)<.00001);
                assert(fabs(output[h].x-input->p[h].x-(h?1:-1)*dx*extra)<.00001);
                assert(fabs(output[h].z-input->p[h].z-(h?1:-1)*dz*extra)<.00001);
            }
            input->p[0].y+=.4f;
            assert(!frame(2)); // no further geometry while waiting for VPX to stop
            checkPulse();
            input->p[0].y-=.4f;
            for(int k=0;k<40;k++)frame(0);
            assert(frame(2)); // repeat uses raw height, never accumulates the lift
            assert(fabs(output[0].y-input->p[0].y-lift)<.00001);
            checkPulse();
            puts("PASS one-press wheel center lift, scaled span, stop pulse and repeat");
        }
        assert(GetEnvironmentVariableW(L"DOCKALIGN_PENDING",after,32) && !wcscmp(before,after));
    }
    if (getenv("TEST_CABINET_D3D11")) {
        PFN_xrWaitFrame pWait; PFN_xrBeginFrame pBegin; PFN_xrEndFrame pEnd; PFN_xrPollEvent pPoll;
        GET(xrWaitFrame, pWait); GET(xrBeginFrame, pBegin); GET(xrEndFrame, pEnd); GET(xrPollEvent, pPoll);
        XrCompositionLayerProjection baseLayer = {XR_TYPE_COMPOSITION_LAYER_PROJECTION};
        const XrCompositionLayerBaseHeader *baseLayers[1] = {(const XrCompositionLayerBaseHeader *)&baseLayer};
        XrFrameWaitInfo wi = {XR_TYPE_FRAME_WAIT_INFO};
        XrFrameState fs = {XR_TYPE_FRAME_STATE};
        XrFrameBeginInfo bi = {XR_TYPE_FRAME_BEGIN_INFO};
        XrFrameEndInfo ei = {XR_TYPE_FRAME_END_INFO};
        ei.environmentBlendMode = XR_ENVIRONMENT_BLEND_MODE_OPAQUE;
        ei.layerCount = 1;
        ei.layers = baseLayers;
        XrViewLocateInfo vli = {XR_TYPE_VIEW_LOCATE_INFO};
        vli.space = (XrSpace)5;
        XrViewState vs = {XR_TYPE_VIEW_STATE};
        XrView vv[2] = {{XR_TYPE_VIEW}, {XR_TYPE_VIEW}};
        uint32_t vc = 0;

        // 1. Submit a stereo overlay even with native wheel alignment and no tracked grips.
        OK(pWait(sess, &wi, &fs));
        OK(pBegin(sess, &bi));
        vli.displayTime = fs.predictedDisplayTime;
        OK(views(sess, &vli, &vs, 2, &vc, vv));
        ei.displayTime = fs.predictedDisplayTime;
        input->timeoutOnce=1;
        OK(pEnd(sess,&ei));
        assert(input->lastLayerCount==1 && input->acquires==1 && input->releases==0);
        OK(pWait(sess,&wi,&fs));OK(pBegin(sess,&bi));
        vli.displayTime=ei.displayTime=fs.predictedDisplayTime;
        OK(views(sess,&vli,&vs,2,&vc,vv));
        OK(pEnd(sess, &ei));
        assert(input->acquires==1 && input->releases==1 && !input->checkPixels);
        puts("PASS timeout forwards VPX, retries same image and releases only after success");
        assert(input->lastLayerCount == 2);
        assert(input->lastLayerType == XR_TYPE_COMPOSITION_LAYER_PROJECTION);
        assert(input->lastLayerFlags == XR_COMPOSITION_LAYER_BLEND_TEXTURE_SOURCE_ALPHA_BIT);
        assert(input->lastLayerViewCount == 2);
        const char *wheelSetting = getenv("TEST_WHEEL_LIFT");
        if(wheelSetting && !strcmp(wheelSetting,"native"))puts("PASS default X-Arcade stereo preview before alignment without tracked grips");

        // 1b. Live INI label resolution via DOCKALIGN_PREF_PATH + OS directory watcher rebind + fallback.
        const char *prefDir = getenv("TEST_PREF_DIR");
        if (prefDir && prefDir[0]) {
            typedef int (*PFN_QueryLabel)(const char *id, wchar_t *out, int cap);
            HMODULE daMod = GetModuleHandleA("DockAlign.dll");
            assert(daMod);
            PFN_QueryLabel queryLabel = (PFN_QueryLabel)GetProcAddress(daMod, "cabinetXrQueryLabel");
            assert(queryLabel);
            wchar_t lbl[64] = {0}, prefCheck[32768] = {0};
            assert(GetEnvironmentVariableW(L"DOCKALIGN_PREF_PATH", prefCheck, 32768) > 0);
            assert(queryLabel("start", lbl, 64) && !wcscmp(lbl, L"Actions"));
            assert(queryLabel("l22", lbl, 64) && !wcscmp(lbl, L"DockAlign"));
            assert(queryLabel("r12", lbl, 64) && !wcscmp(lbl, L"Play"));
            assert(queryLabel("l12", lbl, 64) && wcsstr(lbl,L"Show in-game"));
            assert(queryLabel("r31", lbl, 64) && wcsstr(lbl,L"Random"));
            assert(queryLabel("r32", lbl, 64) && !lbl[0]); // no favorites layout for this player build
            assert(queryLabel("l21",lbl,64) && !wcscmp(lbl,L"Height +"));
            assert(queryLabel("r21",lbl,64) && !wcscmp(lbl,L"Height +"));
            assert(queryLabel("l31",lbl,64) && !wcscmp(lbl,L"Height -"));
            assert(queryLabel("r13",lbl,64) && !lbl[0]);
            assert(queryLabel("r23",lbl,64) && !lbl[0]);
            assert(onFrame);
            char panelConfig[2048];
            assert(GetEnvironmentVariableA("DOCKALIGN_PANEL",panelConfig,sizeof panelConfig));
            assert(strstr(panelConfig,"|SDLJoy_separate_plunger;516;P;0;1;1"));
            for(int phase=0;phase<7;phase++){
                // Read back the actual stereo targets at rest, pressed, released and in game-label mode.
                SetEnvironmentVariableA("DOCKALIGN_KEYS",phase==1?"262241 0":phase>=3?"0 1":"0 0");
                SetEnvironmentVariableA("DOCKALIGN_PULL",phase==4?"500":phase==5?"1000":NULL);
                Sleep(85);
                OK(pWait(sess,&wi,&fs));OK(pBegin(sess,&bi));
                vli.displayTime=ei.displayTime=fs.predictedDisplayTime;
                OK(views(sess,&vli,&vs,2,&vc,vv));
                input->checkPixels=1;OK(pEnd(sess,&ei));assert(!input->checkPixels);
                char path[64];sprintf(path,"panel-%d.bmp",phase);
                assert(CopyFileA("left-eye.bmp",path,FALSE));
            }
            assert(queryLabel("coin",lbl,64) && !wcscmp(lbl,L"Coin 1"));
            assert(queryLabel("start",lbl,64) && !wcscmp(lbl,L"Start"));
            assert(queryLabel("l21",lbl,64) && !wcscmp(lbl,L"Height +"));
            assert(queryLabel("r32",lbl,64) && !wcscmp(lbl,L"ROM Vol +"));
            assert(queryLabel("l12",lbl,64) && wcsstr(lbl,L"Show menu"));
            // R7 carries ROM volume down in the game and Random on the games list.
            assert(queryLabel("r31",lbl,64) && !wcscmp(lbl,L"ROM Vol -"));
            SetEnvironmentVariableA("DOCKALIGN_KEYS",NULL);
            OK(views(sess,&vli,&vs,2,&vc,vv));
            assert(queryLabel("start",lbl,64) && !wcscmp(lbl,L"Actions"));
            assert(queryLabel("coin", lbl, 64) && !lbl[0]);

            char iniFile[32768];
            snprintf(iniFile, sizeof iniFile, "%sVPinballX.ini", prefDir);
            FILE *wf = fopen(iniFile, "w");
            assert(wf);
            fputs("[Input]\n"
                  "Devices = SDLJoy_0300fa665e0400008e02000000000000_1\n"
                  "Mapping.Start = SDLJoy_0300fa665e0400008e02000000000000_1;7\n"
                  "Mapping.LaunchBall = SDLJoy_0300fa665e0400008e02000000000000_1;3\n"
                  "Mapping.ExitGame = SDLJoy_0300fa665e0400008e02000000000000_1;256\n"
                  "Mapping.Service2 = SDLJoy_0300fa665e0400008e02000000000000_1;257\n", wf);
            fclose(wf);
            SetEnvironmentVariableA("DOCKALIGN_FAVORITES","1");
            for (int tries = 0; tries < 20; tries++) {
                OK(views(sess, &vli, &vs, 2, &vc, vv));
                if (queryLabel("l12", lbl, 64) && !wcscmp(lbl, L"Play")) break;
                Sleep(15);
            }
            assert(queryLabel("l12", lbl, 64) && !wcscmp(lbl, L"Play"));
            assert(queryLabel("r31", lbl, 64) && !wcscmp(lbl, L"Back / Quit"));
            // R8 keeps its table action and gains the favorites shortcut on the games list.
            assert(queryLabel("r32", lbl, 64) && !wcscmp(lbl, L"Favorites / Hold: add this table"));
            // The plugin reports the highlighted table as a favorite, then not.
            SetEnvironmentVariableA("DOCKALIGN_FAVORITE","1");
            OK(views(sess,&vli,&vs,2,&vc,vv));
            assert(queryLabel("r32", lbl, 64) && !wcscmp(lbl, L"\x2665 Favorite / Hold: remove"));
            SetEnvironmentVariableA("DOCKALIGN_FAVORITE",NULL);
            OK(views(sess,&vli,&vs,2,&vc,vv));
            assert(queryLabel("r32", lbl, 64) && !wcscmp(lbl, L"Favorites / Hold: add this table"));
            assert(GetEnvironmentVariableA("DOCKALIGN_PANEL",panelConfig,sizeof panelConfig) && strtoul(strchr(panelConfig,'|')+1,NULL,10)==(1u<<19));
            SetEnvironmentVariableA("DOCKALIGN_KEYS","0 1");
            OK(views(sess,&vli,&vs,2,&vc,vv));
            assert(queryLabel("r31",lbl,64) && !wcscmp(lbl,L"Exit game"));
            assert(queryLabel("r32",lbl,64) && !wcscmp(lbl,L"ROM Vol -"));
            SetEnvironmentVariableA("DOCKALIGN_KEYS",NULL);
            OK(views(sess,&vli,&vs,2,&vc,vv));
            assert(queryLabel("start", lbl, 64) && !wcscmp(lbl, L"Actions"));

            wf = fopen(iniFile, "w");
            assert(wf);
            fputs("[PlayerVR]\nOrientation = 0\n", wf);
            fclose(wf);
            for (int tries = 0; tries < 20; tries++) {
                OK(views(sess, &vli, &vs, 2, &vc, vv));
                if (queryLabel("coin", lbl, 64) && !wcscmp(lbl, L"FallbackCoin")) break;
                Sleep(15);
            }
            assert(queryLabel("coin", lbl, 64) && !wcscmp(lbl, L"FallbackCoin"));
            assert(queryLabel("r31", lbl, 64) && !lbl[0]);
            SetEnvironmentVariableA("DOCKALIGN_FAVORITES",NULL);
            puts("PASS live INI wheel label resolution, OS watcher rebind, R8 favorites label, unmapped blank and fallback");
        }

        // Exercise the same live flag that the VPX plugin setting changes.
        for(int enabled=0;enabled<=1;enabled++){
            SetEnvironmentVariableW(L"DOCKALIGN_WHEEL_CABINET",enabled?L"1":L"0");
            OK(pWait(sess,&wi,&fs));OK(pBegin(sess,&bi));
            vli.displayTime=ei.displayTime=fs.predictedDisplayTime;
            OK(views(sess,&vli,&vs,2,&vc,vv));
            OK(pEnd(sess,&ei));assert(input->lastLayerCount==1+enabled);
        }
        puts("PASS cabinet off and on preserves wheel anchor");
        // 2. Non-rendering frame skips overlay.
        input->forceSkipRender = 1;
        OK(pWait(sess, &wi, &fs));
        OK(pBegin(sess, &bi));
        ei.displayTime = fs.predictedDisplayTime;
        OK(pEnd(sess, &ei));
        assert(input->lastLayerCount == 1);
        input->forceSkipRender = 0;

        // 3. Leaving wheel for a table hides the cabinet immediately.
        strcpy(tablePath, "first.vpx");
        onStart(1, NULL, NULL);
        OK(pWait(sess, &wi, &fs));
        OK(pBegin(sess, &bi));
        vli.displayTime = fs.predictedDisplayTime;
        OK(views(sess, &vli, &vs, 2, &vc, vv));
        ei.displayTime = fs.predictedDisplayTime;
        OK(pEnd(sess, &ei));
        assert(input->lastLayerCount == 1);

        // 4. Returning to wheel in-place restores the same anchor without re-sync.
        tablePath[0] = 0;
        onStart(1, NULL, NULL);
        OK(pWait(sess, &wi, &fs));
        OK(pBegin(sess, &bi));
        vli.displayTime = fs.predictedDisplayTime;
        OK(views(sess, &vli, &vs, 2, &vc, vv));
        ei.displayTime = fs.predictedDisplayTime;
        OK(pEnd(sess, &ei));
        assert(input->lastLayerCount == 2);

        // Real standalone 7267 replaces the XR session without exiting VPX.
        // Exercise the actual start/stop action and the pair consumed by VPX.
        PFN_xrDestroySession closeSession;
        GET(xrDestroySession,closeSession);
        XrActionStateGetInfo click={XR_TYPE_ACTION_STATE_GET_INFO};
        click.action=(XrAction)3;
        XrActionStateBoolean value={XR_TYPE_ACTION_STATE_BOOLEAN};
        XrVector3f expected[2]={output[0],output[1]},first[2]={output[0],output[1]};
        input->checkPixels=1;
        OK(pWait(sess,&wi,&fs));OK(pBegin(sess,&bi));
        vli.displayTime=ei.displayTime=fs.predictedDisplayTime;
        OK(views(sess,&vli,&vs,2,&vc,vv));OK(pEnd(sess,&ei));
        assert(!input->checkPixels);
        double dockDisparity=input->disparity,returnedDisparity=0;
        int native=wheelSetting && !strcmp(wheelSetting,"native");
        input->queueFocus=1;
        XrEventDataBuffer firstFocus={XR_TYPE_EVENT_DATA_BUFFER};
        OK(pPoll(instance,&firstFocus));
        for(int k=0;k<80;k++)frame(0);
        OK(button(sess,&click,&value));assert(!!value.currentState==!native);
        if(!native){
            OK(button(sess,&click,&value));assert(!value.currentState);
            assert(frame(2));checkPulse();
        }
        puts("PASS in-place wheel return respects one-press setting");
        for(int cycle=0;cycle<3;cycle++){
            strcpy(tablePath,"another.vpx");onStart(1,NULL,NULL);
            frame(0);
            OK(button(sess,&click,&value));assert(!value.currentState);
            if(cycle==0 && !native){
                // The runtime moves the room origin under a running table and does
                // not say where to. A step across paused frames is the player
                // moving. A step between neighbouring frames is the origin.
                char text[256];
                unsigned long pid;int kind;float was[6],now[6];
                assert(GetEnvironmentVariableA("DOCKALIGN_WHEEL_DOCK_V1",text,sizeof text));
                assert(sscanf(text,"%lu %d %f %f %f %f %f %f",&pid,&kind,was,was+1,was+2,was+3,was+4,was+5)==8 && kind==1);
                const float drift=.05f,jx=.3f,jz=-.2f,jt=.5f;
                for(int k=0;k<5;k++)frame(0);
                for(int back=0;back<2;back++){
                    input->earlyReset=1;input->localReset=0;input->queueSpaceReset=1;
                    XrEventDataBuffer moved={XR_TYPE_EVENT_DATA_BUFFER};
                    OK(pPoll(instance,&moved));
                    input->earlyReset=0;
                    if(!back){
                        timeNs+=300000000;input->headX=drift;frame(0);
                        assert(GetEnvironmentVariableA("DOCKALIGN_WHEEL_DOCK_V1",text,sizeof text));
                        assert(sscanf(text,"%lu %d %f %f %f %f %f %f",&pid,&kind,now,now+1,now+2,now+3,now+4,now+5)==8);
                        for(int k=0;k<6;k++)assert(now[k]==was[k]);
                        input->headX=drift+jx;input->headZ=jz;input->headYaw=jt;frame(0);
                    }else{
                        input->headX=drift;input->headZ=0;input->headYaw=0;frame(0);
                        timeNs+=300000000;input->headX=0;frame(0);
                    }
                    assert(GetEnvironmentVariableA("DOCKALIGN_WHEEL_DOCK_V1",text,sizeof text));
                    assert(sscanf(text,"%lu %d %f %f %f %f %f %f",&pid,&kind,now,now+1,now+2,now+3,now+4,now+5)==8 && kind==1);
                    for(int h=0;h<2;h++){
                        double x=was[h*3]-drift,z=was[h*3+2],c=cos(jt),s=sin(jt);
                        double ex=back?was[h*3]:drift+jx+x*c-z*s,ez=back?was[h*3+2]:jz+x*s+z*c;
                        assert(fabs(now[h*3]-ex)<.00001 && fabs(now[h*3+2]-ez)<.00001 && fabs(now[h*3+1]-was[h*3+1])<.00001);
                    }
                    for(int k=0;k<5;k++)frame(0);
                }
                for(int k=0;k<200;k++)frame(0);
                puts("PASS running origin reset: paused step ignored, one-frame jump followed there and back");
            }
            // The player keeps moving after the app's last frame of the session.
            // Kept small: the LOCAL cycle below accepts live grips only within 4 cm.
            if(cycle==1 && !native){input->headX=.013f;input->headZ=-.012f;input->headYaw=.026f;}
            OK(closeSession(sess));
            if(cycle==1){
                // A full loader teardown also discards layer globals.
                OK(destroy(instance));
                OK(create(&ci,&instance));
                OK(systemId(instance,&systemInfo,&id));
            }
            tablePath[0]=0;onStart(1,NULL,NULL);
            OK(session(instance,&sci,&sess));
            // First return: the player has moved 1 cm, -1 cm and 0.02 rad and the
            // runtime announces no new origin. The dock must not follow the headset.
            // Second return: a new origin is announced and the same headset reads
            // zero again. Every number moves by that difference, the dock included.
            if(!native && cycle<2){
                const float mx=.01f,mz=-.01f,turn=.02f;
                input->headX=cycle?0:mx;input->headZ=cycle?0:mz;input->headYaw=cycle?0:turn;
                for(int h=0;h<2;h++){
                    // The bridge starts from the headset as it was when the session ended.
                    double ex=cycle?.013f:mx,ez=cycle?-.012f:mz,et=cycle?.026f:turn;
                    double x=first[h].x-ex,z=first[h].z-ez,c=cos(-et),s=sin(-et);
                    expected[h].x=cycle?(float)(x*c-z*s):first[h].x;
                    expected[h].z=cycle?(float)(x*s+z*c):first[h].z;
                }
            }
            if(cycle==1){
                OK(actionSet(instance,&aci,&set));
                for(int j=0;j<3;j++){
                    XrActionCreateInfo desc={XR_TYPE_ACTION_CREATE_INFO};
                    strcpy(desc.actionName,names[j]);
                    desc.actionType=j<2?XR_ACTION_TYPE_POSE_INPUT:XR_ACTION_TYPE_BOOLEAN_INPUT;
                    XrAction handle;OK(action(set,&desc,&handle));
                }
            }
            origin.referenceSpaceType=cycle==2?XR_REFERENCE_SPACE_TYPE_LOCAL:XR_REFERENCE_SPACE_TYPE_STAGE;
            OK(ref(sess,&origin,&world));
            for(int h=0;h<2;h++){
                XrActionSpaceCreateInfo grip={XR_TYPE_ACTION_SPACE_CREATE_INFO};
                grip.action=(XrAction)(uintptr_t)(h+1);
                XrSpace handle;OK(space(sess,&grip,&handle));
            }
            OK(attach(sess,&ai));
            frame(0);
            input->earlyReset=1;
            for(int type=0;type<2 && (native || cycle);type++){
                input->localReset=type;input->queueSpaceReset=1;
                XrEventDataBuffer notice={XR_TYPE_EVENT_DATA_BUFFER};
                OK(pPoll(instance,&notice));
            }
            input->earlyReset=0;
            input->tracked=0;
            for(int k=0;k<80;k++)frame(0);
            OK(button(sess,&click,&value));assert(!value.currentState);
            input->queueFocus=1;
            XrEventDataBuffer focus={XR_TYPE_EVENT_DATA_BUFFER};
            OK(pPoll(instance,&focus));
            for(int k=0;k<80;k++)frame(0);
            if(cycle==2 && !native){
                // LOCAL trusts only live grips, which sit where they always did.
                expected[0]=first[0];expected[1]=first[1];
                OK(button(sess,&click,&value));assert(!value.currentState);
                input->tracked=3;
                input->p[0].x+=.2f;input->p[1].x+=.2f;
                for(int k=0;k<50;k++)frame(0);
                OK(button(sess,&click,&value));assert(!value.currentState);
                input->p[0].x-=.2f;input->p[1].x-=.2f;
                for(int k=0;k<50;k++)frame(0);
            }
            OK(button(sess,&click,&value));
            if(native){assert(!value.currentState);continue;}
            assert(value.currentState && value.changedSinceLastSync);
            OK(button(sess,&click,&value));assert(!value.currentState);
            assert(frame(2));
            for(int h=0;h<2;h++){
                assert(fabs(output[h].x-expected[h].x)<.00001);
                assert(fabs(output[h].y-expected[h].y)<.00001);
                assert(fabs(output[h].z-expected[h].z)<.00001);
            }
            checkPulse();
            for(int k=0;k<80;k++)frame(0);
            OK(button(sess,&click,&value));assert(!value.currentState);
            OK(pWait(sess,&wi,&fs));OK(pBegin(sess,&bi));
            vli.displayTime=ei.displayTime=fs.predictedDisplayTime;
            OK(views(sess,&vli,&vs,2,&vc,vv));
            input->checkPixels=1;
            OK(pEnd(sess,&ei));assert(input->lastLayerCount==2 && !input->checkPixels);
            // The first controller alignment and every return must render
            // at the same depth. The headset preview also stays consistent.
            // Only the last return has the headset and the dock where they began.
            if(cycle==2)assert(fabs(input->disparity-dockDisparity)<.1);
            (void)returnedDisparity;
            returnedDisparity=input->disparity;
            // No grips on the first return. On the next, stable grips far
            // from both candidates must not validate or move the saved dock.
            if(cycle==1){
                input->tracked=3;
                input->p[0].x+=.4f;input->p[1].x+=.4f;
                for(int k=0;k<80;k++)frame(0);
                input->tracked=0;
                input->p[0].x-=.4f;input->p[1].x-=.4f;
            }
        }
        puts(native?"PASS native mode never requests restore":"PASS recreated sessions, focus gate, sleeping STAGE grips held through a headset move and carried across a moved origin, LOCAL mismatch and recovery, exact wheel pose and stereo cabinet");
        // 5. Wait for the new origin, then recreate a preview without a fresh grip lock.
        input->localReset=1;
        input->queueSpaceReset = 1;
        XrEventDataBuffer ev = {XR_TYPE_EVENT_DATA_BUFFER};
        OK(pPoll(instance, &ev));
        assert(!GetEnvironmentVariableA("DOCKALIGN_WHEEL_DOCK_V1",NULL,0));
        OK(pWait(sess, &wi, &fs));
        OK(pBegin(sess, &bi));
        vli.displayTime = fs.predictedDisplayTime;
        OK(views(sess, &vli, &vs, 2, &vc, vv));
        ei.displayTime = fs.predictedDisplayTime;
        OK(pEnd(sess, &ei));
        assert(input->lastLayerCount == 1);
        input->displayTimeOverride = 2010000000LL;
        input->tracked = 0;
        input->checkPixels = 1;
        OK(pWait(sess,&wi,&fs));OK(pBegin(sess,&bi));
        vli.displayTime=ei.displayTime=fs.predictedDisplayTime;
        OK(views(sess,&vli,&vs,2,&vc,vv));
        OK(pEnd(sess,&ei));
        assert(input->lastLayerCount == 2 && !input->checkPixels);
        for(int k=0;k<80;k++)frame(0);
        OK(button(sess,&click,&value));assert(!value.currentState);
        puts("PASS stereo cabinet overlay, non-render skip, wheel/table/wheel lifecycle and reference reset");
        PFN_xrDestroySession pDestSess;
        GET(xrDestroySession, pDestSess);
        OK(pDestSess(sess));
    }
    OK(destroy(instance));
    if (testCtx) ID3D11DeviceContext_Release(testCtx);
    if (testD3d) ID3D11Device_Release(testD3d);
    if(getenv("TEST_WHEEL")){
        OK(create(&ci,&instance));
        OK(destroy(instance));
        if(getenv("TEST_NEXT_GAME")){
            strcpy(tablePath,"another.vpx");
            onStart(1,NULL,NULL);
            assert(!GetEnvironmentVariableW(L"DOCKALIGN_PENDING",NULL,0));
        }
    }
    // Model VPX flushing the final position after the layer shuts down.
    if(getenv("TEST_FINAL_Y")){
        Sleep(550);
        FILE *ini=fopen("settings/VPinballX.ini","w");assert(ini);
        // A migrated 6935 profile retains stale legacy keys. The delivered
        // height is 102 cm. Room Z starts at 102 - 87 - 1 + 3 = 17 cm.
        fprintf(ini,"[PlayerVR]\nOrientation = 17\nTableX = 0\nTableY = 0\nTableZ = 0\n"
            "RoomYaw = 0\nRoomOffsetX = -32\nRoomOffsetY = %s\nRoomOffsetZ = %.6f\n",getenv("TEST_FINAL_Y"),
            14+100*(getenv("TEST_STANDARD")?strtod(getenv("TEST_STANDARD"),NULL):0));
        fclose(ini);
    }
    return 0;
}
#endif
