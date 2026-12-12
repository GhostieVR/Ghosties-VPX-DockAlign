// Standalone 10.9 only. Called on VPX's logic thread during OnPrepareFrame.
// The host layout (Layout.h) identifies the embedded FrontendUI and its normal
// selection method. Never patch the catalog, synthesize navigation keys or launch a game.
static unsigned wheelFrameId;
static bool menuRunning,showGameLabels;
static unsigned previousMask;
static bool sampled;
static int lastPull;
static void publishPull(int value){
    if(value==lastPull)return;
    lastPull=value;
    char text[16];sprintf(text,"%d",value);
    SetEnvironmentVariableA("DOCKALIGN_PULL",value?text:NULL);
}
static void resetWheelInput(void){
    sampled=false;previousMask=0;showGameLabels=false;publishPull(0);
    SetEnvironmentVariableA("DOCKALIGN_KEYS",NULL);
}
static int otherIndex(int count,int current){
    if(count<2 || current<0 || current>=count)return -1;
    HCRYPTPROV provider;
    if(!CryptAcquireContextW(&provider,NULL,NULL,PROV_RSA_FULL,CRYPT_VERIFYCONTEXT))return -1;
    unsigned range=(unsigned)count-1,draw=0;
    do {
        if(!CryptGenRandom(provider,sizeof draw,(BYTE*)&draw)){CryptReleaseContext(provider,0);return -1;}
    }while(draw<(-range)%range);
    CryptReleaseContext(provider,0);
    int pick=(int)(draw%range);
    return pick>=current?pick+1:pick;
}
static bool hostConfirmed(void);
static bool randomWheel(void){
    uintptr_t image=(uintptr_t)GetModuleHandleW(NULL),player=0,ui=0,owner=0,range[3];
    int current;
#ifdef DOCKALIGN_TEST_ROOM
    return false;
#endif
    typedef void (*Select)(void*,int,bool);
    Select select=(Select)hostCall(host.select);
    if(!hostConfirmed() || !select || !copyField(image+host.player,&player,8) || !player ||
       !copyField(player+host.liveUI,&ui,8) || !ui)return false;
    uintptr_t wheel=ui+host.frontend;
    if(!copyField(wheel+host.owner,&owner,8) || owner!=ui ||
       !copyField(wheel+host.viewOrder,range,sizeof range) || !range[0] || range[1]<range[0] ||
       range[2]<range[1] || (range[1]-range[0])%4 || range[1]-range[0]>4000000 ||
       !copyField(wheel+host.selected,&current,4))return false;
    int count=(int)((range[1]-range[0])/4),pick=otherIndex(count,current);
    if(pick<0)return false;
    select((void*)wheel,pick,true);
    char line[128];
    snprintf(line,sizeof line,"Random wheel selection %d -> %d of %d.",current+1,pick+1,count);
    roomLog(line);
    return true;
}

typedef struct {unsigned char bytes[16];} WheelGuid;
static uint32_t *(*wheelIds)(int*);
static WheelGuid (*wheelGuid)(uint32_t);
static void (*wheelFree)(void*);
static void *(*wheelJoy)(uint32_t);
static bool (*wheelButton)(void*,int);
static uint8_t (*wheelHat)(void*,int);
static int16_t (*wheelAxis)(void*,int);
static uint32_t findWheelDevice(const char *wanted){
    HMODULE lib=GetModuleHandleW(L"SDL364.dll");
    if(!lib)return 0;
#define GETSDL(fn,name) if(!(fn=(void*)GetProcAddress(lib,"SDL_" name)))return 0
    GETSDL(wheelIds,"GetJoysticks");GETSDL(wheelGuid,"GetJoystickGUIDForID");
    GETSDL(wheelFree,"free");GETSDL(wheelJoy,"GetJoystickFromID");
    GETSDL(wheelButton,"GetJoystickButton");GETSDL(wheelHat,"GetJoystickHat");GETSDL(wheelAxis,"GetJoystickAxis");
#undef GETSDL
    int n=0,index=0;uint32_t result=0,*ids=wheelIds(&n);
    for(int i=0;ids && i<n;i++){
        WheelGuid g=wheelGuid(ids[i]);char name[80]="SDLJoy_";
        for(int j=0;j<16;j++)sprintf(name+7+2*j,"%02x",g.bytes[j]);
        if(_strnicmp(name,wanted,39))continue;
        sprintf(name+39,"_%d",++index);
        if(!_stricmp(name,wanted)){result=ids[i];break;}
    }
    wheelFree(ids);return result;
}
// Display only. Read the same signed physical axis and calibration as the
// cabinet travel meter, without injecting input or changing table physics.
typedef struct {
    char device[128];
    int axis;
    double dead,scale,limit;
    uint32_t joystick;
    ULONGLONG retry;
} WheelPull;
static WheelPull parsePull(const char *mapping){
    WheelPull p={0};int code;char extra;
    if(!mapping || sscanf(mapping,"%127[^;];%d;P;%lf;%lf;%lf%c",p.device,&code,&p.dead,&p.scale,&p.limit,&extra)!=5 ||
       _strnicmp(p.device,"SDLJoy_",7) || code<512 || code>767 ||
       !(p.dead>=0 && p.dead<1 && isfinite(p.scale) && p.limit>=0 && p.limit<=1))
        return (WheelPull){0};
    p.axis=code-512;
    return p;
}
static int pullPosition(const WheelPull *p,int16_t raw){
    double signedPull=raw*(p->scale<0?-1.:1.)/32768.;
    double usable=fmax(0.,signedPull-p->dead)/(1.-p->dead);
    return (int)(1000.*fmin(1.,fmin(p->limit,usable)*fabs(p->scale))+.5);
}
static int readPull(WheelPull *p,const char *mainDevice,void *joy,ULONGLONG now){
    if(!p->device[0])return 0;
    if(_stricmp(mainDevice,p->device)){
        if(!p->joystick && now>=p->retry){
            p->joystick=findWheelDevice(p->device);
            p->retry=now+750;
        }
        joy=p->joystick?wheelJoy(p->joystick):NULL;
        if(!joy){p->joystick=0;return 0;}
    }
    return pullPosition(p,wheelAxis(joy,p->axis));
}
typedef struct {int code,sign,threshold;} WheelSignal;
static WheelSignal parseSignal(const char *s){
    WheelSignal sig={-1,0,0};int code;char dir;double level;
    if(sscanf(s,"%d",&code)!=1 || code<0 || code>767)return sig;
    if(code>=512){
        if(sscanf(s,"%d;%c;%lf",&code,&dir,&level)!=3 || (dir!='x' && dir!='o') || !(fabs(level)<=1))return sig;
        sig.sign=dir=='x'?-1:1;sig.threshold=(int)(fabs(level)*32767);
    }
    sig.code=code;return sig;
}
static bool pressed(void *joy,WheelSignal sig){
    static const int hats[]={8,2,1,4};
    int n=sig.code;
    if(n<0)return false;
    if(n<256)return wheelButton(joy,n);
    if(n<512)return (wheelHat(joy,(n-256)/4)&hats[n%4])!=0;
    return sig.sign*wheelAxis(joy,n-512)>sig.threshold;
}
static void applyMask(unsigned mask,unsigned shortcuts){
    unsigned edges=sampled?(mask & ~previousMask):0;
    if(sampled && mask==previousMask)return;
    previousMask=mask;sampled=true;
    if(edges & shortcuts & (1u<<5))showGameLabels=!showGameLabels; // L2
    if((edges & shortcuts & (1u<<18)) && !randomWheel())roomLog("Random unavailable. Open a list containing at least two games.");
    char value[32];sprintf(value,"%u %d",mask,showGameLabels);
    SetEnvironmentVariableA("DOCKALIGN_KEYS",value);
}

// Standalone 10.9 with a known layout only, on the player logic thread. VPX ignores
// OpenXR button mappings while pointing at the menu. End one-press placement
// through the normal calibration action, after the physical button is up.
// Never toggle an already stopped player or send input to a table.
static int alignmentSlot=-1;
static uintptr_t slotAction;
static bool waitingRelease;
#ifndef DOCKALIGN_TEST_ROOM
static uintptr_t heightActions[2];
static unsigned char heightHeld[2];
#endif
static void resetWheelStop(void){
    alignmentSlot=-1;slotAction=0;waitingRelease=false;
    SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
#ifndef DOCKALIGN_TEST_ROOM
    memset(heightActions,0,sizeof heightActions);
    memset(heightHeld,0,sizeof heightHeld);
#endif
    SetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API",NULL);
    SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
}
static bool canStopWheel(void){
#ifdef DOCKALIGN_TEST_ROOM
    return GetProcAddress(GetModuleHandleW(NULL),"testWheelStop") &&
           GetEnvironmentVariableA("TEST_FIRST_HEIGHT",NULL,0);
#else
    return true;
#endif
}
#ifndef DOCKALIGN_TEST_ROOM
static uintptr_t wheelAction(uintptr_t input,unsigned offset){
    uintptr_t actions[2],action;
    unsigned id,actual;
    if(!copyField(input+offset,&id,4) || id>=1024 ||
       !copyField(input+host.actions,actions,sizeof actions) || !actions[0] ||
       actions[1]<actions[0] || (actions[1]-actions[0])/8<=id ||
       !copyField(actions[0]+8*id,&action,8) || !action ||
       !copyField(action+host.actionId,&actual,4) || actual!=id)return 0;
    return action;
}
// A layout says where each value lives, not that this build still uses it the
// same way. Before the first use, check it against the running player: the
// games list must point back at its owner, the three VR actions must carry
// their own ids and the three functions must be code in the player image.
// Not ready is not a failure: the player and its UI appear during startup.
static bool hostConfirmed(void){
    if(hostChecked)return hostChecked>0;
    uintptr_t player=livePlayer(),ui=0,owner=0;
    if(!hostSource || !player || !copyField(player+host.liveUI,&ui,8) || !ui)return false;
    uintptr_t input=player+host.input;
    bool ok=copyField(ui+host.frontend+host.owner,&owner,8) && owner==ui &&
        wheelAction(input,host.viewUp) && wheelAction(input,host.viewDown) && wheelAction(input,host.centering) &&
        hostCall(host.select) && hostCall(host.newSlot) && hostCall(host.setSlot);
    hostChecked=ok?1:-1;
    if(!ok){
        hostSource=0;
        SetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API",NULL);
        roomLog("Games list layout does not match the running VPX. Games list features are off. Table alignment is unaffected.");
    }else if(hostSource!=1)roomLog("Games list layout confirmed against the running VPX.");
    return ok;
}
// Record transitions only. This distinguishes missing VPX input from a
// placement lock and from a panel that moved without its overlay.
static void traceHeightButtons(void){
    uintptr_t vr=liveDevice();
    if(!vr)return;
    for(int i=0;i<2;i++){
        if(!heightActions[i])heightActions[i]=wheelAction(livePlayer()+host.input,i?host.viewDown:host.viewUp);
        unsigned char held,placing;
        if(!heightActions[i] || !copyField(heightActions[i]+host.pressed,&held,1) || held==heightHeld[i])continue;
        heightHeld[i]=held;
        if(held && copyField(vr+host.positioning,&placing,1)){
            char line[128];
            snprintf(line,sizeof line,"VPX height %s pressed. Positioning %s, cabinet follow %s.",
                     i?"down":"up",placing?"active":"off",getFollowHeight()?"on":"off");
            roomLog(line);
        }
    }
}
static bool pulseCalibration(uintptr_t player,bool start){
    typedef int (*NewSlot)(void*);
    typedef void (*SetSlot)(void*,int,bool);
    NewSlot newSlot=(NewSlot)hostCall(host.newSlot);
    SetSlot set=(SetSlot)hostCall(host.setSlot);
    uintptr_t action=wheelAction(player+host.input,host.centering);
    unsigned char held;
    if(!newSlot || !set || !action || !copyField(action+host.pressed,&held,1))return false;
    if(held){
        if(start)return false; // A physical press already owns the toggle.
        if(!waitingRelease)roomLog("Wheel placement complete. Release Align to enable height changes.");
        waitingRelease=true;return false;
    }
    if(slotAction!=action || alignmentSlot<0){
        alignmentSlot=newSlot((void*)action);
        slotAction=action;
    }
    if(alignmentSlot<0)return false;
    set((void*)action,alignmentSlot,true);
    set((void*)action,alignmentSlot,false);
    return true;
}
#else
static bool hostConfirmed(void){return hostSource!=0;}
static bool pulseCalibration(uintptr_t player,bool start){
    typedef bool (*TestPulse)(uintptr_t);
    TestPulse pulse=(TestPulse)GetProcAddress(GetModuleHandleW(NULL),start?"testWheelStart":"testWheelStop");
    return pulse && pulse(player);
}
#endif
// The layer asks for this when it restores the saved dock on return to the
// games list. A synthetic OpenXR thumbstick press is discarded whenever a
// controller ray rests on the panel, so start positioning through the same
// direct action used to end it. Wait for the panel and for a released button.
// The layer withdraws a request that VPX has not honored after two seconds.
static void startWheelPlacement(void){
    char request[32];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_MENU_START",request,sizeof request);
    if(!n || n>=sizeof request)return;
    ULONGLONG age=GetTickCount64()-strtoull(request,NULL,10);
    uintptr_t player=livePlayer(),vr=liveDevice();
    unsigned char enabled,interactive;
    if(age>3000 || !player || !vr || !copyField(vr+host.positioning,&enabled,1) ||
       !copyField(vr+host.interactive,&interactive,1) || enabled){
        SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
        roomLog("Saved wheel placement not started. Positioning already on, unavailable or request expired.");
        return;
    }
    if(interactive!=1 || !pulseCalibration(player,true))return;
    SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
    if(copyField(vr+host.positioning,&enabled,1) && enabled)
        roomLog("Wheel positioning started for the saved dock.");
    else roomLog("VPX did not start wheel positioning. Dock both controllers and align manually.");
}
static void finishWheelPlacement(void){
    char request[32];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_MENU_STOP",request,sizeof request);
    if(!n || n>=sizeof request)return;
    ULONGLONG age=GetTickCount64()-strtoull(request,NULL,10);
    if(age<120)return; // Allow the render thread to consume the grip pair.
    uintptr_t player=livePlayer(),vr=liveDevice();
    unsigned char enabled,interactive;
    if(age>15000 || !player || !vr || !copyField(vr+host.positioning,&enabled,1) ||
       !copyField(vr+host.interactive,&interactive,1) || interactive!=1 || enabled!=1){
        SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
        waitingRelease=false;
        roomLog("Wheel stop cleared. Positioning already off, unavailable or request expired.");
        return;
    }
    if(!pulseCalibration(player,false))return;
    SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
    waitingRelease=false;
    if(copyField(vr+host.positioning,&enabled,1) && !enabled)
        roomLog("Wheel positioning ended. Height adjustments enabled.");
    else roomLog("VPX did not end wheel positioning. Press Align again to exit positioning.");
}

// Only subscribed for a standalone image with a known layout. Its public API has
// no panel pose. Sample the applied height, including holds and custom bindings,
// independently of SDL discovery. Never write to the player or saved dock.
static bool havePanel;
static float baseY,lastOffset,lastWidth,lastRotation[4];
static void resetWheelHeight(void){
    havePanel=false;lastOffset=0;
    SetEnvironmentVariableA("DOCKALIGN_PANEL_DY",NULL);
}
static void updateWheelHeight(void){
    uintptr_t vr=liveDevice();
    // Matching PDB: interactive, reanchor, pose (quaternion then xyz),
    // pose valid, width and continuous controller positioning.
    unsigned char flags[2],valid,positioning;
    float pose[7],width;
    if(!vr || !copyField(vr+host.interactive,flags,1) || flags[0]!=1 ||
       !copyField(vr+host.reanchor,flags+1,1) || flags[1] ||
       !copyField(vr+host.poseValid,&valid,1) || valid!=1 ||
       !copyField(vr+host.positioning,&positioning,1) || positioning ||
       !copyField(vr+host.pose,pose,sizeof pose) || !isfinite(pose[5]) ||
       !copyField(vr+host.width,&width,4) || !isfinite(width) || width<=0){
        if(havePanel)resetWheelHeight();
        return;
    }
    if(!havePanel || width!=lastWidth || memcmp(lastRotation,pose,sizeof lastRotation) ||
       GetEnvironmentVariableA("DOCKALIGN_REBASE_HEIGHT",NULL,0)){
        SetEnvironmentVariableA("DOCKALIGN_REBASE_HEIGHT",NULL);
        resetWheelHeight();
        baseY=pose[5];lastWidth=width;memcpy(lastRotation,pose,sizeof lastRotation);
        havePanel=true;
    }
    float dy=pose[5]-baseY;
    if(!isfinite(dy) || dy==lastOffset)return;
    if(lastOffset==0 && dy!=0)roomLog("VPX games list height changed.");
    lastOffset=dy;
    char microns[32];snprintf(microns,sizeof microns,"%.0f",dy*1000000.);
    SetEnvironmentVariableA("DOCKALIGN_PANEL_DY",microns);
}
static void wheelFrame(unsigned id,void *ctx,void *data){
    (void)id;(void)ctx;(void)data;
    if(!menuRunning)return;
    if(hostConfirmed()){
#ifndef DOCKALIGN_TEST_ROOM
        traceHeightButtons();
#endif
        startWheelPlacement();
        finishWheelPlacement();
        updateWheelHeight();
    }
    static char previous[2048],device[128];
    static WheelSignal signals[22];
    static WheelPull pull;
    static unsigned shortcuts;
    static uint32_t joystick;
    static ULONGLONG retry;
    char config[2048];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_PANEL",config,sizeof config);
    if(!n || n>=sizeof config){if(sampled)resetWheelInput();return;}
    if(strcmp(previous,config)){
        publishPull(0);strcpy(previous,config);joystick=0;retry=0;sampled=false;
        char *cursor=NULL,*token=strtok_s(config,"|",&cursor);
        if(!token || strlen(token)>=sizeof device){previous[0]=0;return;}
        strcpy(device,token);
        token=strtok_s(NULL,"|",&cursor);shortcuts=token?strtoul(token,NULL,10):0;
        for(int i=0;i<22;i++){token=strtok_s(NULL,"|",&cursor);signals[i]=parseSignal(token?token:"");}
        pull=parsePull(strtok_s(NULL,"|",&cursor));
    }
    ULONGLONG now=GetTickCount64();
    if(!joystick && now>=retry){joystick=findWheelDevice(device);retry=now+750;}
    void *joy=joystick?wheelJoy(joystick):NULL;
    if(!joy){joystick=0;if(sampled)resetWheelInput();return;}
    unsigned mask=0;
    for(int i=0;i<22;i++)if(pressed(joy,signals[i]))mask|=1u<<i;
    publishPull(readPull(&pull,device,joy,now));
    applyMask(mask,shortcuts);
}
