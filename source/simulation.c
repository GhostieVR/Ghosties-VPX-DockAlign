#include <assert.h>
#include <math.h>
#include <openxr/openxr_loader_negotiation.h>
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
} Input;
#ifdef MOCK
static Input input;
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
    *s = (XrSession)4;
    return XR_SUCCESS;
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
    int hand = s == (XrSpace)2;
    o->locationFlags = XR_SPACE_LOCATION_POSITION_VALID_BIT;
    if (input.tracked & (1 << hand))
        o->locationFlags |= XR_SPACE_LOCATION_POSITION_TRACKED_BIT;
    o->pose.position = input.p[hand];
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL views(XrSession s, const XrViewLocateInfo *i, XrViewState *v, uint32_t n,
                                 uint32_t *c, XrView *out) {
    *c = 2;
    out[0].pose.position.y = 1.73f;
    return XR_SUCCESS;
}
static XrResult XRAPI_CALL button(XrSession s, const XrActionStateGetInfo *i, XrActionStateBoolean *o) {
    o->currentState = input.held;
    o->isActive = 1;
    o->changedSinceLastSync = 0;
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
    MAP(xrCreateSession, session)
    MAP(xrCreateActionSet, actionSet)
    MAP(xrCreateAction, action)
    MAP(xrCreateActionSpace, space)
    MAP(xrLocateSpace, locate)
    MAP(xrLocateViews, views)
    MAP(xrGetActionStateBoolean, button)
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
static Event onStart;
static unsigned msgId(const char *group,const char *name){
    assert(!strcmp(group,"VPX"));
    int versioned=getenv("TEST_VERSIONED_MESSAGES")!=NULL;
    if(!strcmp(name,versioned?"OnGameStart:1":"OnGameStart"))return 1;
    if(!strcmp(name,versioned?"GetAPI:1":"GetAPI"))return 2;
    return 3;
}
static void sub(unsigned endpoint,unsigned id,Event cb,void *ctx){assert(id==1 && !onStart);onStart=cb;}
static void unsub(unsigned id,Event cb,void *ctx){assert(id==1 && cb==onStart);onStart=NULL;}
static char tablePath[131072];
typedef struct {const char *path;float width,height;} MockInfo;
static void tableInfo(MockInfo *t){t->path=tablePath;}
static struct {void *info;void (*table)(MockInfo*);} mockPlayer={NULL,tableInfo};
static struct {int version; void *info;void (*table)(MockInfo*);} playerV1={1,NULL,tableInfo};
static void broadcast(unsigned endpoint,unsigned id,void *out){
    assert(id==2);
    *(void**)out=getenv("TEST_VERSIONED_MESSAGES")?(void*)&playerV1:(void*)&mockPlayer;
}
static void releaseId(unsigned id){}
static struct {
    void *endpoint,*info;
    unsigned (*id)(const char*,const char*);
    void (*subscribe)(unsigned,unsigned,Event,void*);
    void (*unsubscribe)(unsigned,Event,void*);
    void (*broadcast)(unsigned,unsigned,void*);
    void *send;
    void (*release)(unsigned);
} messages={(void*)msgId,NULL,msgId,sub,unsub,broadcast,NULL,releaseId};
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
        strcpy(tablePath,"first.vpx");
        assert(onStart);onStart(1,NULL,NULL);
        wchar_t captured[32];
        assert(GetEnvironmentVariableW(L"DOCKALIGN_TABLE",captured,32)==9 && !wcscmp(captured,L"first.vpx"));
        void (*unload)(void)=(void (*)(void))GetProcAddress(plugin,"DockAlignPluginUnload");
        unload();
        assert(!onStart && !GetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL,0));
        load(2,hostAPI());
        assert(WideCharToMultiByte(CP_UTF8,0,file,-1,tablePath,sizeof tablePath,NULL,NULL));
        assert(onStart);onStart(1,NULL,NULL);
        puts("PASS game-start table discovery after plugin reload");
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
    XrSession sess;
    OK(session(instance, &sci, &sess));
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
    input->tracked = 3;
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
            assert(fabs(output[h].y - .88) < .00001);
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
    assert(frame(1) && fabs(output[0].y-1.03f)<.00001);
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
    assert(frame(1) && fabs(output[0].y-1.03f)<.00001);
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
    assert(fabs(output[1].x - output[0].x - native) < .00001 && fabs(output[0].y - 1.02) < .00001);
    checkPulse();
    puts("PASS live profile reload and legacy width ignored and height adjustment retained.");
    if(getenv("TEST_WHEEL")){
        tablePath[0]=0;
        onStart(1,NULL,NULL);
        const char *setting=getenv("TEST_WHEEL_LIFT");
        wchar_t before[32],after[32];
        assert(GetEnvironmentVariableW(L"DOCKALIGN_PENDING",before,32));
        if(setting && !strcmp(setting,"native")){
            assert(frame(2));
            assert(fabs(output[0].y-input->p[0].y)<.00001);
            puts("PASS optional native two-press wheel");
        }else{
            int cm=36,pct=140;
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
    OK(destroy(instance));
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
            "RoomYaw = 0\nRoomOffsetX = -32\nRoomOffsetY = %s\nRoomOffsetZ = 14\n",getenv("TEST_FINAL_Y"));
        fclose(ini);
    }
    return 0;
}
#endif
