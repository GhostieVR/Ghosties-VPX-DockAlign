#define DOCKALIGN_NO_CABINET_XR
#include "align.c"
#include <assert.h>
static uint64_t simulated;
static uint64_t testClock(void){return simulated;}
static int last[6];
static void (*pump)(void);
static int (*peep)(MotionEvent*,int,int,uint32_t,uint32_t);
static void drain(void){
    MotionEvent e;
    pump();
    while(peep(&e,1,2,0,65535)>0)
        if(e.a.type==0x600 && e.a.device==motionAxes[0].device && e.a.axis<6)
            last[e.a.axis]=e.a.value;
}
static void step(int ms){
    simulated+=ms*1000000ULL;
    tickMotion();
    drain();
}
// Still, tracked grips for the sampling window checks below.
static XrResult XRAPI_CALL stillLocate(XrSpace space,XrSpace base,XrTime time,XrSpaceLocation *loc){
    (void)base;(void)time;
    loc->locationFlags=XR_SPACE_LOCATION_POSITION_VALID_BIT|XR_SPACE_LOCATION_POSITION_TRACKED_BIT;
    loc->pose.position=(Point){space==leftSpace?-.2f:.2f,.9f,-.5f};
    return XR_SUCCESS;
}
// Returns nanoseconds of stillness before the first lock, or -1 within two seconds.
static long long lockAfter(const int *periodsMs,int periods){
    XrSpace base=(XrSpace)7;
    XrTime begin=1000000000,t=begin;
    head=count=0;historyBase=XR_NULL_HANDLE;lastFrame=0;samples.count=0;
    for(int f=0;t-begin<=2000000000LL;f++){
        Pair out,raw;
        collect(base,t);
        if(settled(base,t,&out,&raw)){
            assert(fabs(raw.left.x+.2)<1e-6 && fabs(raw.right.x-.2)<1e-6 && fabs(raw.left.y-.9)<1e-6);
            return t-begin;
        }
        t+=periodsMs[f%periods]*1000000LL;
    }
    return -1;
}
static void testFrameRates(void){
    leftSpace=(XrSpace)1;rightSpace=(XrSpace)2;locate=stillLocate;
    // Headset rates and their reprojected fractions down to 15 fps.
    const int rates[]={8,11,13,14,17,22,25,28,31,32,33,34,36,42,45,50,56,60,67};
    for(size_t i=0;i<sizeof rates/sizeof *rates;i++){
        long long ns=lockAfter(&rates[i],1);
        assert(ns>=SAMPLE_STILL && ns<SAMPLE_STILL+rates[i]*1000000LL);
    }
    const int uneven[]={20,45,11,70,33};
    long long ns=lockAfter(uneven,5);
    assert(ns>=SAMPLE_STILL && ns<SAMPLE_STILL+70000000);
    // A gap over 100 ms is a tracking discontinuity and must never lock.
    const int stalled[]={101};
    assert(lockAfter(stalled,1)<0);
    leftSpace=rightSpace=XR_NULL_HANDLE;locate=NULL;
    head=count=0;historyBase=XR_NULL_HANDLE;lastFrame=0;samples.count=0;tracking=false;
    puts("PASS still grips lock after 300 ms from 120 to 15 fps, uneven pacing, never across a stall");
}
int wmain(int argc,wchar_t **argv){
    assert(argc==3);
    for(int deg=0;deg<360;deg+=5){
        double angle=deg*3.141592653589793/180;
        Point f={(float)sin(angle),0,(float)-cos(angle)},p={.18f,.96f,-.61f};
        Point initial=cabinetPreviewPosition(p,f);
        assert(fabs(initial.y-(p.y-.42))<.000001);
        assert(fabs(initial.x-p.x-.5873*f.x)<.000001);
        assert(fabs(initial.z-p.z-.5873*f.z)<.000001);
        Point q=cabinetDisplayPosition(p,f);
        assert(q.y==p.y && fabs(distance(q,p)-.0127)<.000001);
        assert(fabs((q.x-p.x)*f.x+(q.z-p.z)*f.z+.0127)<.000001);
    }
    puts("PASS preview, alignment and return 12.7 mm toward player at 72 headings, height unchanged");
    XrPosef origin={{0,.70710678f,0,.70710678f},{1,2,3}};
    Point transformed=inNewOrigin((Point){1,3,2},origin);
    assert(distance(transformed,(Point){1,1,0})<.00001);
    puts("PASS inverse tracking-origin translation and yaw");
    testFrameRates();
    NudgeState neutral={0};
    assert(DockAlignNudge(&neutral,.8,1,0,0,0)==.8);
    assert(DockAlignNudge(&neutral,-.3,1,0,0,0)==-.3);
    assert(DockAlignNudge(&neutral,.2,1,0,60,0)==.2);
    NudgeState x={0},y={0};
    assert(DockAlignNudge(&x,.12,1,0,60,180)==.12);
    assert(DockAlignNudge(&x,.8,5,30,60,180)==.8);
    assert(DockAlignNudge(&x,0,5,30,60,180)==0);
    assert(fabs(DockAlignNudge(&x,-.3,25,0,60,180)+.15)<1e-6);
    assert(DockAlignNudge(&y,-.3,30,0,60,180)==-.3);
    assert(fabs(DockAlignNudge(&x,-.3,60,0,60,180)+.21)<1e-6);
    assert(DockAlignNudge(&x,-.3,90,0,60,180)==-.3);
    DockAlignNudge(&x,.8,1,30,60,180);
    DockAlignNudge(&x,-.5,5,30,60,180);
    assert(fabs(DockAlignNudge(&x,-.75,10,30,60,180))<.5);
    for(int sign=-1;sign<=1;sign+=2){
        NudgeState slap={0};
        assert(DockAlignNudge(&slap,sign,1,60,85,400)==sign);
        DockAlignNudge(&slap,0,20,60,85,400);
        DockAlignNudge(&slap,-.9*sign,40,60,85,400);
        double back=DockAlignNudge(&slap,.95*sign,40,60,85,400);
        assert(fabs(back+.9*sign*(1-.85*.75)*(1-exp(-40./60)))<1e-8 && slap.returning && slap.age==100);
        assert(fabs(DockAlignNudge(&slap,-sign,35,60,85,400))<.25);
        DockAlignNudge(&slap,0,10,60,85,400);
        assert(DockAlignNudge(&slap,-.7*sign,50,60,85,400)==-.7*sign);
        assert(DockAlignNudge(&slap,sign,400,60,85,400)==sign);
        NudgeState quick={0};
        assert(DockAlignNudge(&quick,sign,1,0,85,400)==sign);
        DockAlignNudge(&quick,0,10,0,85,400);
        assert(fabs(DockAlignNudge(&quick,-sign,49,0,85,400))<.3);
        assert(DockAlignNudge(&quick,sign,1,0,0,400)==sign);
    }
    puts("PASS full-scale alternating rebounds, both directions, quiet rearm, expiry and bypass");
    HMODULE lib=LoadLibraryW(argv[1]);
    assert(lib);
    bool (*init)(uint32_t)=(void*)GetProcAddress(lib,"SDL_Init");
    uint32_t (*attach)(void*)=(void*)GetProcAddress(lib,"SDL_AttachVirtualJoystick");
    void *(*openPad)(uint32_t)=(void*)GetProcAddress(lib,"SDL_OpenJoystick");
    bool (*axis)(void*,int,int16_t)=(void*)GetProcAddress(lib,"SDL_SetJoystickVirtualAxis");
    pump=(void*)GetProcAddress(lib,"SDL_PumpEvents");
    peep=(void*)GetProcAddress(lib,"SDL_PeepEvents");
    joystickGuid=(void*)GetProcAddress(lib,"SDL_GetJoystickGUIDForID");
    assert(init(0x2200));
    uint8_t desc[136]={136};
    desc[12]=6;
    desc[14]=11;
    uint32_t id=attach(desc);
    void *pad=openPad(id);
    assert(pad);
    MotionGuid guid=joystickGuid(id);
    char name[80]="SDLJoy_";
    for(int j=0;j<16;j++)sprintf(name+7+2*j,"%02x",guid.bytes[j]);
    // Require a new test directory so existing settings cannot be overwritten.
    if(!CreateDirectoryW(argv[2],NULL))return 2;
    wcscpy(profilePath,argv[2]);
    wcscat(profilePath,L"\\cabinet.txt");
    siblingPath(logPath,profilePath,L"test.log");
    wchar_t path[32768];
    siblingPath(path,profilePath,L"test.ini");
    SetEnvironmentVariableW(L"DOCKALIGN_INPUT_INI",path);
    FILE *f=_wfopen(path,L"w");
    assert(f);
    fprintf(f,"[Input]\nMapping.Nudge0.AccX = %s_1;512;A;0.2;9.8;1\nMapping.Nudge0.AccY = %s_1;513;A;0.2;-9.8;1\nMapping.Plunger0.Position = %s_1;516;P;0;1;1\n",name,name,name);
    fclose(f);
    siblingPath(path,profilePath,L"input-filters.txt");
    f=_wfopen(path,L"w");assert(f);fputs("15 100 100 100",f);fclose(f);
    drain();
    startMotion();
    assert(filtering && motionAxes[2].device==id);
    simulated=ticksNS();
    ticksNS=testClock;
    axis(pad,4,16384);drain();
    assert(abs(last[4]-8192)<=1);
    axis(pad,4,32767);drain();assert(last[4]==32767);
    axis(pad,4,0);drain();step(50);
    printf("Halfway through release: %d\n",last[4]);fflush(stdout);
    assert(abs(last[4]-16383)<=1);
    step(51);assert(last[4]==0);
    axis(pad,0,6800);drain();step(30);
    assert(last[0]>6554 && last[0]<6800);
    printf("Small nudge above 20%% dead zone: %d\n",last[0]);
    for(int i=0;i<40;i++){
        axis(pad,0,i%2?12000:-12000);drain();step(3);
    }
    assert(abs(last[0])<7400);
    printf("Alternating +/-12000 after smoothing: %d\n",last[0]);
    axis(pad,0,0);axis(pad,3,12345);drain();step(300);
    assert(last[0]==0 && last[3]==12345);
    maxPull=80;
    axis(pad,4,32767);drain();assert(abs(last[4]-26214)<=1);
    axis(pad,4,0);drain();step(120);assert(last[4]==0);
    motionAxes[2].sign=-1;
    axis(pad,4,-32768);drain();assert(abs(last[4]+26214)<=1);
    axis(pad,4,0);drain();step(120);assert(last[4]==0);
    stopMotion();
    axis(pad,4,16384);drain();assert(last[4]==16384);
    f=_wfopen(path,L"w");assert(f);fputs("0 0 0 100 60 180",f);fclose(f);
    startMotion();
    assert(filtering && suppression==60 && !smoothMs);
    simulated=motionAxes[0].last;
    ticksNS=testClock;
    axis(pad,0,30000);drain();assert(last[0]==30000);
    step(20);axis(pad,0,-16000);drain();
    assert(last[0]<-6554 && last[0]>-13000);
    axis(pad,0,0);drain();assert(last[0]==0);
    stopMotion();
    SetEnvironmentVariableW(L"DOCKALIGN_TABLE",L"C:\\Tables\\A\\Caf\x00e9.vpx");
    wchar_t local[32768];
    assert(tableFile(local,L".pull"));
    assert(wcsstr(local,L"A1DA591E8BB873B47F97D3609249CD53.pull"));
    f=_wfopen(local,L"w");assert(f);fputs("80 100 0",f);fclose(f);
    assert(tableFile(local,L".nudge"));
    f=_wfopen(local,L"w");assert(f);fputs("50 0 0 0",f);fclose(f);
    startMotion();
    assert(filtering && maxPull==80 && curvePercent==100 && nudgeGain==50 && !suppression);
    axis(pad,4,0);drain();axis(pad,4,16384);drain();
    assert(abs(last[4]-6554)<=2);
    axis(pad,0,20000);drain();assert(abs(last[0]-13277)<=2);
    stopMotion();
    SetEnvironmentVariableW(L"DOCKALIGN_TABLE",L"C:\\Tables\\B\\Caf\x00e9.vpx");
    startMotion();
    assert(filtering && maxPull==100 && !curvePercent && nudgeGain==100 && suppression==60);
    stopMotion();
    puts("PASS Unicode key, table pull curve and nudge gain, same-name fallback");
    puts("PASS rebound, independent axes, recovery and strong counter-nudge");
    puts("PASS SDL virtual joystick, curve, release, smoothing, rest, unrelated axis and removal");
    return 0;
}
