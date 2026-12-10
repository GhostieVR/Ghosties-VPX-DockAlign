// Standalone 7267 only. Called on VPX's logic thread during OnPrepareFrame.
// The matching PDB identifies the embedded FrontendUI and its normal selection
// method. Never patch the catalog, synthesize navigation keys or launch a game.
static unsigned wheelFrameId;
static bool menuRunning,showGameLabels;
static unsigned previousMask;
static bool sampled;
static void resetWheelInput(void){
    sampled=false;previousMask=0;showGameLabels=false;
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
static bool randomWheel(void){
    uintptr_t image=(uintptr_t)GetModuleHandleW(NULL),player=0,ui=0,owner=0,range[3];
    int current;
#ifdef DOCKALIGN_TEST_ROOM
    return false;
#endif
    if(!copyField(image+0x186bcb8,&player,8) || !player ||
       !copyField(player+0x52050,&ui,8) || !ui)return false;
    uintptr_t wheel=ui+0x1b98;
    if(!copyField(wheel+0x1d8,&owner,8) || owner!=ui ||
       !copyField(wheel,range,sizeof range) || !range[0] || range[1]<range[0] ||
       range[2]<range[1] || (range[1]-range[0])%4 || range[1]-range[0]>4000000 ||
       !copyField(wheel+0x2b4,&current,4))return false;
    int count=(int)((range[1]-range[0])/4),pick=otherIndex(count,current);
    if(pick<0)return false;
    typedef void (*Select)(void*,int,bool);
    ((Select)(image+0x664010))((void*)wheel,pick,true);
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
static void wheelFrame(unsigned id,void *ctx,void *data){
    (void)id;(void)ctx;(void)data;
    if(!menuRunning)return;
    static char previous[2048],device[128];
    static WheelSignal signals[22];
    static unsigned shortcuts;
    static uint32_t joystick;
    static ULONGLONG retry;
    char config[2048];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_PANEL",config,sizeof config);
    if(!n || n>=sizeof config){if(sampled)resetWheelInput();return;}
    if(strcmp(previous,config)){
        strcpy(previous,config);joystick=0;retry=0;sampled=false;
        char *cursor=NULL,*token=strtok_s(config,"|",&cursor);
        if(!token || strlen(token)>=sizeof device){previous[0]=0;return;}
        strcpy(device,token);
        token=strtok_s(NULL,"|",&cursor);shortcuts=token?strtoul(token,NULL,10):0;
        for(int i=0;i<22;i++){token=strtok_s(NULL,"|",&cursor);signals[i]=parseSignal(token?token:"");}
    }
    ULONGLONG now=GetTickCount64();
    if(!joystick && now>=retry){joystick=findWheelDevice(device);retry=now+750;}
    void *joy=joystick?wheelJoy(joystick):NULL;
    if(!joy){joystick=0;if(sampled)resetWheelInput();return;}
    unsigned mask=0;
    for(int i=0;i<22;i++)if(pressed(joy,signals[i]))mask|=1u<<i;
    applyMask(mask,shortcuts);
}
