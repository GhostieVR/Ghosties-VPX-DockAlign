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
int wmain(int argc,wchar_t **argv){
    assert(argc==3);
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
    puts("PASS SDL virtual joystick, curve, release, smoothing, rest, unrelated axis and removal");
    return 0;
}
