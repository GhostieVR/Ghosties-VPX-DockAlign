#define WIN32_LEAN_AND_MEAN
#include <math.h>
#include <openxr/openxr_loader_negotiation.h>
#include <stdbool.h>
#include <stdio.h>
#include <string.h>
#include <windows.h>
#include <mmsystem.h>
#include <wchar.h>
#include "NativeScale.h"
#include "cabinet_xr.h"

typedef XrVector3f Point;
typedef struct {
    Point left, right;
} Pair;
typedef struct {
    double width, right, forward, up; // width is retained only for old cabinet.txt readers
    double nativeWidth, span, scale;
    double standard; // metres added to the delivered height by standard-height.txt, else 0
} Profile;
typedef struct {
    int count;
    XrTime first, last;
    Pair anchor;
    double sum[2][3];
} Samples;

static Profile profile;
static Samples samples;
// Only the most recent tracked positions in the current reference space are eligible.
static struct { XrTime time; Pair pair; } history[192];
static int head, count;
static XrSpace historyBase, lastBase;
static Profile lastProfile;
static Pair lastLock;
static bool haveLock, resume, tracking;
static bool wheel, assistWheel, wheelSupported;
static XrTime wheelSpaceChangeTime;
static XrSession currentSession;
static ULONGLONG firstFocus;
static bool placedThisSession;
static float wheelLift, wheelScale;
static XrTime lastFrame, retryAt;
static int resumes, stopRetries, idleFrames;
static wchar_t logPath[32768];
static wchar_t profilePath[32768];
static SRWLOCK lock = SRWLOCK_INIT;
static PFN_xrGetInstanceProcAddr nextProc;
static PFN_xrCreateAction createAction;
static PFN_xrCreateActionSpace createSpace;
static PFN_xrLocateSpace locate;
static PFN_xrLocateViews views;
static PFN_xrGetActionStateBoolean button;
static PFN_xrDestroyInstance destroy;
static PFN_xrCreateSession createSession;
static PFN_xrDestroySession destroySession;
static PFN_xrWaitFrame waitFrame;
static PFN_xrEndFrame endFrame;
static PFN_xrPollEvent pollEvent;
static XrAction left, right, stick;
// VPX's own actions for the Quest controls, read (never changed) to animate the models.
enum { Q_TRIGGER, Q_SQUEEZE, Q_STICK_X, Q_STICK_Y, Q_STICK_CLICK, Q_PRIMARY, Q_SECONDARY, Q_MENU, Q_COUNT };
static XrAction questAction[2][Q_COUNT];
static PFN_xrGetActionStateFloat axis;
static XrSpace leftSpace, rightSpace;
static bool active, queried, finished, pendingStop, releaseButton, ready;
static bool lastShouldRender;
static XrTime start, pairTime;
static XrSpace pairBase;
static Pair result, rawResult, rawPending;
static ULONGLONG stopAfter;
static bool pluginEndsPlacement, warned, passthrough, announced;
static unsigned waitingFrames;
enum Cue { CUE_OFF, CUE_TAP, CUE_CHIME, CUE_DEFAULT, CUE_INFORMATION, CUE_WARNING, CUE_VOICE };
static wchar_t capturePath[32768];
static wchar_t soundSettings[32768], cueFiles[4][32768];
static enum Cue lockCue, pendingCue, missingCue, timeoutCue;
static bool lostTracking;
static ULONGLONG voiceUntil;
static ULONGLONG earliestLockCue, pendingCueTime;

static void siblingPath(wchar_t *out, const wchar_t *file, const wchar_t *name) {
    const wchar_t *slash=wcsrchr(file,L'\\');
    const wchar_t *forward=wcsrchr(file,L'/');
    if(forward && (!slash || forward>slash))slash=forward;
    out[0]=0;
    if(!slash)return;
    size_t prefix=(size_t)(slash-file)+1;
    if(prefix+wcslen(name)>=32768)return;
    wmemcpy(out,file,prefix);
    wcscpy(out+prefix,name);
}

static void findSoundFiles(void) {
    static wchar_t layerFile[32768];
    HMODULE module;
    if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        (LPCWSTR)&findSoundFiles,&module))return;
    DWORD length=GetModuleFileNameW(module,layerFile,32768);
    if(!length || length>=32768)return;
    siblingPath(cueFiles[0],layerFile,L"Soft tap.wav");
    siblingPath(cueFiles[1],layerFile,L"Rising chime.wav");
    siblingPath(cueFiles[2],layerFile,L"Check controllers.wav");
    siblingPath(cueFiles[3],layerFile,L"Alignment timeout.wav");
}

static enum Cue parseCue(const char *value, enum Cue fallback) {
    const char *keys[]={"off","tap","chime","default","information","warning"};
    for(size_t i=0;i<sizeof(keys)/sizeof(keys[0]);i++)
        if(!strcmp(value,keys[i]))return (enum Cue)i;
    return fallback;
}

static bool playCue(enum Cue cue) {
    switch(cue){
        case CUE_TAP:
        case CUE_CHIME: return PlaySoundW(cueFiles[cue-CUE_TAP],NULL,SND_FILENAME|SND_ASYNC|SND_NODEFAULT)!=0;
        case CUE_DEFAULT: return MessageBeep(MB_OK)!=0;
        case CUE_INFORMATION: return MessageBeep(MB_ICONASTERISK)!=0;
        case CUE_WARNING: return MessageBeep(MB_ICONEXCLAMATION)!=0;
        default: return false;
    }
}

static void alert(enum Cue cue,int file) {
    if(cue!=CUE_VOICE){playCue(cue);return;}
    if(PlaySoundW(cueFiles[file],NULL,SND_FILENAME|SND_ASYNC|SND_NODEFAULT))
        voiceUntil=GetTickCount64()+4500;
    else playCue(CUE_WARNING);
}

static enum Cue alertChoice(const char *key,enum Cue fallback) {
    return !strcmp(key,"voice")?CUE_VOICE:parseCue(key,fallback);
}

static void playStartCue(void) {
    char startKey[32]={0},lockKey[32]={0},missingKey[32]={0},timeoutKey[32]={0};
    FILE *file=_wfopen(soundSettings,L"r");
    if(file){
        fscanf(file,"%31s %31s %31s %31s",startKey,lockKey,missingKey,timeoutKey);
        fclose(file);
    }
    enum Cue startCue=parseCue(startKey,CUE_TAP);
    lockCue=parseCue(lockKey,CUE_CHIME);
    // Respect old profiles that explicitly muted both cues.
    enum Cue fallback=startCue==CUE_OFF && lockCue==CUE_OFF ? CUE_OFF : CUE_VOICE;
    missingCue=alertChoice(missingKey,fallback);
    timeoutCue=alertChoice(timeoutKey,fallback);
    if(GetTickCount64()<voiceUntil)PlaySoundW(NULL,NULL,0);
    voiceUntil=0;
    if(!tracking)startCue=CUE_OFF;
    pendingCue=CUE_OFF;
    // A pair that is already still can lock in this frame. Give the start cue
    // time to play before requesting the success sound.
    unsigned cueGap=startCue==CUE_TAP?250:450;
    earliestLockCue=playCue(startCue)?GetTickCount64()+cueGap:0;
}

static void playLockCue(void) {
    if(lockCue==CUE_OFF)return;
    if(GetTickCount64()>=earliestLockCue)playCue(lockCue);
    else{
        pendingCue=lockCue;
        pendingCueTime=earliestLockCue;
    }
}

static void playPendingCue(void) {
    if(pendingCue!=CUE_OFF && GetTickCount64()>=pendingCueTime){
        playCue(pendingCue);
        pendingCue=CUE_OFF;
    }
}

static void report(const char *message) {
    FILE *file = _wfopen(logPath, L"a");
    if (file) {
        fprintf(file, "%s\n", message);
        fclose(file);
    }
}

// Record the delivered pair and room calibration inputs before VPX writes its final offsets.
// Store the source and baseline so a later import cannot stack corrections.
static ULONGLONG lastToken;
static void startSaver(void){
    static wchar_t flag[32768],exe[32768],cmd[32768];
    siblingPath(flag,profilePath,L"auto-save.txt");
    if(!lastToken || GetFileAttributesW(flag)==INVALID_FILE_ATTRIBUTES)return;
    HMODULE mod;
    if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        (LPCWSTR)&startSaver,&mod))return;
    DWORD n=GetModuleFileNameW(mod,exe,32768);
    if(!n || n>=32768)return;
    wchar_t *p=wcsrchr(exe,L'\\');if(!p)return;*p=0;
    p=wcsrchr(exe,L'\\');if(!p || _wcsicmp(p,L"\\layer") || n>32700)return;
    wcscpy(p,L"\\DockAlign.exe");
    swprintf(cmd,32768,L"\"%ls\" --finish-alignment %llu",exe,lastToken);
    STARTUPINFOW si={0};si.cb=sizeof(si);
    PROCESS_INFORMATION pi={0};
    if(CreateProcessW(exe,cmd,NULL,NULL,FALSE,CREATE_NO_WINDOW,NULL,NULL,&si,&pi)){
        CloseHandle(pi.hThread);CloseHandle(pi.hProcess);
    }else report("Could not start automatic save. Open DockAlign to review.");
    lastToken=0;
}
#include "TableFiles.h"
static void recordLock(void) {
    const wchar_t *cmd=GetCommandLineW();
    const char *source=getenv("DOCKALIGN_PRIVATE_CAPTURE")?"private":"normal";
    if(!strcmp(source,"normal")){
        for(;*cmd;cmd++)
            if((*cmd==L'-'||*cmd==L'/') && (!_wcsnicmp(cmd+1,L"ini",3)||!_wcsnicmp(cmd+1,L"prefpath",8)))
                source="custom";
    }
    // Persist the originating family even if DockAlign switches players before exit.
    if(GetEnvironmentVariableW(L"DOCKALIGN_VPX109",NULL,0))
        source=!strcmp(source,"private")?"private109":!strcmp(source,"normal")?"normal109":"custom109";
    FILETIME ft;
    GetSystemTimePreciseAsFileTime(&ft);
    ULARGE_INTEGER token;
    token.LowPart=ft.dwLowDateTime;token.HighPart=ft.dwHighDateTime;
    // Match the yaw and lateral offset VPX derives from this exact pair.
    double angle=atan2(-(result.right.z-result.left.z),result.right.x-result.left.x);
    double yaw=angle*57.29577951308232;
    double x=-50*((result.right.x+result.left.x)*cos(angle)-(result.right.z+result.left.z)*sin(angle));
    FILE *out=_wfopen(capturePath,L"wb");
    if(!out){report("Could not record this lock for height capture.");return;}
    double y=-50*((result.right.x+result.left.x)*sin(angle)+(result.right.z+result.left.z)*cos(angle));
    static wchar_t table[32768];
    static char utf[131072];
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_TABLE",table,32768);
    if(!n || n>=32768 || wcscmp(table,motionTable)!=0){
        fclose(out);DeleteFileW(capturePath);
        report("Table identity changed. Align again before saving a position.");
        return;
    }
    if(!WideCharToMultiByte(CP_UTF8,0,table,-1,utf,sizeof utf,NULL,NULL))utf[0]=0;
    fprintf(out,"v4 %llu %lu %s %.8f %.8f %.8f %.8f %.8f %.8f %.8f %.8f %.8f %.8f %.8f\n%s\n",
        token.QuadPart,GetCurrentProcessId(),source,profile.up,yaw,x,y,profile.width,profile.right,profile.forward,profile.scale,
        50.0*(result.left.y+result.right.y),profile.span*profile.scale*100,profile.nativeWidth*100,utf);
    static wchar_t host[32768];
    n=GetModuleFileNameW(NULL,host,32768);
    if(!n || n>=32768 || !WideCharToMultiByte(CP_UTF8,0,host,-1,utf,sizeof utf,NULL,NULL))utf[0]=0;
    fprintf(out,"%s\n",utf);
    const wchar_t *keys[]={L"OverrideLockbarWidth",L"OverrideLockbarHeight",L"LockbarHeight",
        L"ControllerCabWidthOffset",L"ControllerCabYOffset",L"ControllerCabZOffset",L"TableOffsetZ"};
    for(int i=0;i<7;i++){
        wchar_t value[128];
        const wchar_t *section=i==2?L"Player":L"PlayerVR";
        GetPrivateProfileStringW(section,keys[i],L"",value,128,globalIni);
        if(i==6){
            wchar_t local[128];
            if(GetPrivateProfileStringW(section,keys[i],L"",local,128,tableIni))wcscpy(value,local);
        }
        fprintf(out,"%ls=%ls\n",keys[i],value);
    }
    // Lets a table-only save keep the height the standard gave this table.
    fprintf(out,"StandardHeight=%.8f\n",profile.standard);
    if(!fclose(out)){
        lastToken=token.QuadPart;
        if(GetEnvironmentVariableW(L"DOCKALIGN_VPX109",NULL,0)){
            wchar_t id[32];
            swprintf(id,32,L"%llu",lastToken);
            SetEnvironmentVariableW(L"DOCKALIGN_PENDING",id);
        }
    }
}

static bool profileLocal;
static bool readProfile(void) {
    char values[200];
    static wchar_t local[32768];
    bool useLocal=tableFile(local,L".position") && GetFileAttributesW(local)!=INVALID_FILE_ATTRIBUTES;
    profileLocal=useLocal;
    FILE *file = _wfopen(useLocal?local:profilePath, L"r");
    if (!file)
        return false;
    bool ok = fgets(values, sizeof values, file) != NULL;
    fclose(file);
    if (!ok)
        return false;
    Profile p={0};
    if (sscanf(values, "%lf %lf %lf %lf", &p.width, &p.right, &p.forward, &p.up) != 4 ||
        !(p.width >= 0.1 && p.width <= 1.5 && fabs(p.right) <= 1 && fabs(p.forward) <= 1 && fabs(p.up) <= 1))
        return false;
    // The old cabinet width is never interpreted as a percentage.
    static wchar_t scaleFile[32768];
    siblingPath(scaleFile,profilePath,L"scale-percent.txt");
    p.scale=1.0;
    FILE *scale=_wfopen(scaleFile,L"r");
    if(scale){
        double percent;
        int parsed=fscanf(scale,"%lf",&percent);
        fclose(scale);
        if(parsed!=1 || !(percent>=10 && percent<=200))return false;
        p.scale=percent/100.;
    }else if(GetFileAttributesW(scaleFile)!=INVALID_FILE_ATTRIBUTES)return false;
    profile = p;
    return true;
}

// VPX puts the front of the playfield one glass height below the docked controllers,
// and authors choose that height freely, so tables land at different heights.
// Cancel the author's value and use VPX's default 210 units for every table, so one
// Raise player fits them all. A table with its own saved position keeps it untouched.
// standard-height.txt is a support override: "off", or another distance in cm.
static void standardHeight(void) {
    static wchar_t file[32768],table[32768];
    profile.standard=0;
    siblingPath(file,profilePath,L"standard-height.txt");
    double want=-1;
    FILE *f=_wfopen(file,L"r");
    if(f){
        char word[32]="",*end=word;
        int parsed=fscanf(f,"%31s",word);
        fclose(f);
        if(parsed==1 && !strcmp(word,"off")){
            report("Standard height off. Tables sit where their authors put them (standard-height.txt).");
            return;
        }
        if(parsed==1)want=strtod(word,&end);
        if(parsed!=1 || end==word || *end || !(want>=0 && want<=40)){
            report("Standard height ignored. standard-height.txt must hold off or one number from 0 to 40 (cm).");
            return;
        }
    }
    if(profileLocal){
        report("Standard height not used. This table has its own saved position.");
        return;
    }
    double glass;
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_TABLE",table,32768);
    if(!n || n>=32768 || !nativeGlassBottom(table,&glass)){
        report("Standard height not used. Could not read this table's glass height.");
        return;
    }
    double scale=fmax(.1,fmin(2.,profile.scale));
    glass*=scale;
    if(want<0)want=210*(2.54*1.0625/50.)*scale; // no file
    double move=glass-want/100;
    if(fabs(profile.up+move)>1){
        report("Standard height not used. The result would leave the 100 cm range.");
        return;
    }
    profile.standard=move;
    char message[200];
    snprintf(message,sizeof message,"Standard height. Table glass %.1f cm, wanted %.1f cm, table moved %+.1f cm.",
             glass*100,want,move*100);
    report(message);
}

static double distance(Point a, Point b) { return hypot(hypot(a.x - b.x, a.z - b.z), a.y - b.y); }

static bool credible(Point p) { return fabs(p.x) < 1000 && fabs(p.y) < 1000 && fabs(p.z) < 1000; }

// Save only the measured dock, never a table offset, scaled panel or XR handle.
// The layer DLL can unload between games. A PID-bound process variable survives
// that unload but cannot carry placement into a separately launched player.
#define DOCK_MEMORY "DOCKALIGN_WHEEL_DOCK_V1"
static PFN_xrCreateReferenceSpace createReference;
static XrSpace stageSpace, restoreBase;
static Pair savedDock;
static bool savedStage, wantRestore, armed, replaying, focused;
static XrTime visibleSince, pulseTime;

static Pair wheelPair(Pair raw){
    double dx=raw.right.x-raw.left.x, dz=raw.right.z-raw.left.z;
    double extra=(wheelScale-1)/2;
    double lift=wheelLift-hypot(dx,dz)*extra*9/16;
    raw.left.x-=dx*extra; raw.right.x+=dx*extra;
    raw.left.z-=dz*extra; raw.right.z+=dz*extra;
    raw.left.y+=lift; raw.right.y+=lift;
    return raw;
}

// Use the same display offset on first alignment and return. Start from
// measured grips so repeated returns cannot accumulate the correction.
static void setWheelAnchor(XrSpace base,Pair raw){
    double rdx = raw.right.x - raw.left.x;
    double rdz = raw.right.z - raw.left.z;
    double rspan = hypot(rdx, rdz);
    if (rspan >= 0.15 && credible(raw.left) && credible(raw.right)) {
        CabinetAnchor anc = {0};
        anc.valid = true;
        anc.fromControllers = true;
        anc.space = base;
        anc.left = raw.left;
        anc.right = raw.right;
        anc.midpoint = (Point){
            0.5f * (raw.left.x + raw.right.x),
            0.5f * (raw.left.y + raw.right.y),
            0.5f * (raw.left.z + raw.right.z),
        };
        anc.axisX = (Point){(float)(rdx / rspan), 0.f, (float)(rdz / rspan)};
        anc.axisU = (Point){0.f, 1.f, 0.f};
        // OpenXR U x X points down -Z for an upright user facing -Z.
        anc.axisF = (Point){anc.axisX.z, 0.f, -anc.axisX.x};
        anc.midpoint=cabinetDisplayPosition(anc.midpoint,anc.axisF);
        anc.left=cabinetDisplayPosition(anc.left,anc.axisF);
        anc.right=cabinetDisplayPosition(anc.right,anc.axisF);
        anc.span = rspan;
        cabinetXrSetAnchor(&anc);
    }
}

static void rememberDock(XrSpace base,Pair p){
    char buf[256];
    snprintf(buf,sizeof buf,"%lu %d %.9g %.9g %.9g %.9g %.9g %.9g",GetCurrentProcessId(),
        base==stageSpace,p.left.x,p.left.y,p.left.z,p.right.x,p.right.y,p.right.z);
    SetEnvironmentVariableA(DOCK_MEMORY,buf);
}

static bool readDock(void){
    char buf[256];
    DWORD n=GetEnvironmentVariableA(DOCK_MEMORY,buf,sizeof buf);
    unsigned long pid; int stage;
    Point *a=&savedDock.left,*b=&savedDock.right;
    if(!n || n>=sizeof buf || sscanf(buf,"%lu %d %f %f %f %f %f %f",&pid,&stage,
        &a->x,&a->y,&a->z,&b->x,&b->y,&b->z)!=8 || pid!=GetCurrentProcessId())return false;
    savedStage=stage==1;
    double span=hypot(a->x-b->x,a->z-b->z);
    return credible(*a) && credible(*b) && span>=.15 && span<=1.5 && fabs(a->y-b->y)<=.12;
}

// The runtime may put the STAGE origin somewhere new for every session (Virtual
// Desktop announces a new one at each session start). The saved dock is then
// replayed relative to wherever that origin landed. The headset is the only
// thing tracked on both sides of the change: take its pose in the last frame of
// one session and in the first frame of the next, assume the player did not
// move in between, and carry the dock across. Yaw comes from the line between
// the eyes, which stays level while the player looks down at the cabinet.
#define DOCK_TRACE "DOCKALIGN_DOCK_TRACE_V1"
typedef struct { Point p; double yaw; ULONGLONG tick; bool valid; } HeadMark;
// plain: the dock as every earlier build would replay it. bridged: the same dock
// carried across each session change. head: the headset at the end of the session
// that both pairs are expressed in.
// headTime: the OpenXR time the head pose was read for.
typedef struct { Pair plain, bridged; HeadMark head; XrTime headTime; bool valid; } DockTrace;
static DockTrace trace, beforeBridge;
static Pair dockBeforeBridge;
static HeadMark liveHead, startHead;
static bool bridgeOn=true, bridgeDone, bridgeMoved, measuredLive, replayedThisSession, lateLogged;
// The runtime announced a new STAGE origin during this session.
static bool originMoved;
// Layer-owned VIEW and STAGE spaces read the headset between the app's frames:
// after its last frame of a session, and on both sides of an origin change.
static XrSpace ownView, ownStage;
static XrTime markTime, originChangeTime;
static LARGE_INTEGER markQpc;
static HeadMark frameHead;
static bool headOriginOk, ownOk, viewChecked, altValid;
static Pair altDock;

static void saveTrace(void){
    if(!trace.valid){SetEnvironmentVariableA(DOCK_TRACE,NULL);return;}
    char buf[512];
    const Pair *a=&trace.plain,*b=&trace.bridged;
    snprintf(buf,sizeof buf,"%lu %.9g %.9g %.9g %.9g %.9g %.9g %.9g %.9g %.9g %.9g %.9g %.9g %d %.9g %.9g %.9g %.9g %llu %lld",
        GetCurrentProcessId(),a->left.x,a->left.y,a->left.z,a->right.x,a->right.y,a->right.z,
        b->left.x,b->left.y,b->left.z,b->right.x,b->right.y,b->right.z,
        trace.head.valid,trace.head.p.x,trace.head.p.y,trace.head.p.z,trace.head.yaw,
        (unsigned long long)trace.head.tick,(long long)trace.headTime);
    SetEnvironmentVariableA(DOCK_TRACE,buf);
}

static void readTrace(void){
    char buf[512];
    unsigned long pid; int have; unsigned long long tick; long long headTime=0;
    DockTrace t={0};
    Pair *a=&t.plain,*b=&t.bridged;
    trace=t;
    DWORD n=GetEnvironmentVariableA(DOCK_TRACE,buf,sizeof buf);
    if(!n || n>=sizeof buf || sscanf(buf,"%lu %f %f %f %f %f %f %f %f %f %f %f %f %d %f %f %f %lf %llu %lld",&pid,
        &a->left.x,&a->left.y,&a->left.z,&a->right.x,&a->right.y,&a->right.z,
        &b->left.x,&b->left.y,&b->left.z,&b->right.x,&b->right.y,&b->right.z,
        &have,&t.head.p.x,&t.head.p.y,&t.head.p.z,&t.head.yaw,&tick,&headTime)!=20 || pid!=GetCurrentProcessId())return;
    t.head.valid=have==1;t.head.tick=tick;t.headTime=headTime;
    t.valid=credible(a->left) && credible(a->right) && credible(b->left) && credible(b->right);
    if(t.valid)trace=t;
}

static void forgetTrace(void){
    trace.valid=false;
    SetEnvironmentVariableA(DOCK_TRACE,NULL);
}

// A freshly measured dock in the current STAGE origin replaces both pairs.
static void measuredDock(XrSpace base,Pair raw){
    trace.valid=base!=XR_NULL_HANDLE && base==stageSpace;
    trace.plain=trace.bridged=raw;
    trace.head.valid=false;
    altValid=false;
    bridgeDone=true;bridgeMoved=false;
    beforeBridge.valid=false; // Never undo back past a pair measured in this session.
    saveTrace();
}

static Point bridgePoint(Point p,HeadMark from,HeadMark to){
    double turn=to.yaw-from.yaw,c=cos(turn),s=sin(turn);
    double x=p.x-from.p.x,z=p.z-from.p.z;
    // STAGE height is measured from the floor in every session. Keep it.
    return (Point){(float)(to.p.x+x*c-z*s),p.y,(float)(to.p.z+x*s+z*c)};
}

static bool ownHead(XrTime t,HeadMark *out){
    if(!ownView || !ownStage || !locate || t<=0)return false;
    XrSpaceLocation l={XR_TYPE_SPACE_LOCATION};
    const XrSpaceLocationFlags need=XR_SPACE_LOCATION_POSITION_VALID_BIT|XR_SPACE_LOCATION_ORIENTATION_VALID_BIT|
        XR_SPACE_LOCATION_POSITION_TRACKED_BIT|XR_SPACE_LOCATION_ORIENTATION_TRACKED_BIT;
    if(locate(ownView,ownStage,t,&l)!=XR_SUCCESS || (l.locationFlags&need)!=need)return false;
    XrQuaternionf q=l.pose.orientation;
    double dx=1-2*(q.y*q.y+q.z*q.z),dz=2*(q.x*q.z-q.w*q.y);
    if(hypot(dx,dz)<.5)return false;
    HeadMark m={{l.pose.position.x,l.pose.position.y,l.pose.position.z},atan2(dz,dx),GetTickCount64(),true};
    if(!credible(m.p))return false;
    *out=m;
    return true;
}

static double turnDeg(double from,double to){
    return remainder(to-from,6.283185307179586)*57.29577951308232;
}

// The app stops drawing some time before the session ends, and the player keeps
// moving. Take the headset once more as late as the old origin still answers.
static void lateHead(void){
    if(!trace.valid || !trace.head.valid || !headOriginOk || !ownOk || !markTime || !ownView || !ownStage)return;
    LARGE_INTEGER now,f;
    QueryPerformanceCounter(&now);QueryPerformanceFrequency(&f);
    double seconds=(double)(now.QuadPart-markQpc.QuadPart)/(double)f.QuadPart;
    if(seconds<0 || seconds>30)return;
    HeadMark m;
    char msg[240];
    XrTime when=markTime+(XrTime)(seconds*1e9);
    if(!ownHead(when,&m)){
        snprintf(msg,sizeof msg,"Headset pose unavailable at session end, %.2f s after the last frame.",seconds);
        report(msg);
        return;
    }
    double cm=hypot(m.p.x-frameHead.p.x,m.p.z-frameHead.p.z)*100;
    snprintf(msg,sizeof msg,"Headset at session end, %.2f s after the last frame: moved %.1f cm and %.1f deg since.",
        seconds,cm,turnDeg(frameHead.yaw,m.yaw));
    report(msg);
    if(cm>150)return;
    trace.head=m;
    trace.headTime=when;
    saveTrace();
}

static bool readDock(void);
static void rememberDock(XrSpace base,Pair p);
// Once per session, and only once a dock from an earlier session is needed.
static void applyBridge(void){
    if(bridgeDone || !startHead.valid || !trace.valid || !trace.head.valid || !stageSpace)return;
    bridgeDone=true;
    HeadMark from=trace.head,to=startHead;
    double seconds=(double)(to.tick-from.tick)/1000;
    char msg[400];
    if(to.tick<from.tick || seconds>120){
        snprintf(msg,sizeof msg,"Dock bridge skipped. %.0f s between the last and first headset pose.",seconds);
        report(msg);
        return;
    }
    beforeBridge=trace;
    bridgeMoved=false;
    // Without an announced origin change the saved numbers still mean the same
    // place. Measured on the owner's cabinet: 0.3 and 0.9 cm off unbridged. The
    // headset difference is then only the player moving.
    if(!originMoved){
        snprintf(msg,sizeof msg,"Session change with no new room origin. Dock replayed unchanged. Headset moved %.1f cm and %.1f deg in %.1f s.",
            hypot(to.p.x-from.p.x,to.p.z-from.p.z)*100,remainder(to.yaw-from.yaw,6.283185307179586)*57.29577951308232,seconds);
        report(msg);
        return;
    }
    // Virtual Desktop answers pose requests for past times in the CURRENT origin
    // (seen 0.66 s back on the owner's cabinet). Asking the new session where the
    // headset was at the very instant of the old session's last reading gives both
    // origins one shared instant, so movement during the change drops out.
    // Log only: the one grip-checked return on the owner's cabinet had it 2.5 to 2.9 cm
    // off where the frame-to-frame dock was 0.5 to 0.8 cm off.
    Pair moved={bridgePoint(trace.bridged.left,from,to),bridgePoint(trace.bridged.right,from,to)};
    altValid=false;
    if(trace.headTime>0 && markTime>trace.headTime){
        HeadMark then={0};
        double back=(double)(markTime-trace.headTime)/1e9;
        if(back<10 && ownHead(trace.headTime,&then)){
            Pair exact={bridgePoint(trace.bridged.left,from,then),bridgePoint(trace.bridged.right,from,then)};
            double apart=fmax(distance(exact.left,moved.left),distance(exact.right,moved.right));
            bool trust=apart<.20;
            snprintf(msg,sizeof msg,"Headset history %.2f s back: then %.0f cm from the new origin facing %.0f deg, first frame %.0f cm facing %.0f deg. "
                "Same-instant dock is %.1f cm from the frame-to-frame dock. %s.",back,
                hypot(then.p.x,then.p.z)*100,then.yaw*57.29577951308232,hypot(to.p.x,to.p.z)*100,to.yaw*57.29577951308232,
                apart*100,trust?"Logged only":"Too far apart");
            report(msg);
            if(trust){altDock=exact;altValid=true;}
        }else{
            snprintf(msg,sizeof msg,"Headset history %.2f s back unreadable. Using the first frame.",back);
            report(msg);
        }
    }
    double shift=fmax(distance(moved.left,trace.bridged.left),distance(moved.right,trace.bridged.right));
    trace.bridged=moved;
    bool use=bridgeOn && readDock() && savedStage;
    if(use){
        dockBeforeBridge=savedDock;
        savedDock=moved;
        rememberDock(stageSpace,moved);
        bridgeMoved=true;
    }
    saveTrace();
    snprintf(msg,sizeof msg,"Session change, %.1f s between headset poses. Headset was %.0f cm from the room origin facing %.0f deg, "
        "now %.0f cm facing %.0f deg: %.1f cm and %.1f deg apart in numbers. Dock %s %.1f cm.",
        seconds,hypot(from.p.x,from.p.z)*100,from.yaw*57.29577951308232,
        hypot(to.p.x,to.p.z)*100,to.yaw*57.29577951308232,
        hypot(to.p.x-from.p.x,to.p.z-from.p.z)*100,remainder(to.yaw-from.yaw,6.283185307179586)*57.29577951308232,
        use?"carried across by":"would be carried across by (bridge off)",shift*100);
    report(msg);
}

// A new origin was announced after the bridge used a pose from the old one.
static void undoBridge(void){
    if(!bridgeDone || !beforeBridge.valid)return;
    trace=beforeBridge;
    if(bridgeMoved){savedDock=dockBeforeBridge;rememberDock(stageSpace,savedDock);}
    bridgeDone=bridgeMoved=false;
    beforeBridge.valid=false;
    saveTrace();
}

// Close the session's books: both pairs and the last headset pose share its origin.
static void resolveJump(void);
// Only observe STAGE returns. Never use rejected grip samples for placement.
static enum { CHECK_NONE, CHECK_WAITING, CHECK_TRACKED, CHECK_FAR, CHECK_NO_TRACE } dockCheck;
static void finishDockCheck(const char *reason){
    if(dockCheck==CHECK_NONE)return;
    const char *detail=dockCheck==CHECK_FAR?"Settled grips outside the 15 cm check radius.":
        dockCheck==CHECK_TRACKED?"No settled pair in the saved tracking space.":
        dockCheck==CHECK_NO_TRACE?"Saved comparison unavailable.":
        "No tracked pair available for comparison.";
    char msg[240];
    snprintf(msg,sizeof msg,"Dock check unmeasured. %s %s",detail,reason);
    report(msg);
    dockCheck=CHECK_NONE;
}

static void endSessionTrace(void){
    finishDockCheck("Session ended.");
    resolveJump();
    applyBridge();
    if(trace.valid && liveHead.valid){
        trace.head=liveHead;
        trace.headTime=markTime;
        saveTrace();
    }
    lateHead();
    liveHead.valid=startHead.valid=false;
    // Later frames of this session share its origin. Never bridge between them.
    bridgeDone=true;
}

// Recent headset poses. When the runtime moves the room origin under a running
// session without saying where to (Virtual Desktop after the headset is adjusted
// or taken off), the headset itself appears to jump between two frames. That
// jump is the origin change, and the saved dock follows it.
// Measured on the owner's cabinet: the real change is one step between frames
// 4 to 8 ms apart (4 to 59 cm). The notice can arrive a second or more before
// it, while frames are paused; a step across such a pause is the player moving
// and must not be followed (doing so left the dock 4 to 13 cm off).
#define TRAIL 512
static HeadMark trail[TRAIL];
static XrTime trailTime[TRAIL];
static unsigned trailCount, trailChecked;
static bool jumpPending;
static XrTime jumpNoticed, watchUntil;
static int jumpsFollowed;

// Faster than a head can move: over 2 m/s or 500 deg/s between close frames.
static bool followStep(unsigned k){
    HeadMark a=trail[(k-1)%TRAIL],b=trail[k%TRAIL];
    XrTime ta=trailTime[(k-1)%TRAIL],tb=trailTime[k%TRAIL];
    if(tb<=ta)return false;
    double cm=hypot(b.p.x-a.p.x,b.p.z-a.p.z)*100,up=(b.p.y-a.p.y)*100,deg=turnDeg(a.yaw,b.yaw),ms=(double)(tb-ta)/1e6;
    if(ms>100 || !((cm>=1 && cm/ms>.2) || (fabs(deg)>=1 && fabs(deg)/ms>.5) || (fabs(up)>=1 && fabs(up)/ms>.2)))return false;
    if(!readDock() || !savedStage)return false;
    // Both poses are the same headset at the same moment, so the height
    // difference is the floor moving too.
    float lift=(float)(b.p.y-a.p.y);
    savedDock.left=bridgePoint(savedDock.left,a,b);savedDock.right=bridgePoint(savedDock.right,a,b);
    savedDock.left.y+=lift;savedDock.right.y+=lift;
    rememberDock(stageSpace,savedDock);
    if(trace.valid){
        trace.plain.left=bridgePoint(trace.plain.left,a,b);trace.plain.right=bridgePoint(trace.plain.right,a,b);
        trace.bridged.left=bridgePoint(trace.bridged.left,a,b);trace.bridged.right=bridgePoint(trace.bridged.right,a,b);
        trace.plain.left.y+=lift;trace.plain.right.y+=lift;trace.bridged.left.y+=lift;trace.bridged.right.y+=lift;
        trace.head.valid=false;
        saveTrace();
    }
    if(!bridgeDone)startHead.valid=false;
    jumpsFollowed++;
    // A jump after the games list was already put back: place it again.
    if(!jumpPending)wantRestore=wheel && assistWheel;
    char msg[240];
    snprintf(msg,sizeof msg,"Room origin moved while running. Headset jumped %.1f cm, %.1f deg and %.1f cm in height between two frames %.0f ms apart. Dock carried with it.",
        cm,deg,up,ms);
    report(msg);
    return true;
}

// Steps not looked at yet, no older than the given time.
static void followTrail(XrTime since){
    unsigned n=trailCount<TRAIL?trailCount:TRAIL,first=trailCount-n+1;
    if(trailChecked>first)first=trailChecked;
    for(unsigned k=first;k<trailCount;k++)if(trailTime[k%TRAIL]>since)followStep(k);
    trailChecked=trailCount;
}

// The games list waits this long after a notice before it is put back.
static void resolveJump(void){
    if(!jumpPending)return;
    jumpPending=false;
    followTrail(jumpNoticed-1000000000LL);
    if(!jumpsFollowed)report("No headset jump seen around the origin notice yet. Dock kept as it was.");
    wantRestore=wheel && assistWheel && readDock();
}

static void noteHead(XrSpace base,XrTime time,const XrView *v){
    if(!stageSpace || base!=stageSpace)return;
    double dx=v[1].pose.position.x-v[0].pose.position.x,dz=v[1].pose.position.z-v[0].pose.position.z;
    if(hypot(dx,dz)<.01){
        XrQuaternionf q=v[0].pose.orientation;
        dx=1-2*(q.y*q.y+q.z*q.z);dz=2*(q.x*q.z-q.w*q.y);
        if(hypot(dx,dz)<.5)return;
    }
    HeadMark m={{(v[0].pose.position.x+v[1].pose.position.x)/2,(v[0].pose.position.y+v[1].pose.position.y)/2,
        (v[0].pose.position.z+v[1].pose.position.z)/2},atan2(dz,dx),GetTickCount64(),true};
    if(!credible(m.p))return;
    trail[trailCount%TRAIL]=m;trailTime[trailCount%TRAIL]=time;trailCount++;
    if(watchUntil && time<watchUntil)followTrail(jumpNoticed-1000000000LL);
    else if(watchUntil){watchUntil=0;trailChecked=trailCount;}
    if(jumpPending && time-jumpNoticed>=1500000000LL)resolveJump();
    if(wheelSpaceChangeTime && time<wheelSpaceChangeTime)return;
    liveHead=frameHead=m;
    markTime=time;QueryPerformanceCounter(&markQpc);
    headOriginOk=true;
    if(!startHead.valid)startHead=m;
    if(!viewChecked){
        // The probe is trusted only where it agrees with the app's own eyes.
        viewChecked=true;
        HeadMark o;
        char msg[160];
        if(ownHead(time,&o)){
            double cm=distance(o.p,m.p)*100,deg=turnDeg(m.yaw,o.yaw);
            ownOk=cm<2 && fabs(deg)<2;
            snprintf(msg,sizeof msg,"Headset probe is %.1f cm and %.1f deg from the eye midpoint%s.",cm,deg,ownOk?"":". Not used");
        }else snprintf(msg,sizeof msg,"Headset probe unavailable. Session end uses the last frame.");
        report(msg);
    }
}

static bool nearDock(Pair raw,Pair dock,double limit){
    return distance(raw.left,dock.left)<limit && distance(raw.right,dock.right)<limit;
}

static void reportDockCheck(Pair raw,const char *ending){
    char msg[480],alt[120]="";
    if(altValid)snprintf(alt,sizeof alt," Same-instant dock off by %.1f and %.1f cm.",
        distance(raw.left,altDock.left)*100,distance(raw.right,altDock.right)*100);
    snprintf(msg,sizeof msg,"Dock check with live grips. Saved dock off by %.1f and %.1f cm (left, right), bridged dock off by %.1f and %.1f cm (%.1f and %.1f cm of that is height).%s %s",
        distance(raw.left,trace.plain.left)*100,distance(raw.right,trace.plain.right)*100,
        distance(raw.left,trace.bridged.left)*100,distance(raw.right,trace.bridged.right)*100,
        fabs(raw.left.y-trace.bridged.left.y)*100,fabs(raw.right.y-trace.bridged.right.y)*100,alt,ending);
    report(msg);
}

static XrResult XRAPI_CALL onReference(XrSession session,const XrReferenceSpaceCreateInfo *info,XrSpace *space){
    XrResult rc=createReference(session,info,space);
    if(rc==XR_SUCCESS && info->referenceSpaceType==XR_REFERENCE_SPACE_TYPE_STAGE){
        XrPosef p=info->poseInReferenceSpace;
        AcquireSRWLockExclusive(&lock);
        stageSpace=(!p.position.x && !p.position.y && !p.position.z && !p.orientation.x &&
            !p.orientation.y && !p.orientation.z && p.orientation.w==1)?*space:XR_NULL_HANDLE;
        ReleaseSRWLockExclusive(&lock);
    }
    return rc;
}

// Average a short, continuous window. Never substitute an old pose for missing tracking.
// Frames more than GAP apart restart the window, so replaying STILL plus one GAP always
// contains a span of at least STILL at any frame rate that tracks continuously.
// The sample minimum only guards against a sparse window. At 12 it could not be met
// inside the replayed history below 32 fps, so a still pair timed out instead of locking.
#define SAMPLE_GAP 100000000
#define SAMPLE_STILL 300000000
#define SAMPLE_MINIMUM 6
static bool sample(XrTime time, Pair p, Pair *out, Pair *rawOut) {
    double span = hypot(p.right.x - p.left.x, p.right.z - p.left.z);
    if (!credible(p.left) || !credible(p.right) || span < 0.15 || span > 1.5 ||
        fabs(p.left.y - p.right.y) > 0.12) {
        samples.count = 0;
        return false;
    }
    if (!samples.count || time <= samples.last || time - samples.last > SAMPLE_GAP ||
        distance(p.left, samples.anchor.left) > 0.015 || distance(p.right, samples.anchor.right) > 0.015) {
        samples = (Samples){.first = time, .anchor = p};
    }
    samples.last = time;
    samples.count++;
    Point hands[2] = {p.left, p.right};
    for (int i = 0; i < 2; i++) {
        samples.sum[i][0] += hands[i].x;
        samples.sum[i][1] += hands[i].y;
        samples.sum[i][2] += hands[i].z;
    }
    if (time - samples.first < SAMPLE_STILL || samples.count < SAMPLE_MINIMUM)
        return false;
    double *a = samples.sum[0], *b = samples.sum[1];
    double dx = b[0] - a[0], dz = b[2] - a[2], length = hypot(dx, dz);
    if (length < 0.12 * samples.count)
        return false;
    if (rawOut) {
        double n = samples.count;
        rawOut->left = (Point){a[0] / n, a[1] / n, a[2] / n};
        rawOut->right = (Point){b[0] / n, b[1] / n, b[2] / n};
    }
    if(wheel){
        *out=wheelPair((Pair){{a[0]/samples.count,a[1]/samples.count,a[2]/samples.count},
                              {b[0]/samples.count,b[1]/samples.count,b[2]/samples.count}});
        return true;
    }
    double x = dx / length, z = dz / length, divisor = 2.0 * samples.count;
    // OpenXR is right handed. Facing down the table is local -Z.
    double cx = (a[0] + b[0]) / divisor + profile.right * x + profile.forward * z;
    double cy = (a[1] + b[1]) / divisor + profile.up + profile.standard;
    double cz = (a[2] + b[2]) / divisor + profile.right * z - profile.forward * x;
    double half = profile.span * profile.scale / 2;
    out->left = (Point){cx - half * x, cy, cz - half * z};
    out->right = (Point){cx + half * x, cy, cz + half * z};
    return true;
}

static XrResult XRAPI_CALL onAction(XrActionSet set, const XrActionCreateInfo *info, XrAction *action) {
    XrResult rc = createAction(set, info, action);
    if (rc == XR_SUCCESS) {
        if (info->actionType==XR_ACTION_TYPE_POSE_INPUT && !strcmp(info->actionName, "user_hand_left_input_grip_pose"))
            left = *action;
        if (info->actionType==XR_ACTION_TYPE_POSE_INPUT && !strcmp(info->actionName, "user_hand_right_input_grip_pose"))
            right = *action;
        if (info->actionType==XR_ACTION_TYPE_BOOLEAN_INPUT && !strcmp(info->actionName, "user_hand_left_input_thumbstick_click"))
            stick = *action;
        static const char *const hands[2] = {"user_hand_left_input_", "user_hand_right_input_"};
        static const char *const controls[2][Q_COUNT] = {
            {"trigger_value", "squeeze_value", "thumbstick_x", "thumbstick_y", "thumbstick_click", "x_click", "y_click", "menu_click"},
            {"trigger_value", "squeeze_value", "thumbstick_x", "thumbstick_y", "thumbstick_click", "a_click", "b_click", ""},
        };
        for (int h = 0; h < 2; h++) {
            size_t len = strlen(hands[h]);
            if (strncmp(info->actionName, hands[h], len)) continue;
            for (int k = 0; k < Q_COUNT; k++)
                if (controls[h][k][0] && !strcmp(info->actionName + len, controls[h][k]) &&
                    info->actionType == (k <= Q_STICK_Y ? XR_ACTION_TYPE_FLOAT_INPUT : XR_ACTION_TYPE_BOOLEAN_INPUT))
                    questAction[h][k] = *action;
        }
    }
    return rc;
}

static XrResult XRAPI_CALL onSpace(XrSession session, const XrActionSpaceCreateInfo *info, XrSpace *space) {
    XrResult rc = createSpace(session, info, space);
    if (rc == XR_SUCCESS) {
        if (info->action == left)
            leftSpace = *space;
        if (info->action == right)
            rightSpace = *space;

    }
    return rc;
}

static bool tracked(XrSpace space, XrSpace base, XrTime time, Point *p);
static void collect(XrSpace base, XrTime time) {
    if (base != historyBase || time < lastFrame || time-lastFrame > 100000000) count=0;
    if (base == historyBase && time == lastFrame && count) return;
    historyBase=base;
    lastFrame=time;
    Pair p;
    tracking=leftSpace && rightSpace && tracked(leftSpace,base,time,&p.left) && tracked(rightSpace,base,time,&p.right);
    if (!tracking) { count=0; return; }
    history[head].time=time;
    history[head].pair=p;
    head=(head+1)%192;
    if(count<192) count++;
}
static bool settled(XrSpace base,XrTime time,Pair *out,Pair *rawOut) {
    if(!tracking || base!=historyBase || time!=lastFrame) return false;
    samples.count=0;
    bool ok=false;
    for(int j=count;j>0;j--){
        int i=(head+192-j)%192;
        if(time-history[i].time>SAMPLE_STILL+SAMPLE_GAP) continue;
        ok=sample(history[i].time,history[i].pair,out,rawOut);
    }
    return ok;
}

static const char lostMessage[]="Tracking lost. Alignment cancelled. Wake and dock both controllers, then press recenter again.";
static bool expired(XrTime time) { return time<start || time-start>8000000000LL; }

#include "Motion.h"
static bool nativeMenu(void){
    return GetEnvironmentVariableW(L"DOCKALIGN_MENU",NULL,0)!=0;
}
static void loadWheel(void){
    static wchar_t file[32768];
    siblingPath(file,profilePath,L"wheel-lift.txt");
    wheelSupported=GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_SUPPORTED",NULL,0)!=0;
    if(!wheelSupported){
        assistWheel=false;
        return;
    }
    int cm=40, percent=160;
    FILE *f=_wfopen(file,L"r");
    assistWheel=true;
    if(f){
        // Earlier files contain just a height or the word native. A height
        // alone keeps the 140% it was saved with.
        percent=140;
        assistWheel=fscanf(f,"%d %d",&cm,&percent)>=1 && cm>=-100 && cm<=150 && percent>=50 && percent<=200;
        fclose(f);
    }
    if(assistWheel){wheelLift=cm/100.f;wheelScale=percent/100.f;}
    cabinetXrReloadConfig();
    report(assistWheel?"VR wheel. One-press alignment enabled.":"VR wheel. Native two-press controller positioning.");
}
static bool motionPending;

static XrResult XRAPI_CALL onViews(XrSession session, const XrViewLocateInfo *info, XrViewState *state,
                                   uint32_t capacity, uint32_t *viewCount, XrView *output) {
    // VPX may create OpenXR before initializing joystick input.
    bool changed=changedTable();
    bool menu=nativeMenu();
    if(motionPending || changed || menu!=wheel){
        if(changed && !motionPending && motionTable[0] && lastToken){
            lastToken=0;
            DeleteFileW(capturePath);
            report("Table changed before VPX exited. Previous position capture discarded.");
        }
        AcquireSRWLockExclusive(&lock);
        if(wheel && !menu)finishDockCheck("Left games list.");
        wheel=menu;
        if(wheel)loadWheel();
        armed=replaying=false;
        SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
        visibleSince=0;
        wantRestore=wheel && assistWheel && readDock() && !jumpPending;
        measuredLive=false;
        if(wantRestore)report(savedStage?"Waiting for the games list to restore the dock.":"Local tracking. Dock both grips to verify the previous position or align again.");
        active=queried=finished=ready=haveLock=resume=pendingStop=releaseButton=tracking=false;
        pendingCue=CUE_OFF;
        announced=false;
        head=count=0;historyBase=XR_NULL_HANDLE;lastFrame=0;
        ReleaseSRWLockExclusive(&lock);
        stopMotion();
        rememberTable();
        motionPending=false;
        if(!wheel)startMotion();
    }
    if(!wheel)tickMotion();
    XrResult rc = views(session, info, state, capacity, viewCount, output);
    if (rc == XR_SUCCESS && capacity) {
        AcquireSRWLockExclusive(&lock);
        bool viewsValid = state && viewCount && *viewCount >= 2 &&
            (state->viewStateFlags & (XR_VIEW_STATE_POSITION_VALID_BIT | XR_VIEW_STATE_ORIENTATION_VALID_BIT)) ==
            (XR_VIEW_STATE_POSITION_VALID_BIT | XR_VIEW_STATE_ORIENTATION_VALID_BIT);
        cabinetXrUpdateViews(info->space, info->displayTime, viewCount ? *viewCount : 0, output, viewsValid);
        // Quest controller models follow the live grips. Read only: nothing VPX
        // asks for or receives changes.
        if (wheel && wheelSupported && viewsValid && cabinetXrIsEnabled()) {
            const XrSpaceLocationFlags need = XR_SPACE_LOCATION_POSITION_VALID_BIT | XR_SPACE_LOCATION_ORIENTATION_VALID_BIT;
            XrSpaceLocation gl = {XR_TYPE_SPACE_LOCATION}, gr = {XR_TYPE_SPACE_LOCATION};
            bool lv = leftSpace && locate(leftSpace, info->space, info->displayTime, &gl) == XR_SUCCESS && (gl.locationFlags & need) == need;
            bool rv = rightSpace && locate(rightSpace, info->space, info->displayTime, &gr) == XR_SUCCESS && (gr.locationFlags & need) == need;
            cabinetXrSetControllers(info->space, lv ? &gl.pose : NULL, rv ? &gr.pose : NULL);
            CabinetHandInput in[2] = {{0}, {0}};
            for (int h = 0; h < 2; h++) {
                float f[4] = {0};
                bool b[Q_COUNT] = {0};
                for (int k = 0; k < Q_COUNT; k++) {
                    if (!questAction[h][k]) continue;
                    XrActionStateGetInfo get = {XR_TYPE_ACTION_STATE_GET_INFO, NULL, questAction[h][k], XR_NULL_PATH};
                    if (k <= Q_STICK_Y) {
                        XrActionStateFloat st = {XR_TYPE_ACTION_STATE_FLOAT};
                        if (axis && axis(session, &get, &st) == XR_SUCCESS && st.isActive && isfinite(st.currentState)) f[k] = st.currentState;
                    } else {
                        XrActionStateBoolean st = {XR_TYPE_ACTION_STATE_BOOLEAN};
                        if (button(session, &get, &st) == XR_SUCCESS && st.isActive) b[k] = st.currentState != 0;
                    }
                }
                in[h] = (CabinetHandInput){f[Q_TRIGGER], f[Q_SQUEEZE], f[Q_STICK_X], f[Q_STICK_Y], b[Q_STICK_CLICK], b[Q_PRIMARY], b[Q_SECONDARY], b[Q_MENU]};
            }
            cabinetXrSetControllerInputs(&in[0], &in[1]);
        } else cabinetXrSetControllers(XR_NULL_HANDLE, NULL, NULL);
        // A pose the runtime only predicts through a tracking loss is no anchor.
        if(viewsValid && capacity>=2 && (state->viewStateFlags & (XR_VIEW_STATE_POSITION_TRACKED_BIT | XR_VIEW_STATE_ORIENTATION_TRACKED_BIT)) ==
            (XR_VIEW_STATE_POSITION_TRACKED_BIT | XR_VIEW_STATE_ORIENTATION_TRACKED_BIT))
            noteHead(info->space,info->displayTime,output);
        if (wheel && wheelSupported) cabinetXrSyncEnvFlag();
        if (wheel && !assistWheel) {
            ReleaseSRWLockExclusive(&lock);
            return rc;
        }
        playPendingCue();
        if(!leftSpace || !rightSpace || !stick){
            if(++waitingFrames==180)report("Alignment inactive. Expected VPX grip poses or thumbstick action missing. Native tracking continues.");
            ReleaseSRWLockExclusive(&lock);
            return rc;
        }
        if(!wheel && !announced){report("Once the table is visible, wake and dock both controllers. Immediately press alignment and keep both docked.");announced=true;}
        if(wheelSpaceChangeTime && info->displayTime>=wheelSpaceChangeTime){
            cabinetXrClearAnchor();
            wheelSpaceChangeTime=0;count=0;
        }
        collect(info->space,info->displayTime);
        // Give the interactive menu time to initialize. Never toggle during a
        // table, on unfocused input, or repeatedly if VPX ignores the request.
        if(wantRestore && !active){
            armed=false;
            if(!viewsValid || !focused || wheelSpaceChangeTime)visibleSince=0;
            else {
                if(!visibleSince || lastFrame<visibleSince)visibleSince=lastFrame;
                if(lastFrame-visibleSince>=600000000){
                    restoreBase=info->space;
                    armed=savedStage && stageSpace && restoreBase==stageSpace;
                    if(armed){
                        applyBridge();
                        // Grips that are awake in the holders are the dock itself.
                        // Give a tracked pair a moment to settle. A pair in the
                        // player's hands never settles near the dock and is ignored.
                        Pair panel,raw;
                        if(!measuredLive && tracking){
                            if(settled(restoreBase,lastFrame,&panel,&raw) &&
                               (nearDock(raw,savedDock,.12) || (trace.valid && nearDock(raw,trace.plain,.12)))){
                                finishDockCheck("New live placement.");
                                if(trace.valid)reportDockCheck(raw,"Using the live measurement.");
                                else report("Live grips found at the dock. Using the live measurement.");
                                savedDock=raw;
                                rememberDock(restoreBase,raw);
                                measuredDock(restoreBase,raw);
                                measuredLive=lateLogged=true;
                            }else if(lastFrame-visibleSince<2100000000LL)armed=false;
                        }
                    }else{
                        // LOCAL can move between sessions. Require fresh stable
                        // measurements at the previous dock before reusing it.
                        Pair panel,raw;
                        if(settled(restoreBase,lastFrame,&panel,&raw) &&
                           distance(raw.left,savedDock.left)<.04 && distance(raw.right,savedDock.right)<.04){
                            savedDock=raw;
                            armed=true;
                            forgetTrace(); // A LOCAL dock has no STAGE history to carry.
                        }
                    }
                }
            }
        }
        // Grips that wake up after a replay still say how far off it was.
        if(wheel && replayedThisSession && !lateLogged && !active && !wantRestore && !replaying && tracking &&
           trace.valid && historyBase==stageSpace){
            Pair panel,raw;
            if(dockCheck==CHECK_WAITING)dockCheck=CHECK_TRACKED;
            if(settled(historyBase,lastFrame,&panel,&raw)){
                if(nearDock(raw,trace.plain,.15) || nearDock(raw,trace.bridged,.15)){
                    reportDockCheck(raw,"Grips woke after the games list was placed. Placement not changed.");
                    lateLogged=true;
                    dockCheck=CHECK_NONE;
                }else if(dockCheck!=CHECK_NONE)dockCheck=CHECK_FAR;
            }
        }
        if(replaying && !active && lastFrame-pulseTime>2000000000LL){
            replaying=false;
            SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
            report("VPX did not request wheel placement. Dock both controllers and align manually.");
        }
        // Latch loss even if VPX skips querying grips on this frame. A newly
        // tracked pair may be in the player's hands rather than the holders.
        if(active && !finished && !tracking && !replaying)lostTracking=true;
        // VPX queries grips only while its toggle is on. Latch a request through
        // a second tap or a skipped frame. Retry only with a fresh, stable pair.
        resume=false;
        idleFrames=queried || !active ? 0 : idleFrames+1;
        if(active && !queried && finished) {
            active=pendingStop=ready=false;
        } else if(active && !queried && wheel) {
            // A manual second press cancels wheel positioning. Never turn it back on.
            active=ready=false;
        } else if(active && !queried) {
            Pair candidate;
            if(lostTracking){
                // The VPX toggle is already off. Never pulse it back on here.
                active=ready=false;
                alert(missingCue,2);
                report(lostMessage);
            } else if(expired(lastFrame)) {
                active=ready=false;
                alert(timeoutCue,3);
                report("Timed out while waiting for both grips. Previous position retained.");

            } else if(idleFrames>=3 && lastFrame>=retryAt && resumes<4 && settled(historyBase,lastFrame,&candidate,NULL)) {
                resume=true;
            }
        } else if(active && finished && !pluginEndsPlacement && !pendingStop && !releaseButton && stopRetries<12 && GetTickCount64()>stopAfter+450) {
            // A cabinet button held across the stop pulse masks its rising edge.
            pendingStop=true;
            stopRetries++;
            stopAfter=GetTickCount64();
            if(!warned){report("Release the alignment button. Waiting for VPX to finish.");warned=true;}
        }
        queried = false;
        ReleaseSRWLockExclusive(&lock);
    }
    return rc;
}

static bool tracked(XrSpace space, XrSpace base, XrTime time, Point *p) {
    XrSpaceLocation loc = {XR_TYPE_SPACE_LOCATION};
    const XrSpaceLocationFlags required =
        XR_SPACE_LOCATION_POSITION_VALID_BIT | XR_SPACE_LOCATION_POSITION_TRACKED_BIT;
    if (locate(space, base, time, &loc) != XR_SUCCESS || (loc.locationFlags & required) != required)
        return false;
    *p = loc.pose.position;
    return true;
}

static void finish(const char *message) {
    pluginEndsPlacement=false;
    finished = pendingStop = true;
    stopRetries=0;
    warned = false;
    stopAfter = GetTickCount64() + 120;
    if(wheel && assistWheel && GetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API",NULL,0)){
        char request[32];
        snprintf(request,sizeof request,"%llu",(unsigned long long)GetTickCount64());
        if(SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",request)){
            // The plugin checks the live toggle before ending placement.
            // A second XR pulse could turn it straight back on.
            pendingStop=false;pluginEndsPlacement=true;
        }
    }
    report(message);
}

static XrResult XRAPI_CALL onLocate(XrSpace space, XrSpace base, XrTime time, XrSpaceLocation *out) {
    if (!leftSpace || !rightSpace || !stick || (space != leftSpace && space != rightSpace))
        return locate(space, base, time, out);
    AcquireSRWLockExclusive(&lock);
    if(nativeMenu()!=wheel || (wheel && !assistWheel)){
        ReleaseSRWLockExclusive(&lock);
        return locate(space,base,time,out);
    }
    queried = true;
    resume = false;
    out->locationFlags = 0;
    if (!active) {
        if(wheel)SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
        active = true;
        finished = ready = false;
        resumes=0;
        retryAt=time+100000000;
        if(!wheel){lastToken=0;SetEnvironmentVariableW(L"DOCKALIGN_PENDING",NULL);DeleteFileW(capturePath);}
        start = time;
        wantRestore=armed=false;
        lostTracking=!tracking && !replaying;
        if(!replaying)report("Sampling. Keep both controllers still and visible.");
        if(wheel){if(!replaying)playStartCue();}
        else if (!readProfile())
            finish("Invalid profile. Save the measurements again and retry.");
        else if (!alignmentWidth(&profile.nativeWidth,&profile.span))
            finish("Cannot determine native width. Check the active table, its INI and the DockAlign plugin. Position retained.");
        else{
            standardHeight();
            playStartCue();
        }
    }
    if(!finished && lostTracking){
        ready=false;
        alert(missingCue,2);
        finish(lostMessage);
    }
    if (!finished && space == leftSpace) {
        ready = false;
        if (expired(time)) {
            alert(timeoutCue,3);
            finish("Timed out. Keep both grips still and level. Previous position retained.");
        }
        if(replaying && base!=restoreBase){
            replaying=false;
            finish("Wheel space changed. Align again.");
        }
        if(replaying){rawResult=savedDock;result=wheelPair(rawResult);}
        if(!finished && (replaying || settled(base,time,&result,&rawResult))) {
            // Suppress tiny shifts on an unchanged dock. Explicit profile edits always win.
            if(!wheel && haveLock && lastBase==base && !memcmp(&profile,&lastProfile,sizeof profile)
                && distance(result.left,lastLock.left)<0.015 && distance(result.right,lastLock.right)<0.015)
                result=lastLock;
            rawPending = rawResult;
            ready = true;
            pairTime = time;
            pairBase = base;
            out->pose.position = result.left;
            out->locationFlags = XR_SPACE_LOCATION_POSITION_VALID_BIT;
        }
    } else if (!finished && ready && space == rightSpace && time == pairTime && base == pairBase) {
        out->pose.position = result.right;
        out->locationFlags = XR_SPACE_LOCATION_POSITION_VALID_BIT;
        ready = false;
        if(wheel){
            if(!replaying || base!=stageSpace)placedThisSession=true;
            setWheelAnchor(base,rawPending);
            if(!wheelSpaceChangeTime || time>=wheelSpaceChangeTime){
                rememberDock(base,rawPending);
                if(!replaying)measuredDock(base,rawPending);
            }
            finishDockCheck(replaying?"New placement.":"Manual alignment.");
            if(replaying){
                replayedThisSession=true;
                lateLogged=measuredLive || base!=stageSpace;
                if(!lateLogged)dockCheck=trace.valid?CHECK_WAITING:CHECK_NO_TRACE;
            }else lateLogged=true;
            if(replaying) report("Restored games list and cabinet from the last wheel alignment.");
            replaying=false;
            char note[192];
            snprintf(note,sizeof note,"VR wheel placed. Center lift %.0f cm, size %.0f%%, raw grip span %.1f cm%s. Ending controller positioning.",
                     wheelLift*100,wheelScale*100,hypot(rawPending.right.x-rawPending.left.x,rawPending.right.z-rawPending.left.z)*100,cabinetXrIsEnabled()?" (cabinet preview armed)":"");
            finish(note);
            playLockCue();
            ReleaseSRWLockExclusive(&lock);
            return XR_SUCCESS;
        }
        lastBase=base; lastProfile=profile; lastLock=result; haveLock=true;
        char message[220];
        snprintf(message, sizeof message,
                 "Locked. Scale %.1f%%. Width %.1f cm, height %.1f cm, measured grip spacing %.1f cm (%d samples).",
                 profile.scale*100, profile.nativeWidth * profile.scale * 100, result.left.y * 100,
                 distance(samples.anchor.left, samples.anchor.right) * 100, samples.count);
        recordLock();
        finish(message);
        playLockCue();
    }
    ReleaseSRWLockExclusive(&lock);
    return XR_SUCCESS;
}

// End VPX's toggle via its reserved in-game OpenXR action after the complete pair.
// Wait for physical release. This never sends a Windows keyboard or gamepad event.
static XrResult XRAPI_CALL onButton(XrSession session, const XrActionStateGetInfo *info,
                                    XrActionStateBoolean *state) {
    XrResult rc = button(session, info, state);
    if (rc != XR_SUCCESS || info->action != stick)
        return rc;
    AcquireSRWLockExclusive(&lock);
    if(nativeMenu()!=wheel || (wheel && !assistWheel)){
        ReleaseSRWLockExclusive(&lock);
        return rc;
    }
    if (releaseButton) {
        state->isActive = state->changedSinceLastSync = XR_TRUE;
        state->currentState = XR_FALSE;
        releaseButton = false;
    } else if(wheel && wantRestore && (state->currentState || state->changedSinceLastSync)){
        wantRestore=armed=false; // Physical alignment always wins.
    } else if(wheel && wantRestore && armed && focused && !active){
        wantRestore=armed=false;
        // Rebind the model independently, even if the player ignores the toggle.
        setWheelAnchor(restoreBase,savedDock);
        replaying=true;
        pulseTime=lastFrame;
        // VPX discards OpenXR button mappings while a controller ray rests on
        // the games list, which silently loses a synthetic thumbstick press.
        // Where the plugin can press the calibration action directly, ask it
        // to start positioning. Never send both, or the toggle would flip twice.
        char request[32];
        snprintf(request,sizeof request,"%llu",(unsigned long long)GetTickCount64());
        if(GetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API",NULL,0) &&
           SetEnvironmentVariableA("DOCKALIGN_MENU_START",request)){
            report("Requesting saved wheel placement through the DockAlign plugin.");
        }else{
            releaseButton=true;
            state->isActive=state->changedSinceLastSync=state->currentState=XR_TRUE;
            report("Requesting saved wheel placement from VPX.");
        }
    } else if ((resume || (pendingStop && GetTickCount64() >= stopAfter)) &&
               !state->currentState && !state->changedSinceLastSync) {
        state->isActive = state->changedSinceLastSync = state->currentState = XR_TRUE;
        if(resume){
            resumes++;
            retryAt=lastFrame+400000000;
            report("Resuming interrupted alignment with both grips tracked.");
            resume=false;
        }
        pendingStop = false;
        releaseButton = true;
    }
    ReleaseSRWLockExclusive(&lock);
    return rc;
}

static XrResult XRAPI_CALL onCreateSession(XrInstance instance, const XrSessionCreateInfo *info, XrSession *session) {
    XrResult rc = createSession(instance, info, session);
    if (rc == XR_SUCCESS && session && *session) {
        AcquireSRWLockExclusive(&lock);
        char marker[96];
        snprintf(marker,sizeof marker,"OpenXR session started in VPX %lu.",GetCurrentProcessId());
        report(marker);
        SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
        SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
        currentSession=*session;
        firstFocus=0;
        placedThisSession=false;
        wheelSpaceChangeTime = 0;
        stageSpace=leftSpace=rightSpace=XR_NULL_HANDLE;
        focused=wantRestore=armed=replaying=false;
        liveHead.valid=startHead.valid=beforeBridge.valid=false;
        dockCheck=CHECK_NONE;
        bridgeDone=bridgeMoved=measuredLive=replayedThisSession=lateLogged=originMoved=false;
        ownView=ownStage=XR_NULL_HANDLE;
        trailCount=trailChecked=0;jumpPending=false;watchUntil=0;jumpsFollowed=0;
        markTime=originChangeTime=0;
        headOriginOk=ownOk=viewChecked=altValid=false;
        XrReferenceSpaceCreateInfo own={XR_TYPE_REFERENCE_SPACE_CREATE_INFO};
        own.poseInReferenceSpace.orientation.w=1;
        own.referenceSpaceType=XR_REFERENCE_SPACE_TYPE_VIEW;
        if(!createReference || createReference(*session,&own,&ownView)!=XR_SUCCESS)ownView=XR_NULL_HANDLE;
        own.referenceSpaceType=XR_REFERENCE_SPACE_TYPE_STAGE;
        if(!createReference || createReference(*session,&own,&ownStage)!=XR_SUCCESS)ownStage=XR_NULL_HANDLE;
        readTrace();
        static wchar_t bridgeFile[32768];
        char word[8]={0};
        siblingPath(bridgeFile,profilePath,L"dock-bridge.txt");
        FILE *choice=_wfopen(bridgeFile,L"r");
        if(choice){fscanf(choice,"%7s",word);fclose(choice);}
        bridgeOn=_stricmp(word,"off")!=0;
        motionPending=true;
        cabinetXrOnCreateSession(instance, info ? info->systemId : XR_NULL_SYSTEM_ID, *session, info, nextProc);
        ReleaseSRWLockExclusive(&lock);
    }
    return rc;
}

static XrResult XRAPI_CALL onDestroySession(XrSession session) {
    AcquireSRWLockExclusive(&lock);
    if(session==currentSession){
        endSessionTrace();
        ownView=ownStage=XR_NULL_HANDLE; // Destroyed with the session.
    }
    cabinetXrOnDestroySession(session);
    lastShouldRender = false;
    ReleaseSRWLockExclusive(&lock);
    return destroySession(session);
}

static XrResult XRAPI_CALL onWaitFrame(XrSession session, const XrFrameWaitInfo *info, XrFrameState *state) {
    XrResult rc = waitFrame(session, info, state);
    AcquireSRWLockExclusive(&lock);
    lastShouldRender = (rc == XR_SUCCESS && state && state->shouldRender == XR_TRUE);
    ReleaseSRWLockExclusive(&lock);
    return rc;
}

// OpenXR describes the new origin in the previous space. Apply its inverse.
static Point inNewOrigin(Point p,XrPosef pose){
    XrQuaternionf q=pose.orientation;
    double x=p.x-pose.position.x,y=p.y-pose.position.y,z=p.z-pose.position.z;
    double a=2*(q.z*y-q.y*z),b=2*(q.x*z-q.z*x),c=2*(q.y*x-q.x*y);
    return (Point){x+q.w*a-q.y*c+q.z*b,y+q.w*b-q.z*a+q.x*c,z+q.w*c-q.x*b+q.y*a};
}

static XrResult XRAPI_CALL onPollEvent(XrInstance instance, XrEventDataBuffer *eventData) {
    XrResult rc = pollEvent(instance, eventData);
    if (rc == XR_SUCCESS && eventData) {
        if (eventData->type == XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING) {
            const XrEventDataReferenceSpaceChangePending *change = (const XrEventDataReferenceSpaceChangePending *)eventData;
            AcquireSRWLockExclusive(&lock);
            if(change->session==currentSession){
                bool stage=change->referenceSpaceType==XR_REFERENCE_SPACE_TYPE_STAGE;
                bool local=change->referenceSpaceType==XR_REFERENCE_SPACE_TYPE_LOCAL;
                bool startup=!placedThisSession && (!firstFocus || GetTickCount64()-firstFocus<2000);
                bool have=readDock();
                char msg[200];
                snprintf(msg,sizeof msg,"XR origin notice: type %d, pose %s, %s, saved dock %s.",
                    (int)change->referenceSpaceType,change->poseValid?"valid":"unknown",
                    startup?"session startup":"running",have?(savedStage?"STAGE":"LOCAL"):"none");
                report(msg);
                // A LOCAL notice cannot move a STAGE dock. During session creation
                // the previous space in the event belongs to the NEW session,
                // not to the session that supplied our saved coordinates.
                if((stage || local) && (have ? stage==savedStage : stage==(stageSpace!=XR_NULL_HANDLE))){
                    cabinetXrClearAnchor();
                    armed=replaying=ready=false;
                    SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
                    count=0;visibleSince=0;
                    if(active && !finished)lostTracking=true;
                    if(change->changeTime>wheelSpaceChangeTime)wheelSpaceChangeTime=change->changeTime;
                    // Headset poses taken so far belong to the origin being replaced.
                    // A dock already bridged with one goes back to how the session found it.
                    if(stage){
                        originMoved=true;
                        originChangeTime=change->changeTime;
                        headOriginOk=false;
                        if(startup)undoBridge();
                        if(!bridgeDone)startHead.valid=false;
                        liveHead.valid=false;
                    }
                    if(have && !startup){
                        if(change->poseValid && stage){
                            XrPosef pose=change->poseInPreviousSpace;
                            savedDock.left=inNewOrigin(savedDock.left,pose);
                            savedDock.right=inNewOrigin(savedDock.right,pose);
                            rememberDock(stageSpace,savedDock);
                            have=readDock();
                            if(trace.valid){
                                trace.plain.left=inNewOrigin(trace.plain.left,pose);
                                trace.plain.right=inNewOrigin(trace.plain.right,pose);
                                trace.bridged.left=inNewOrigin(trace.bridged.left,pose);
                                trace.bridged.right=inNewOrigin(trace.bridged.right,pose);
                                trace.head.valid=false;
                                saveTrace();
                            }
                        }else if(stage && savedStage && stageSpace && trailCount && bridgeOn){
                            // Decided a second from now, once the headset has been
                            // seen on both sides of the change.
                            XrTime last=trailTime[(trailCount-1)%TRAIL];
                            if(!watchUntil){
                                jumpsFollowed=0;
                                report("Room origin notice while running, new place not given. Watching the headset for the jump.");
                            }
                            jumpPending=true;
                            jumpNoticed=last;
                            watchUntil=last+15000000000LL;
                            followTrail(last-1000000000LL);
                        }else{
                            SetEnvironmentVariableA(DOCK_MEMORY,NULL);
                            forgetTrace();
                            have=false;
                            report("Tracking origin reset without a usable transform. Align the games list again.");
                        }
                    }
                    wantRestore=have && wheel && assistWheel && !jumpPending;
                    if(have && !jumpPending)report(startup?"Keeping the previous dock through XR startup. Align again if the room moved.":"Updated the dock for the new tracking origin.");
                }
            }
            ReleaseSRWLockExclusive(&lock);
        } else if (eventData->type == XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED) {
            const XrEventDataSessionStateChanged *sc = (const XrEventDataSessionStateChanged *)eventData;
            AcquireSRWLockExclusive(&lock);
            if(sc->session!=currentSession){ReleaseSRWLockExclusive(&lock);return rc;}
            focused=sc->state==XR_SESSION_STATE_FOCUSED;
            if(focused && !firstFocus)firstFocus=GetTickCount64();
            if(!focused){armed=false;visibleSince=0;}
            if(sc->state==XR_SESSION_STATE_STOPPING || sc->state==XR_SESSION_STATE_EXITING)endSessionTrace();
            if(sc->state==XR_SESSION_STATE_LOSS_PENDING){
                SetEnvironmentVariableA(DOCK_MEMORY,NULL);
                forgetTrace();
                wantRestore=replaying=ready=false;
            }
            ReleaseSRWLockExclusive(&lock);
            if (sc->state == XR_SESSION_STATE_STOPPING || sc->state == XR_SESSION_STATE_LOSS_PENDING ||
                sc->state == XR_SESSION_STATE_EXITING) {
                AcquireSRWLockExclusive(&lock);
                cabinetXrClearAnchor();
                ReleaseSRWLockExclusive(&lock);
            }
        }
    }
    return rc;
}

static XrResult XRAPI_CALL onEndFrame(XrSession session, const XrFrameEndInfo *info) {
    CabinetFrame frame;
    AcquireSRWLockExclusive(&lock);
    bool show = wheel && wheelSupported && nativeMenu();
    if (show && info && wheelSpaceChangeTime) {
        // Avoid anchoring again against the old origin before the reset takes effect.
        if (info->displayTime < wheelSpaceChangeTime) show = false;
        else {
            cabinetXrClearAnchor();
            wheelSpaceChangeTime = 0;
        }
    }
    bool shouldRender = lastShouldRender;
    const XrFrameEndInfo *submit=cabinetXrPrepareFrame(session,info,shouldRender,show,&frame);
    ReleaseSRWLockExclusive(&lock);
    // The runtime can block or call back into the layer. Keep input independent.
    return endFrame(session,submit);
}

static XrResult XRAPI_CALL onDestroy(XrInstance instance) {
    stopMotion();
    AcquireSRWLockExclusive(&lock);
    endSessionTrace();
    cabinetXrOnDestroyInstance(instance);
    lastShouldRender = false;
    ReleaseSRWLockExclusive(&lock);
    XrResult rc = destroy(instance);
    startSaver();
    left = right = stick = XR_NULL_HANDLE;
    memset(questAction, 0, sizeof questAction);
    leftSpace = rightSpace = XR_NULL_HANDLE;
    active = queried = finished = pendingStop = releaseButton = ready = false;
    count=head=0; historyBase=lastBase=XR_NULL_HANDLE; lastFrame=0;
    tracking=resume=haveLock=false;
    pendingCue=CUE_OFF;
    return rc;
}

// VPX 10.9 plays its gamepad rumble on the Quest controllers too. On an X-Arcade
// they sit in the holders, so the pulses only buzz against the cabinet. Other
// cabinet types keep VPX's vibration. A missing or empty cabinet-mode.txt means
// X-Arcade, as in the app. xrStopHapticFeedback is left to the runtime.
static bool muteVibration;
static volatile LONG vibrationNoted;
static bool xArcadeCabinet(void){
    static wchar_t file[32768];
    siblingPath(file,profilePath,L"cabinet-mode.txt");
    FILE *f=_wfopen(file,L"r");
    if(!f)return true;
    char mode[64]="";
    bool xr=fscanf(f,"%63s",mode)!=1 || !_stricmp(mode,"xr");
    fclose(f);
    return xr;
}
static XrResult XRAPI_CALL onVibration(XrSession session,const XrHapticActionInfo *info,const XrHapticBaseHeader *feedback){
    if(!InterlockedExchange(&vibrationNoted,1))report("VPX asked the Quest controllers to vibrate. Muted for X-Arcade play.");
    return XR_SUCCESS;
}

static XrResult XRAPI_CALL getProc(XrInstance instance, const char *name, PFN_xrVoidFunction *fn) {
    XrResult rc = nextProc(instance, name, fn);
    if (rc != XR_SUCCESS || passthrough)
        return rc;
#define ROUTE(api, handler)                                                                                  \
    if (!strcmp(name, #api))                                                                                 \
    *fn = (PFN_xrVoidFunction)handler
    if(createReference) ROUTE(xrCreateReferenceSpace,onReference);
    ROUTE(xrCreateAction, onAction);
    ROUTE(xrCreateActionSpace, onSpace);
    ROUTE(xrLocateSpace, onLocate);
    ROUTE(xrLocateViews, onViews);
    ROUTE(xrGetActionStateBoolean, onButton);
    if(muteVibration) ROUTE(xrApplyHapticFeedback, onVibration);
    if (createSession) ROUTE(xrCreateSession, onCreateSession);
    if (destroySession) ROUTE(xrDestroySession, onDestroySession);
    if (waitFrame) ROUTE(xrWaitFrame, onWaitFrame);
    if (endFrame) ROUTE(xrEndFrame, onEndFrame);
    if (pollEvent) ROUTE(xrPollEvent, onPollEvent);
    ROUTE(xrDestroyInstance, onDestroy);
    ROUTE(xrGetInstanceProcAddr, getProc);
    return rc;
}

static XrResult XRAPI_CALL createInstance(const XrInstanceCreateInfo *info, const XrApiLayerCreateInfo *chain,
                                          XrInstance *instance) {
    wchar_t trial[2]={0};
    bool opted=GetEnvironmentVariableW(L"DOCKALIGN_TRIAL",trial,2)==1 && trial[0]==L'1';
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_LOG",logPath,32768);
    bool logging=n && n<32768;
    n=GetEnvironmentVariableW(L"DOCKALIGN_PROFILE",profilePath,32768);
    bool family109=GetEnvironmentVariableW(L"DOCKALIGN_VPX109",NULL,0)!=0;
    bool compatible=!strcmp(info->applicationInfo.applicationName,"Visual Pinball X") &&
        (info->applicationInfo.applicationVersion==0x1081 ||
         (family109 && info->applicationInfo.applicationVersion==0x1090) ||
         (opted && info->applicationInfo.applicationVersion>0x1081));
    // The 10.9 headset monitor acquires an exclusive probe before the game.
    // It sends version zero and requests no extensions. Only the game needs poses.
    bool probe=!info->applicationInfo.applicationVersion && !info->enabledExtensionCount &&
        !strcmp(info->applicationInfo.applicationName,"Visual Pinball X") &&
        family109;
    bool configured=!probe && n && n<32768 && readProfile();
    passthrough=true;announced=false;waitingFrames=0;
    muteVibration=false;vibrationNoted=0;
    pendingCue=CUE_OFF;
    XrApiLayerCreateInfo next = *chain;
    next.nextInfo = chain->nextInfo->next;
    nextProc = chain->nextInfo->nextGetInstanceProcAddr;
    XrResult rc = chain->nextInfo->nextCreateApiLayerInstance(info, &next, instance);
    if (rc != XR_SUCCESS)
        return rc;
    if(probe){
        if(logging)report("VPX headset detection. Waiting for a VR game session.");
        return XR_SUCCESS;
    }
    if(!logging || !compatible || !configured){
        if(logging)report(!compatible?"Alignment skipped. Unrecognized OpenXR application or version. Native tracking continues.":
            "Alignment skipped. Missing or invalid cabinet profile. Save alignment again.");
        return XR_SUCCESS;
    }
#define LOAD(api, target)                                                                                    \
    if (nextProc(*instance, #api, (PFN_xrVoidFunction *)&target) != XR_SUCCESS || !target)                   \
    goto failed
    LOAD(xrDestroyInstance, destroy);
    LOAD(xrCreateAction, createAction);
    LOAD(xrCreateActionSpace, createSpace);
    LOAD(xrLocateSpace, locate);
    LOAD(xrLocateViews, views);
    LOAD(xrGetActionStateBoolean, button);
    createReference=NULL;
    nextProc(*instance,"xrCreateReferenceSpace",(PFN_xrVoidFunction *)&createReference);
    axis=NULL;
    nextProc(*instance,"xrGetActionStateFloat",(PFN_xrVoidFunction *)&axis);
    createSession = NULL; destroySession = NULL; waitFrame = NULL; endFrame = NULL; pollEvent = NULL;
    nextProc(*instance, "xrCreateSession", (PFN_xrVoidFunction *)&createSession);
    nextProc(*instance, "xrDestroySession", (PFN_xrVoidFunction *)&destroySession);
    nextProc(*instance, "xrWaitFrame", (PFN_xrVoidFunction *)&waitFrame);
    nextProc(*instance, "xrEndFrame", (PFN_xrVoidFunction *)&endFrame);
    nextProc(*instance, "xrPollEvent", (PFN_xrVoidFunction *)&pollEvent);
    cabinetXrSetLogPath(logPath);
    cabinetXrConfigure(profilePath, NULL);
    siblingPath(capturePath,profilePath,L"height-lock.txt");
    lastToken=0;
    // A replacement XR instance can precede the next VPX game-start event.
    // Keep the baseline until VPX identifies the menu or another real game.
    if(!GetEnvironmentVariableW(L"DOCKALIGN_PENDING",NULL,0))DeleteFileW(capturePath);
    siblingPath(soundSettings,profilePath,L"alignment-sounds.txt");
    findSoundFiles();
    motionPending=true;
    muteVibration=xArcadeCabinet();
    passthrough=false;
    report("OpenXR connected. Waiting for VPX grip actions.");
    if(muteVibration)report("Quest controller vibration from VPX is muted on the X-Arcade.");
    return XR_SUCCESS;
failed:
    report("Alignment skipped. Required OpenXR functions unavailable. Native tracking continues.");
    return XR_SUCCESS;
}

__declspec(dllexport) XrResult XRAPI_CALL xrNegotiateLoaderApiLayerInterface(
    const XrNegotiateLoaderInfo *loader, const char *name, XrNegotiateApiLayerRequest *request) {
    if (!loader || !request || !name || strcmp(name, "XR_APILAYER_LOCAL_dock_align") ||
        loader->minInterfaceVersion > 1 || loader->maxInterfaceVersion < 1 ||
        loader->maxApiVersion < XR_MAKE_VERSION(1, 0, 0) || request->structSize < sizeof *request)
        return XR_ERROR_INITIALIZATION_FAILED;
    request->layerInterfaceVersion = 1;
    request->layerApiVersion = XR_MAKE_VERSION(1, 0, 0);
    request->getInstanceProcAddr = getProc;
    request->createApiLayerInstance = createInstance;
    return XR_SUCCESS;
}
