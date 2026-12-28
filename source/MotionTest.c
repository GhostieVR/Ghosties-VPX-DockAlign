#define DOCKALIGN_NO_CABINET_XR
#include "align.c"
#include <assert.h>
static uint64_t simulated;
static uint64_t testClock(void){return simulated;}
static int last[6];
static uint32_t padId;
static void (*pump)(void);
static int (*peep)(MotionEvent*,int,int,uint32_t,uint32_t);
static void drain(void){
    MotionEvent e;
    pump();
    while(peep(&e,1,2,0,65535)>0)
        if(e.a.type==0x600 && e.a.device==padId && e.a.axis<6)
            last[e.a.axis]=e.a.value;
}
static void step(int ms){
    simulated+=ms*1000000ULL;
    tickMotion();
    drain();
}
// A controller that reports the plunger every 30 ms, read by VPX once a frame.
static void *plungerPad;
static bool (*plungerAxis)(void*,int,int16_t);
static void testPlungerFeed(int frameMs){
    // Hold at 80%, then bring it in at half a stroke a second.
    int from=(int)(.8*32767),t=0,sent[4000],frames=0,report=from;
    plungerAxis(plungerPad,4,(int16_t)from);drain();step(200);
    assert(last[4]==from);
    for(t=1;t<=1600+300;t++){
        simulated+=1000000ULL;
        if((t%30==0 && t<1600) || t==1600)plungerAxis(plungerPad,4,(int16_t)(report=from-from*t/1600));
        if(t%frameMs==0){drain();tickMotion();drain();sent[frames++]=last[4];}
    }
    assert(last[4]==0);
    // Steady motion in: none backs up, none jumps, at most 1 frame in 50 stands still.
    int moving=0,worst=0,idle=0,lagWorst=0;
    for(int i=1;i<frames;i++){
        int stepDown=sent[i-1]-sent[i];
        assert(stepDown>=0);
        double hand=from-from*fmin(1600,(i+1)*frameMs)/1600.0;
        if((i+1)*frameMs>120 && (i+1)*frameMs<1560){
            moving++;
            if(stepDown>worst)worst=stepDown;
            if(!stepDown)idle++;
            if(sent[i]-hand>lagWorst)lagWorst=(int)(sent[i]-hand);
        }
    }
    double even=from*frameMs/1600.0;
    printf("Plunger feed at %d ms frames: frame step %.0f expected, %d worst, %d of %d frames idle, at most %.1f%% of travel behind the hand\n",
        frameMs,even,worst,idle,moving,100.0*lagWorst/32767);fflush(stdout);
    assert(worst<=1.5*even+2 && idle*50<=moving && lagWorst<=from*(30+30+frameMs)/1600+300);
    // Letting go from 80%: a quarter cycle of the spring, 40 ms. The travel
    // sent is at rest within 40 + 30 report + 30 release + two frames.
    plungerAxis(plungerPad,4,(int16_t)from);drain();step(300);
    for(t=1;t<=40+30+30+2*frameMs;t++){
        simulated+=1000000ULL;
        if(t%30==0 || t==40)plungerAxis(plungerPad,4,(int16_t)(t>=40?0:from*cos(3.141592653589793/2*t/40)));
        if(t%frameMs==0){drain();tickMotion();drain();}
    }
    assert(last[4]==0);
    // Let the launch that follows a let-go run out.
    step(100);step(100);assert(last[3]==0);
}
// With a speed axis mapped, a guided plunger sends no speed and a plunger that
// is let go sends VPX's launch speed for the height it fell from.
static void bringIn(int from,int to,double strokesPerSecond,int frameMs,bool finish){
    int ms=(int)((from-to)/32767.0/strokesPerSecond*1000);
    for(int t=1;t<=ms;t++){
        simulated+=1000000ULL;
        if((t%30==0 && t<ms) || (t==ms && finish))plungerAxis(plungerPad,4,(int16_t)(from-(from-to)*(double)t/ms));
        if(t%frameMs==0){drain();tickMotion();drain();assert(last[3]==0);}
    }
}
static int letGoFrom(int from,int frameMs){
    int speed=0;
    for(int t=1;t<=260;t++){
        simulated+=1000000ULL;
        if((t%30==0 && t<40) || t==40)plungerAxis(plungerPad,4,(int16_t)(t>=40?0:from*cos(3.141592653589793/2*t/40)));
        if(t%frameMs==0){drain();tickMotion();drain();if(last[3]<speed)speed=last[3];}
        if(t==40+2*frameMs)assert(last[3]<0);
        if(t>=40+30+2*frameMs)assert(last[4]==0);
    }
    assert(last[3]==0 && last[4]==0);
    return speed;
}
// Guided return strength: a hand bringing the plunger in from half travel at
// 3 strokes a second, reported every 10 ms. Returns the speed of the travel
// sent between 15% and 3%, in axis counts a millisecond. No launch is sent, the
// travel never backs up and reaches rest, and a let-go is not changed.
static double testGuidedReturn(int frameMs,int *restMs){
    int half=32767/2,high=(int)(.8*32767);
    plungerAxis(plungerPad,4,(int16_t)half);drain();step(400);
    assert(last[4]==half);
    int ms=(int)(.5/3*1000),tHigh=-1,tLow=-1,vHigh=0,vLow=0,prev=half;
    *restMs=-1;
    for(int t=1;t<=ms+800;t++){
        simulated+=1000000ULL;
        if(t<=ms && (t%10==0 || t==ms))plungerAxis(plungerPad,4,(int16_t)(half-half*(double)t/ms));
        if(t%frameMs==0){
            drain();tickMotion();drain();
            assert(last[3]==0 && last[4]<=prev);prev=last[4];
            if(tHigh<0 && last[4]<=.15*32767){tHigh=t;vHigh=last[4];}
            if(tLow<0 && last[4]<=.03*32767){tLow=t;vLow=last[4];}
            if(*restMs<0 && !last[4])*restMs=t;
        }
    }
    assert(last[4]==0 && tLow>tHigh);
    plungerAxis(plungerPad,4,(int16_t)high);drain();step(400);
    assert(last[4]==high);
    int sent=letGoFrom(high,frameMs);
    assert(abs(-sent-(int)lround(100/13.0*.8/20*32768))<=4);
    return (vHigh-vLow)/(double)(tLow-tHigh);
}
static void testPlungerSpeed(int frameMs){
    int full=32767,high=(int)(.8*32767),half=32767/2;
    const double speeds[]={.2,1.3,3};
    for(int i=0;i<3;i++){
        plungerAxis(plungerPad,4,(int16_t)full);drain();step(400);
        bringIn(full,0,speeds[i],frameMs,true);
        drain();for(int j=0;j<6;j++){step(50);assert(last[3]==0);}
        assert(last[4]==0);
    }
    // Scale 20: an axis value of -32768 is 20 strokes a second.
    plungerAxis(plungerPad,4,(int16_t)high);drain();step(400);
    int speed=letGoFrom(high,frameMs),want=(int)lround(100/13.0*.8/20*32768);
    printf("Plunger speed at %d ms frames: let go from 80%% sends %d, %d wanted",frameMs,-speed,want);
    assert(abs(-speed-want)<=4);
    // Guided halfway in, then let go.
    plungerAxis(plungerPad,4,(int16_t)full);drain();step(400);
    bringIn(full,half,.5,frameMs,false);
    speed=letGoFrom(half,frameMs);
    printf(", from 50%% after guiding %d",-speed);
    assert(-speed>=(int)(100/13.0*.45/20*32768) && -speed<=(int)(100/13.0*.6/20*32768));
    // A short pull brought in by hand sends no speed. Until 1.13.13 each of
    // these was launched from its full height: a hand covers a short pull
    // within the 80 ms the old test allowed.
    // These hands take 140 to 170 ms. This test hands over reports once a frame,
    // which at 22 ms frames makes a fall look up to a frame shorter than it was.
    const double pulls[]={.25,.4,.6},rates[]={1.8,2.5,3.5};
    for(int i=0;i<3;i++){
        int from=(int)(pulls[i]*32767);
        plungerAxis(plungerPad,4,(int16_t)from);drain();step(400);
        bringIn(from,0,rates[i],frameMs,true);
        drain();for(int j=0;j<6;j++){step(50);assert(last[3]==0);}
        assert(last[4]==0);
    }
    // The same short pull let go is still launched from its height.
    int quarter=32767/4;
    plungerAxis(plungerPad,4,(int16_t)quarter);drain();step(400);
    speed=letGoFrom(quarter,frameMs);
    printf(", from 25%% %d",-speed);
    assert(abs(-speed-(int)lround(100/13.0*.25/20*32768))<=4);
    // Recorded on the cabinet: a full pull let go never reports rest before it
    // bounces. Full launch at the first low report, travel at rest throughout.
    const double bounce[]={.67,.04,.5,0,.22,0};
    plungerAxis(plungerPad,4,(int16_t)full);drain();step(400);
    speed=0;
    for(int t=1;t<=400;t++){
        simulated+=1000000ULL;
        if(t%30==0 && t<=180)plungerAxis(plungerPad,4,(int16_t)(bounce[t/30-1]*full));
        if(t%frameMs==0){
            drain();tickMotion();drain();
            if(last[3]<speed)speed=last[3];
            if(t>=60+2*frameMs && t<=170)assert(last[3]<0);
            if(t>=60+30+2*frameMs)assert(last[4]<=full/50);
        }
    }
    assert(last[3]==0 && last[4]==0);
    printf(", bounced from 100%% %d\n",-speed);fflush(stdout);
    assert(abs(-speed-(int)lround(100/13.0/20*32768))<=4);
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
    padId=id;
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
    axis(pad,4,0);drain();
    // The cabinet's own setting: 30 ms release, straight curve.
    f=_wfopen(path,L"w");assert(f);fputs("0 30 0 100",f);fclose(f);
    // The feed and the speed axis work together: map a speed axis on a spare axis of the pad.
    axis(pad,3,0);drain();
    static wchar_t iniPath[32768];
    siblingPath(iniPath,profilePath,L"test.ini");
    f=_wfopen(iniPath,L"a");assert(f);
    fprintf(f,"Mapping.Plunger0.Velocity = %s_1;515;V;0;20;0.45\n",name);fclose(f);
    // A speed axis mapped without DockAlign's own setting is the plunger's hardware: left alone.
    startMotion();
    assert(filtering && !speedDevice);
    stopMotion();
    siblingPath(path,profilePath,L"plunger-speed.txt");
    f=_wfopen(path,L"w");assert(f);fputs("on",f);fclose(f);
    plungerPad=pad;plungerAxis=axis;
    const int frameTimes[]={11,14,22};
    for(int i=0;i<3;i++){
        startMotion();
        assert(filtering && releaseMs==30 && speedDevice);
        simulated=motionAxes[2].last;
        ticksNS=testClock;
        testPlungerFeed(frameTimes[i]);
        stopMotion();
    }
    puts("PASS plunger feed with a speed axis: 30 ms reports become steady frame steps at 90, 72 and 45 fps, let-go reaches rest");
    const int speedFrames[]={7,11,14,22};
    for(int i=0;i<4;i++){
        startMotion();
        assert(filtering && speedDevice);
        simulated=motionAxes[2].last;
        ticksNS=testClock;
        testPlungerSpeed(speedFrames[i]);
        stopMotion();
    }
    puts("PASS plunger speed: none at 0.2, 1.3 and 3 strokes a second or for a short pull brought in by hand, VPX's launch speed when let go, at 144 to 45 fps");
    // The speed axis alone, with no plunger filter set, still connects.
    siblingPath(path,profilePath,L"input-filters.txt");
    f=_wfopen(path,L"w");assert(f);fputs("0 0 0 100",f);fclose(f);
    startMotion();
    assert(filtering && speedDevice && motionAxes[2].device && !motionAxes[0].device);
    simulated=motionAxes[2].last;
    ticksNS=testClock;
    testPlungerSpeed(11);
    stopMotion();
    {
        wchar_t guidedPath[32768];
        siblingPath(guidedPath,profilePath,L"guided-return.txt");
        double speed[2];
        int rest[2];
        for(int pass=0;pass<2;pass++){
            if(pass){f=_wfopen(guidedPath,L"w");assert(f);fputs("60",f);fclose(f);}
            startMotion();
            assert(filtering && speedDevice && guidedPercent==(pass?60:100));
            simulated=motionAxes[2].last;
            ticksNS=testClock;
            speed[pass]=testGuidedReturn(11,&rest[pass]);
            stopMotion();
        }
        _wremove(guidedPath);
        printf("Guided return from 50%% at 3 strokes a second: travel sent arrives at %.1f strokes a second and rests after %d ms, at 60%% strength %.1f and %d ms\n",
            speed[0]*1000/32767,rest[0],speed[1]*1000/32767,rest[1]);fflush(stdout);
        assert(speed[0]*1000/32767>2.7 && speed[0]*1000/32767<3.3);
        // The hand's speed is taken from its last 40 ms or so, where this hand's final report is a short one.
        assert(speed[1]/speed[0]>.45 && speed[1]/speed[0]<.68);
        puts("PASS guided return strength: 60% brings the last fifth of the travel in at about half to two thirds of the hand's speed, no launch, let-go unchanged, off without settings/guided-return.txt");
    }
    _wremove(path);
    siblingPath(path,profilePath,L"plunger-speed.txt");
    _wremove(path);
    siblingPath(path,profilePath,L"input-filters.txt");
    puts("PASS plunger speed with no plunger filter set, off without settings/plunger-speed.txt");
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
    // X-Arcade Sensor mode: hammering both flippers holds the nudge, a shake alone still passes.
    {
        bool (*button)(void*,int,bool)=(void*)GetProcAddress(lib,"SDL_SetJoystickVirtualButton");
        assert(button);
        SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
        siblingPath(path,profilePath,L"input-filters.txt");
        f=_wfopen(path,L"w");assert(f);fputs("0 0 0 100",f);fclose(f);
        siblingPath(path,profilePath,L"x-arcade-nudge.txt");
        f=_wfopen(path,L"w");assert(f);fputs("50",f);fclose(f);
        f=_wfopen(iniPath,L"a");assert(f);
        fprintf(f,"Mapping.LeftFlipper = Key;42 | %s_1;4\nMapping.RightFlipper = %s_1;5 & %s_1;6 | %s_1;5\n",name,name,name,name);fclose(f);
        // mode 0: shake only. 1: shake while both flippers are hammered at 7 a second each.
        // 2: one flipper hammered. 3: both at 3 a second each, the slowest that counts.
        double shaken[4],quietAt=0;
        for(int mode=0;mode<4;mode++){
            axis(pad,0,0);axis(pad,1,0);drain();
            startMotion();
            assert(filtering && ringOn[0] && ringOn[1] && mashButtonCount==2);
            simulated=motionAxes[0].last;
            ticksNS=testClock;
            int period=mode==3?333:143,top=0,late=0;
            for(int t=0;t<6000;t++){
                simulated+=1000000ULL;
                if(mode && t<4000){
                    if(t%period==0){button(pad,4,true);if(mode!=2)button(pad,5,true);}
                    if(t%period==40){button(pad,4,false);button(pad,5,false);}
                }
                // The cabinet rocked at its own rate, 5.5 times a second, to 90% of travel.
                if(t%4==0)axis(pad,0,(int16_t)(t<4000?29500*sin(2*3.141592653589793*5.5*t/1000):0));
                if(t%11==0){drain();tickMotion();drain();}
                if(t>=1000 && t<4000 && abs(last[0])>top)top=abs(last[0]);
                if(t>=4900 && abs(last[0])>late)late=abs(last[0]);
                if(mode==1 && t==2000)assert(mashOn && ringAxis(&motionAxes[0])->mute);
                if(mode==1 && !quietAt && t>4000 && !mashOn)quietAt=t-4000;
            }
            shaken[mode]=top/32768.0;
            assert(!mashOn && late<700);
            if(mode==1 || mode==3){
                // Afterwards one slap still arrives as a push.
                int slap=0;
                for(int t=0;t<400;t++){
                    simulated+=1000000ULL;
                    if(t%4==0)axis(pad,0,(int16_t)(t<60?26000*sin(3.141592653589793*t/60):0));
                    if(t%11==0){drain();tickMotion();drain();}
                    if(abs(last[0])>slap)slap=abs(last[0]);
                }
                assert(slap>8000);
            }
            stopMotion();
        }
        printf("Shake reaching the game: %.0f%% alone, %.0f%% with both flippers hammered, %.0f%% with one, %.0f%% with both at 3 a second. Nudge back %.0f ms after the last press.\n",
            100*shaken[0],100*shaken[1],100*shaken[2],100*shaken[3],quietAt);fflush(stdout);
        // A passed shake arrives at 60% strength: 90% of travel is sent as about 61%.
        assert(shaken[0]>.5 && shaken[0]<.7 && shaken[2]>.5 && shaken[2]<.7 && shaken[1]<.02 && shaken[3]<.02 && quietAt>300 && quietAt<1000);
        _wremove(path);
        // Flippers on the keyboard only: the guard stays off and the sensor mode is unchanged.
        siblingPath(path,profilePath,L"x-arcade-nudge.txt");
        f=_wfopen(path,L"w");assert(f);fputs("50",f);fclose(f);
        WritePrivateProfileStringW(L"Input",L"Mapping.RightFlipper",L"Key;54",iniPath);
        startMotion();
        assert(filtering && ringOn[0] && !mashButtonCount);
        stopMotion();
        _wremove(path);
        puts("PASS flipper mash guard: hammering both flippers held, shake alone and one flipper pass, nudge returns, off without two buttons");
    }
    puts("PASS Unicode key, table pull curve and nudge gain, same-name fallback");
    puts("PASS rebound, independent axes, recovery and strong counter-nudge");
    puts("PASS SDL virtual joystick, curve, release, smoothing, rest, unrelated axis and removal");
    return 0;
}
