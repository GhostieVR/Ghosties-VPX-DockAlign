// SDL3 joystick axis events are consumed by VPX before its mapping dead zone.
// Smooth the usable excursion and encode it back into the original axis range.
#include <stdint.h>
#include <shlobj.h>
typedef union {
    struct { uint32_t type,reserved; uint64_t time; uint32_t device; uint8_t axis,pad[3]; int16_t value; } a;
    uint8_t bytes[128];
} MotionEvent;
#include "NudgeRing.h"
typedef struct { uint8_t bytes[16]; } MotionGuid;
typedef bool (*EventFilter)(void*,MotionEvent*);
typedef struct {
    double input,output,peak,age;
    int returning;
    float quietMs; // Negative once the axis has settled. Also mirrored in Tuning.cs.
} NudgeState;

// Both the live graph and the SDL path use this function. Input is signed
// travel outside the existing dead zone, normalized to the remaining range.
__declspec(dllexport) double DockAlignNudge(NudgeState *s,double input,double elapsed,
                                            int smoothing,int suppression,int recovery){
    s->age+=elapsed;
    double previous=s->input;
    double gain=1;
    if(suppression && recovery && s->age<recovery && s->returning)
        gain-=suppression*.01*(1-s->age/recovery);
    double target=previous*gain;
    if(smoothing)s->output+=(target-s->output)*(-expm1(-elapsed/smoothing));
    if(fabs(s->output-target)<0.5/32768)s->output=target;
    s->input=input;
    if(!suppression || !recovery || s->age>=recovery){s->peak=0;s->returning=0;s->quietMs=0;}
    if(suppression && recovery){
        // A hard slap can hit both rails. Amplitude alone cannot distinguish
        // that reversal from a second push. Count time spent at the previous
        // sample, so a single zero crossing never counts as a pause.
        if(s->peak && s->quietMs>=0){
            s->quietMs=fabs(previous)<=.03?s->quietMs+(float)elapsed:0;
            if(s->quietMs>=50)s->quietMs=-1;
        }
        if((!s->peak || s->quietMs<0) && fabs(input)>=.45 &&
           (fabs(previous)<.45 || previous*input<0)){
            s->quietMs=0;
            s->peak=input;
            s->age=0;
            s->returning=0;
            s->output=input;
        }else if(s->peak && !s->returning){
            // Follow the initial stroke back to center so smoothing cannot
            // extend a hard shove after the cabinet has already reversed.
            if(input*s->peak<0){s->returning=1;s->output=0;}
            else {
                if(fabs(input)>fabs(s->peak))s->peak=input;
                s->output=input;
            }
        }
    }
    if(!smoothing){
        double reduction=s->returning?suppression*.01*(1-s->age/recovery):0;
        s->output=input*(1-reduction);
    }
    return s->output;
}
typedef struct {
    uint32_t device;
    int axis,sign,dead;
    double target,output;
    uint64_t last;
    int sent;
    NudgeState nudge;
    // Plunger feed, see plungerFeed.
    double rampFrom,rampTo,rampMs,reportMs;
    uint64_t rampAt,reported;
} MotionAxis;
static MotionAxis motionAxes[3];
static int nudgeGain=100;
static int smoothMs,releaseMs,curvePercent,maxPull,suppression,recoveryMs;
static SRWLOCK motionLock=SRWLOCK_INIT;
static bool filtering;
static EventFilter previousFilter;
static void *previousData;
static bool (*getFilter)(EventFilter*,void**);
static void (*setFilter)(EventFilter,void*);
static bool (*pushEvent)(MotionEvent*);
static uint64_t (*ticksNS)(void);
static uint32_t *(*joysticks)(int*);
static MotionGuid (*joystickGuid)(uint32_t);
static void (*freeSDL)(void*);

// X-Arcade Sensor mode replaces Anti-Jiggy on both nudge axes with NudgeRing.
// settings/x-arcade-nudge.txt holds the cabinet settle while the mode is on.
static NudgeRing rings[2];
static bool ringOn[2];
// X-Arcade Sensor mode: the tuning measured on the X-Arcade tilt sensor, with
// the cabinet settle chosen in Tune nudge. Settle 0 is VPX's own cabinet
// damping, 50 the tested default, 100 the quickest stop.
static void xArcadeRing(NudgeRing *r,int axis,int settle){
    double own=axis?.055:.04,damping=own+(.35-own)*settle/50.0;
    if(axis)nudgeRingSetup(r,5.6,.07,1.5,3,260,.22,450,0,damping,4.3);
    else{
        nudgeRingSetup(r,5.5,.035,1.5,3,260,.5,0,0,damping,4.5);
        // Four held swings start a shake, it comes in over half a second and
        // arrives at 60%. Coming in at once is what swung the plumb bob: at a
        // quarter strength switched in over 25 ms the worst shake in the
        // December 11 recording reached 87% of a 3.40 degree limit, and at 60%
        // eased in over 500 ms it reaches 82% (97% of 2.85). Those are at 60%
        // nudge strength. At 70% it reaches 95% of 3.40, and at the preset's 80%
        // it reaches the limit: that one shake tilts at Medium.
        r->shakeGain=.6;r->shakeInMs=500;r->shakeNeed=4;
    }
}
// Live graph in Tune nudge. Raw is full travel from -1 to 1 and the result is
// what VPX sees after its dead zone.
__declspec(dllexport) double DockAlignXArcadeNudge(int axis,int settle,double raw,double elapsedMs,double dead){
    static NudgeRing preview[2];
    static int previewSettle[2]={-1,-1};
    if(axis<0 || axis>1 || settle<0 || settle>100 || !(dead>=0 && dead<1))return 0;
    if(previewSettle[axis]!=settle){xArcadeRing(&preview[axis],axis,settle);previewSettle[axis]=settle;}
    nudgeRingAdvance(&preview[axis],elapsedMs,dead);
    preview[axis].in=raw;
    return preview[axis].out;
}
// Plunger feed.
// VPX rebuilds a plunger position every millisecond from the reports it is
// given. When none arrives for 10 ms it repeats the last one as if it were
// new (PlungerSensor::StepOneMillisecond). A controller that reports every
// 30 ms, like the X-Arcade, is therefore read as moving, stopping and jumping,
// and the plunger on screen jitters while the hand moves steadily.
// With a speed axis connected (see Plunger speed), the feed gives VPX a
// position every frame: a straight line from the travel
// already sent to each new report, taking as long as reports have been taking
// to arrive. The plunger follows the hand one report late and VPX sees steady
// motion. A controller that reports every few milliseconds is hardly changed.
#define FEED_GAP_MS 60
static double plungerFeed(const MotionAxis *m,uint64_t now){
    double done=m->rampMs>0?(now-m->rampAt)/1e6/m->rampMs:1;
    return done>=1?m->rampTo:m->rampFrom+(m->rampTo-m->rampFrom)*done;
}

// Plunger speed.
// With only a position to go on, VPX decides the plunger was let go as soon as
// it comes in more than 10% of its travel within 100 ms, about one stroke a
// second. It then drives the plunger on screen ahead of the hand at launch
// speed and hits the ball with a launch from the highest point of the last
// 100 ms (PlungerSensor::GetHitVelocity). A plunger guided home by hand passes
// that speed easily, so the plunger lurches and the ball is launched.
// VPX leaves the rule out when the plunger also has a speed axis mapped
// (Mapping.Plunger0.Velocity) and takes the launch from that axis instead.
// DockAlign drives the axis: 0 while the plunger is guided, so the ball is
// pushed at the speed the plunger really arrives with, and VPX's own launch
// speed for the height it fell from when it was let go.
// Let go means it came most of the way in and fell the way a spring drives
// it: half of the height within one report, or four fifths within two (on
// the X-Arcade, which reports every 30 ms; 35 and 65 ms on faster ones). A
// spring takes the same short time from any height, so the fall shows in one
// report or two however far the plunger was pulled. A hand shares the fall
// out over three reports or more.
// Until 1.13.13 the test was most of the height within 80 ms, which a hand
// manages on any short pull. In the December 12 recordings every fall that
// test launched and this one does not is a run of even steps: 9 of 28 in one
// session, launched at up to 40%, and one hand coming in from 87% at 70%.
// A plunger that is let go seldom reports rest first. It bounces: 100, 67, 4,
// 50, 0 is a typical run of reports. So the fall is judged at the first report
// well below where it started, and until the launch is over the travel sent
// stays at rest. A bounce sent to VPX would pull the plunger on screen back
// before it reached the ball.
#define SPEED_REPORTS 64
#define SPEED_STROKE_MS 50
#define SPEED_LOOK_MS 250
#define SPEED_HOLD_MS 120
#define SPEED_AGAIN_MS 300
#define SPEED_REST .02
#define SPEED_LOW .35
#define SPEED_LEAST .05
#define SPEED_GAP_MS 30
// Share of the height that fell within one report (STEP) or two (PAIR): no
// launch below the first figure, the whole launch from the second. Recorded
// hands reach .39 and .67, recorded releases at least .45 or .83. A hand
// that brings the whole height in within about 90 ms still counts as let go.
#define SPEED_STEP_NONE .42
#define SPEED_STEP_ALL .5
#define SPEED_PAIR_NONE .72
#define SPEED_PAIR_ALL .82
// With guided return strength below 100% (see advanceMotion), the launch for a
// fall between a hand's and a spring's grows gradually. Without this a guided
// plunger pushes the ball at a few percent of a launch, and one brought in a
// few hundredths of a second quicker launches it at a third or more.
// On a cabinet that reports every 10 ms, 30 recorded releases fall at least
// .65 of their height within a report gap and guided hands .30 to .38, so
// there the whole launch is reached at .60, not .50. The launch starts at the
// push VPX gives a guided plunger of that speed, about a quarter of the height
// it came from at 100% strength, and not at nothing.
#define SPEED_STEP_WIDE .60
#define GUIDED_JOIN .25
static int guidedPercent=100;
typedef struct { uint64_t at; double pull; } PullReport;
static PullReport pullReports[SPEED_REPORTS];
static int pullHead,pullCount;
static uint32_t speedDevice;
static int speedAxis,speedValue,speedSent;
static double speedScale,speedDead,speedLimit;
static uint64_t speedUntil;
static double plungerPull(const MotionAxis *m,int raw){
    double pull=raw*m->sign,full=m->sign>0?32767:32768;
    if(pull<=0)return pull/full;
    return fmin(1,pull*(1.0-curvePercent*0.01*(1.0-pull/full))*maxPull*0.01/full);
}
static const PullReport *pullBack(int i){return &pullReports[(pullHead-1-i+2*SPEED_REPORTS)%SPEED_REPORTS];}
// Where the plunger was at a moment. A controller that reports only a change
// had not moved one usual gap before a late report: 100, then 57 two gaps
// later, was still 100 halfway.
static double pullAt(const MotionAxis *m,uint64_t when){
    for(int i=0;i<pullCount;i++){
        const PullReport *r=pullBack(i);
        if(r->at>when)continue;
        if(!i)return r->pull;
        const PullReport *next=pullBack(i-1);
        double gap=(next->at-r->at)/1e6,usual=fmax(m->reportMs,SPEED_GAP_MS);
        double held=gap<=1.5*usual?0:gap-usual,into=(when-r->at)/1e6-held;
        return into<=0?r->pull:r->pull+(next->pull-r->pull)*into/(gap-held);
    }
    return 0;
}
// Highest pull since a moment, counting where the plunger was at that moment.
static double pullSince(const MotionAxis *m,uint64_t when){
    double top=fmax(0,pullAt(m,when));
    for(int i=0;i<pullCount && pullBack(i)->at>when;i++)top=fmax(top,pullBack(i)->pull);
    return top;
}
static double speedShare(double fell,double none,double all){return fmin(1,fmax(0,(fell-none)/(all-none)));}
static bool plungerLetGo(MotionAxis *m,int raw,uint64_t now){
    double pull=plungerPull(m,raw),before=pullCount?pullBack(0)->pull:0;
    pullReports[pullHead]=(PullReport){now,pull};
    pullHead=(pullHead+1)%SPEED_REPORTS;
    if(pullCount<SPEED_REPORTS)pullCount++;
    bool launching=now<speedUntil;
    if(!speedDevice || pull>=before || (!launching && now<speedUntil+(SPEED_AGAIN_MS-SPEED_HOLD_MS)*1000000ULL))return false;
    uint64_t stroke=(uint64_t)((SPEED_STROKE_MS+m->reportMs)*1e6),look=SPEED_LOOK_MS*1000000ULL;
    double top=pullSince(m,now>stroke?now-stroke:0),from=fmax(top,pullSince(m,now>look?now-look:0));
    double low=fmax(0,pull),fell=top-low;
    if(fell<SPEED_LEAST || low>fmax(SPEED_REST,SPEED_LOW*from))return false;
    // The steepest report of the last quarter second, and this report with
    // the one before it.
    double usual=fmax(m->reportMs,SPEED_GAP_MS),step=0;
    uint64_t one=(uint64_t)((usual+5)*1e6),two=(uint64_t)((2*usual+5)*1e6);
    for(int i=0;i<pullCount && pullBack(i)->at+look>=now;i++){
        const PullReport *r=pullBack(i);
        step=fmax(step,pullAt(m,r->at>one?r->at-one:0)-r->pull);
    }
    double pair=pullAt(m,now>two?now-two:0)-low;
    bool gradual=guidedPercent<100;
    double stepAll=gradual && m->reportMs>0 && m->reportMs<=20?SPEED_STEP_WIDE:SPEED_STEP_ALL;
    double share=fmax(speedShare(step/from,SPEED_STEP_NONE,stepAll),speedShare(pair/from,SPEED_PAIR_NONE,SPEED_PAIR_ALL));
    if(share<=0)return false;
    if(gradual){
        double join=GUIDED_JOIN*guidedPercent*.01;
        share=join+(1-join)*share;
    }
    fell=top;
    // VPX's launch speed for a pull, in strokes a second, as the axis value
    // its dead zone, limit and scale turn back into that speed.
    double axis=fmin(speedLimit,100/13.0*fell*share/fabs(speedScale));
    axis=speedDead+(1-speedDead)*axis;
    int value=(int)lround(fmax(-32768,fmin(32767,(speedScale<0?32768:-32768)*axis)));
    // The first low report can come in the middle of the fall and show only
    // part of it. The next one may raise the launch. It never restarts it.
    if(launching){
        if(abs(value)>abs(speedValue))speedValue=value;
        return true;
    }
    speedValue=value;
    speedUntil=now+SPEED_HOLD_MS*1000000ULL;
    return true;
}
static void plungerReport(MotionAxis *m,int raw,uint64_t now){
    // Rest for as long as the launch lasts, whatever the plunger bounces to.
    if((plungerLetGo(m,raw,now) || now<speedUntil) && raw*m->sign>0){
        m->rampFrom=m->rampTo=0;
        m->rampAt=m->reported=now;
        return;
    }
    m->rampFrom=plungerFeed(m,now);
    double gap=(now-m->reported)/1e6;
    // After a pause the gap says nothing about the report rate.
    if(gap>=1 && gap<=FEED_GAP_MS)m->reportMs=m->reportMs?m->reportMs+.25*(gap-m->reportMs):gap;
    // The usual gap, not this one: reports reach the filter a frame apart
    // or two, and a line drawn to each gap would speed up and slow down.
    m->rampMs=m->reportMs;
    m->rampTo=raw;
    m->rampAt=now;
    m->reported=now;
}

// Flipper mash guard, X-Arcade Sensor mode only.
// Some tables ask the player to hammer both flippers for several seconds. That
// rocks the cabinet at about the rate its tilt sensor swings, the swings keep
// their height, and the ring filter takes them for a deliberate shake and
// passes them whole: the game tilts. The buttons tell the two apart. Three
// presses of each flipper within three quarters of a second start the guard,
// and it lasts while each flipper keeps being pressed at least that often,
// then a quarter second more. While it is on, the nudge rings are muted
// (NudgeRing.h). Ordinary play, however quick, seldom presses both flippers
// three times each that fast, and a nudge during a mash is not felt.
#define MASH_WINDOW_NS 750000000ULL
#define MASH_TAIL_NS 250000000ULL
typedef struct { uint32_t device; int button,side; } MashButton;
static MashButton mashButtons[8];
static int mashButtonCount,mashSeen[2],mashPresses,mashLogged;
static uint64_t mashTimes[2][3],mashUntil,mashFrom;
static double mashPeak[2];
static bool mashOn;
static void mashPress(int side,uint64_t now){
    mashTimes[side][2]=mashTimes[side][1];mashTimes[side][1]=mashTimes[side][0];mashTimes[side][0]=now;
    if(mashSeen[side]<3)mashSeen[side]++;
    if(mashOn)mashPresses++;
}
// Both flippers have at least count presses within the window.
static bool mashRecent(int count,uint64_t now){
    for(int side=0;side<2;side++){
        uint64_t at=mashTimes[side][count-1];
        if(mashSeen[side]<count || (now>at && now-at>MASH_WINDOW_NS))return false;
    }
    return true;
}
static bool mashing(uint64_t now){
    if(!mashButtonCount)return false;
    if(!mashOn && mashRecent(3,now)){
        mashOn=true;mashFrom=now;mashUntil=now+MASH_TAIL_NS;mashPresses=6;mashPeak[0]=mashPeak[1]=0;
    }
    if(mashOn){
        if(mashRecent(2,now))mashUntil=now+MASH_TAIL_NS;
        else if(now>=mashUntil){
            mashOn=false;
            // The first few, for tuning from a play session's log.
            if(mashLogged<20){
                char line[200];
                mashLogged++;
                snprintf(line,sizeof line,"Flipper mash guard held nudge for %.1f s: %d presses, sensor reached %.0f%% side to side and %.0f%% front to back.",
                    (now-mashFrom)/1e9,mashPresses,100*mashPeak[0],100*mashPeak[1]);
                report(line);
            }
        }
    }
    return mashOn;
}
static uint32_t motionDevice(const wchar_t *wanted);
// Joystick buttons mapped to the flippers. Each mapping is "device;button",
// several are separated by | and a combination holds &.
static void bindMash(const wchar_t *ini){
    static const wchar_t *keys[2]={L"Mapping.LeftFlipper",L"Mapping.RightFlipper"};
    bool sides[2]={false,false};
    mashButtonCount=0;mashOn=false;mashSeen[0]=mashSeen[1]=0;
    for(int side=0;side<2;side++){
        wchar_t mapping[2048],*next=mapping;
        GetPrivateProfileStringW(L"Input",keys[side],L"",mapping,2048,ini);
        while(next && *next){
            wchar_t *item=next,*bar=wcschr(next,L'|'),device[80],extra;
            int button;
            if(bar)*bar=0;
            next=bar?bar+1:NULL;
            while(*item==L' ')item++;
            if(wcschr(item,L'&') || swscanf(item,L"%79l[^;];%d %lc",device,&button,&extra)!=2 || button<0 || button>255 || mashButtonCount>=8)continue;
            uint32_t id=motionDevice(device);
            if(!id)continue;
            mashButtons[mashButtonCount++]=(MashButton){id,button,side};
            sides[side]=true;
        }
    }
    if(!sides[0] || !sides[1])mashButtonCount=0;
    report(mashButtonCount?"Flipper mash guard connected.":"Flipper mash guard off. Both flippers need a controller button.");
}

static NudgeRing *ringAxis(const MotionAxis *m){
    int i=(int)(m-motionAxes);
    return i>=0 && i<2 && ringOn[i]?&rings[i]:NULL;
}
// Guided return strength.
// With the plunger filter on, a plunger guided home sends no launch and VPX
// pushes the ball at the speed its own plunger arrives with. VPX counts that
// speed in plunger travels, so a short plunger turns the same hand into a
// harder push. Below 100%, the travel sent covers its last fifth, where it
// meets the ball, at that share of the hand's speed. Further out it follows
// the hand as before, so it arrives only a little after the hand does. VPX's
// plunger chases the travel sent like a weight on a spring and needs some tens
// of milliseconds to settle to a new speed: a fifth of the travel gives it that.
// Pulling out and a plunger that is let go are not changed.
// settings/guided-return.txt holds the percentage, 10 to 100.
#define GUIDED_SMOOTH_MS 25
#define GUIDED_LEAST (32768.0/1500)
#define GUIDED_ZONE (.2*32768)
static double guidedSpeed;
static bool guidedOn(uint64_t now){return guidedPercent<100 && speedDevice && now>=speedUntil;}
// Plunger guard, X-Arcade on its VPX firmware.
// Letting the rod go jolts the cabinet, and the tilt sensor inside reads it as a hard shove: a full
// release recorded on 31 Dec 2026 sent front/back to 62% of full scale and kept it above 3% for
// 470 ms, so a game began with the tilt bob already swinging. The conventional firmware stopped
// reporting nudges while the rod was out. This does the same here: no nudge while the plunger is
// pulled, and for a short while after it comes in.
// 0.4 s: in that recording the jolt was under 10% of full scale 345 ms after the rod came in.
#define PLUNGER_GUARD_NS 400000000ULL
#define PLUNGER_GUARD_PULL .08
static bool plungerGuard;
static uint64_t plungerGuardUntil;
static bool plungerQuiet(uint64_t now){return plungerGuard && now<plungerGuardUntil;}
static void advanceMotion(MotionAxis *m,uint64_t now){
    double elapsed=now>m->last?(now-m->last)/1e6:0;
    m->last=now;
    NudgeRing *ring=ringAxis(m);
    if(ring){
        ring->mute=mashing(now) || plungerQuiet(now);
        nudgeRingAdvance(ring,elapsed,m->dead/32768.0);
        m->output=ring->out*32768;
        return;
    }
    if(m->sign){
        double drop=releaseMs?32768.0*elapsed/releaseMs:65536;
        if(guidedOn(now) && m->output>m->target){
            // Down to the last fifth at the usual rate, the rest at the hand's share.
            // Two samples at the same moment change nothing.
            double rate=elapsed>0?drop/elapsed:0,left=elapsed,open=fmax(GUIDED_ZONE,m->target);
            if(elapsed>0 && m->output>open){
                double fall=fmin(m->output-open,drop);
                m->output-=fall;left-=fall/rate;
            }
            if(m->output>m->target && left>0)
                m->output=fmax(m->target,m->output-fmin(rate,fmax(guidedSpeed*guidedPercent*.01,GUIDED_LEAST))*left);
        }else m->output=fmax(m->target,m->output-drop);
    }else{
        double range=32768-m->dead;
        m->output=range*DockAlignNudge(&m->nudge,m->target/range,elapsed,smoothMs,suppression,recoveryMs);
    }
    if(m->sign && fabs(m->output-m->target)<0.5)m->output=m->target;
}
static int motionValue(MotionAxis *m){
    double value=m->output*(m->sign?1:nudgeGain*.01);
    // The ring filter works on full travel. VPX applies its own dead zone,
    // unless the filter already did: then the value goes just outside VPX's
    // dead zone, so VPX's rescale gives back exactly what the filter made.
    NudgeRing *ring=ringAxis(m);
    if(ring){
        if(nudgeRingOwnsDead(ring) && fabs(value)>=0.5)value=value*(32768-m->dead)/32768+copysign(m->dead,value);
        return (int)lround(fmin(32767,fmax(-32768,value)));
    }
    if(m->sign)value*=m->sign;
    else if(fabs(value)>=0.5)value+=copysign(m->dead,value);
    return (int)lround(fmin(32767,fmax(-32768,value)));
}
static int sampleMotion(MotionAxis *m,int raw,uint64_t now){
    if(m->sign){
        double elapsed=now>m->last?(now-m->last)/1e6:0,before=m->target;
        advanceMotion(m,now);
        double pull=raw*m->sign;
        double full=m->sign>0?32767:32768;
        if(plungerGuard && pull>PLUNGER_GUARD_PULL*full)plungerGuardUntil=now+PLUNGER_GUARD_NS;
        m->target=pull>0?pull*(1.0-curvePercent*0.01*(1.0-pull/full)):pull;
        if(m->target>0)m->target=fmin(full,m->target*maxPull*0.01);
        bool guided=guidedOn(now);
        if((!releaseMs && !guided) || m->target>=m->output){m->output=m->target;guidedSpeed=0;}
        else if(guided){
            if(!releaseMs && m->output>GUIDED_ZONE)m->output=fmax(m->target,GUIDED_ZONE);
            // The hand's speed inward, held while it stands still or has arrived.
            if(elapsed>0 && before>m->target)
                guidedSpeed+=((before-m->target)/elapsed-guidedSpeed)*(1-exp(-elapsed/GUIDED_SMOOTH_MS));
        }
    }else if(ringAxis(m)){
        advanceMotion(m,now);
        ringAxis(m)->in=plungerQuiet(now)?0:raw/32768.0;
        if(mashOn)mashPeak[m-motionAxes]=fmax(mashPeak[m-motionAxes],abs(raw)/32768.0);
    }else{
        m->target=plungerQuiet(now)?0:copysign(fmax(0,abs(raw)-m->dead),raw);
        advanceMotion(m,now);
    }
    return motionValue(m);
}

// A frame supplies the decay samples even when the physical axis stops reporting.
// Mark these events so the SDL filter never feeds its own output back as input.
#define MOTION_TAIL 0x44414c54u
static bool filterMotion(void *unused,MotionEvent *event){
    bool tail=event->a.type==0x600 && event->a.reserved==MOTION_TAIL;
    if(tail)event->a.reserved=0;
    if(previousFilter && !previousFilter(previousData,event))return false;
    // A joystick button going down: device and button sit where an axis event has device and axis.
    if(event->a.type==0x603 && mashButtonCount){
        AcquireSRWLockExclusive(&motionLock);
        for(int i=0;i<mashButtonCount;i++)
            if(event->a.device==mashButtons[i].device && event->a.axis==mashButtons[i].button){mashPress(mashButtons[i].side,ticksNS());break;}
        ReleaseSRWLockExclusive(&motionLock);
    }
    if(event->a.type!=0x600)return true;
    bool keep=true;
    AcquireSRWLockExclusive(&motionLock);
    for(int i=0;i<3;i++){
        MotionAxis *m=&motionAxes[i];
        if(!m->device || event->a.device!=m->device || event->a.axis!=m->axis)continue;
        // Re-evaluate under the lock in case hardware moved while the frame queued a tail.
        int value;
        if(m->sign && speedDevice && !tail){
            // A report only steers the feed. The frame sends the travel.
            uint64_t now=ticksNS();
            int raw=event->a.value;
            plungerReport(m,raw,now);
            double fed=plungerFeed(m,now);
            value=sampleMotion(m,(int)lround(fed),now);
        }else value=tail?motionValue(m):sampleMotion(m,event->a.value,ticksNS());
        keep=value!=m->sent;
        event->a.value=(int16_t)value;
        m->sent=value;
        break;
    }
    ReleaseSRWLockExclusive(&motionLock);
    return keep;
}
static void tickMotion(void){
    if(!filtering)return;
    for(int i=0;i<3;i++){
        MotionEvent event={0};
        AcquireSRWLockExclusive(&motionLock);
        MotionAxis *m=&motionAxes[i];
        if(m->device){
            uint64_t now=ticksNS();
            if(m->sign && speedDevice){
                sampleMotion(m,(int)lround(plungerFeed(m,now)),now);
            }else advanceMotion(m,now);
            if(motionValue(m)!=m->sent){
                event.a.type=0x600;
                event.a.reserved=MOTION_TAIL;
                event.a.device=m->device;
                event.a.axis=(uint8_t)m->axis;
                event.a.time=m->last;
            }
        }
        ReleaseSRWLockExclusive(&motionLock);
        if(event.a.type)pushEvent(&event);
    }
    if(speedDevice){
        MotionEvent event={0};
        AcquireSRWLockExclusive(&motionLock);
        uint64_t now=ticksNS();
        int want=now<speedUntil?speedValue:0;
        if(want!=speedSent){
            speedSent=want;
            event.a.type=0x600;
            event.a.reserved=MOTION_TAIL;
            event.a.device=speedDevice;
            event.a.axis=(uint8_t)speedAxis;
            event.a.value=(int16_t)want;
            event.a.time=now;
        }
        ReleaseSRWLockExclusive(&motionLock);
        if(event.a.type)pushEvent(&event);
    }
}
static uint32_t motionDevice(const wchar_t *wanted){
    int count=0,index=0;
    uint32_t result=0,*ids=joysticks(&count);
    for(int i=0;ids && i<count;i++){
        MotionGuid guid=joystickGuid(ids[i]);
        wchar_t name[80]=L"SDLJoy_";
        for(int j=0;j<16;j++)swprintf(name+7+j*2,3,L"%02x",guid.bytes[j]);
        if(_wcsnicmp(name,wanted,39))continue;
        swprintf(name+39,41,L"_%d",++index);
        if(!_wcsicmp(name,wanted)){result=ids[i];break;}
    }
    freeSDL(ids);
    return result;
}
static void bindMotion(const wchar_t *ini,const wchar_t *key,int index){
    wchar_t mapping[512],device[80],kind;
    int axis;
    double dead,scale;
    GetPrivateProfileStringW(L"Input",key,L"",mapping,512,ini);
    if(swscanf(mapping,L"%79l[^;];%d;%lc;%lf;%lf",device,&axis,&kind,&dead,&scale)!=5 ||
       axis<512 || axis>767 || !(dead>=0 && dead<1) || kind!=(index==2?L'P':L'A'))return;
    MotionAxis *m=&motionAxes[index];
    m->device=motionDevice(device);
    m->axis=axis-512;
    m->dead=(int)lround(dead*32768);
    m->sign=index==2?(scale<0?-1:1):0;
    m->last=ticksNS();
    for(int j=0;j<index;j++)
        if(m->device==motionAxes[j].device && m->axis==motionAxes[j].axis)m->device=0;
}
// The speed axis VPX reads for the plunger, when one is mapped.
static void bindSpeed(const wchar_t *ini){
    wchar_t mapping[512],device[80],kind;
    int axis;
    double dead,scale,limit;
    speedDevice=0;
    speedSent=speedValue=0;
    speedUntil=0;
    pullHead=pullCount=0;
    GetPrivateProfileStringW(L"Input",L"Mapping.Plunger0.Velocity",L"",mapping,512,ini);
    if(!motionAxes[2].device || swscanf(mapping,L"%79l[^;];%d;%lc;%lf;%lf;%lf",device,&axis,&kind,&dead,&scale,&limit)!=6 ||
       axis<512 || axis>767 || kind!=L'V' || !(dead>=0 && dead<1) || !scale || !(limit>0)){
        report("Plunger speed axis not usable. VPX's own release rule applies.");return;
    }
    uint32_t id=motionDevice(device);
    for(int j=0;j<3;j++)
        if(id==motionAxes[j].device && axis-512==motionAxes[j].axis)id=0;
    if(!id){report("Plunger speed axis missing or shared with another filter. VPX's own release rule applies.");return;}
    speedAxis=axis-512;
    speedScale=scale;
    speedDead=dead;
    speedLimit=fmin(1,limit);
    speedDevice=id;
    report("Plunger speed axis connected.");
}
static void stopMotion(void){
    if(!filtering)return;
    EventFilter current=NULL;
    void *data=NULL;
    if(getFilter(&current,&data) && current==filterMotion)setFilter(previousFilter,previousData);
    filtering=false;
}
static void startMotion(void){
    wchar_t file[32768],ini[32768];
    siblingPath(file,profilePath,L"input-filters.txt");
    FILE *settings=_wfopen(file,L"r");
    smoothMs=releaseMs=curvePercent=suppression=0;
    maxPull=nudgeGain=100;
    recoveryMs=0;
    if(settings){
        int fields=fscanf(settings,"%d%d%d%d%d%d",&smoothMs,&releaseMs,&curvePercent,&maxPull,&suppression,&recoveryMs);
        fclose(settings);
        if(fields!=4 && fields!=6)return;
    }
    if(tableFile(file,L".pull") && (settings=_wfopen(file,L"r"))){
        int fields=fscanf(settings,"%d%d%d",&maxPull,&curvePercent,&releaseMs);
        fclose(settings);
        if(fields!=3)return;
        report("Using table plunger settings.");
    }
    if(tableFile(file,L".nudge") && (settings=_wfopen(file,L"r"))){
        int fields=fscanf(settings,"%d%d%d%d",&nudgeGain,&smoothMs,&suppression,&recoveryMs);
        fclose(settings);
        if(fields!=4)return;
        report("Using table nudge settings.");
    }
    // settings/plunger-speed.txt holds "on" while DockAlign drives the speed
    // axis mapped for the plunger. Without it a mapped speed axis belongs to
    // the plunger's own hardware and is left alone.
    bool softPlunger=false;
    siblingPath(file,profilePath,L"plunger-speed.txt");
    if((settings=_wfopen(file,L"r"))){
        char word[4]="";
        softPlunger=fscanf(settings,"%3s",word)==1 && !strcmp(word,"on");
        fclose(settings);
    }
    guidedPercent=100;guidedSpeed=0;
    siblingPath(file,profilePath,L"guided-return.txt");
    if((settings=_wfopen(file,L"r"))){
        if(fscanf(settings,"%d",&guidedPercent)!=1 || guidedPercent<10 || guidedPercent>100)guidedPercent=100;
        fclose(settings);
    }
    int settle=-1;
    siblingPath(file,profilePath,L"x-arcade-nudge.txt");
    if((settings=_wfopen(file,L"r"))){
        if(fscanf(settings,"%d",&settle)!=1 || settle<0 || settle>100)settle=-1;
        fclose(settings);
    }
    if(suppression<0 || suppression>100 || recoveryMs<0 || recoveryMs>1000 ||
       maxPull<1 || maxPull>200 || nudgeGain<0 || nudgeGain>200 || smoothMs<0 || smoothMs>100 ||
       releaseMs<0 || releaseMs>500 || curvePercent<0 || curvePercent>100 ||
       false)return;
    // With no filter chosen, only the plunger guard (below) has work to do.
    bool anyFilter=settle>=0||smoothMs||(suppression && recoveryMs)||releaseMs||curvePercent||maxPull!=100||nudgeGain!=100||softPlunger;
    if(!recoveryMs)suppression=0;
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_INPUT_INI",ini,32768);
    if(n>=32768)return;
    if(!n){
        if(FAILED(SHGetFolderPathW(NULL,CSIDL_APPDATA,NULL,0,ini)))return;
        wcscat(ini,L"\\VPinballX\\10.8\\VPinballX.ini");
    }
    HMODULE lib=GetModuleHandleW(L"SDL364.dll");
#define SDL_FN(target,name) if(!(target=(void*)GetProcAddress(lib,name))) {report("Input filters unavailable: missing " name);return;}
    SDL_FN(getFilter,"SDL_GetEventFilter")
    SDL_FN(setFilter,"SDL_SetEventFilter")
    SDL_FN(pushEvent,"SDL_PushEvent")
    SDL_FN(ticksNS,"SDL_GetTicksNS")
    SDL_FN(joysticks,"SDL_GetJoysticks")
    SDL_FN(joystickGuid,"SDL_GetJoystickGUIDForID")
    SDL_FN(freeSDL,"SDL_free")
#undef SDL_FN
    memset(motionAxes,0,sizeof motionAxes);
    if(settle>=0 || smoothMs || suppression || nudgeGain!=100){
        bindMotion(ini,L"Mapping.Nudge0.AccX",0);
        bindMotion(ini,L"Mapping.Nudge0.AccY",1);
    }
    // The speed axis needs the plunger's position even with no plunger filter set.
    bool plungerFilter=releaseMs || curvePercent || maxPull!=100;
    // The plunger guard needs the plunger's position too, and the nudge axes to act on.
    wchar_t rodMap[512],nudgeMap[512];
    GetPrivateProfileStringW(L"Input",L"Mapping.Plunger0.Position",L"",rodMap,512,ini);
    GetPrivateProfileStringW(L"Input",L"Mapping.Nudge0.AccX",L"",nudgeMap,512,ini);
    plungerGuard=wcsstr(rodMap,L"be320000a0200000") && wcsstr(nudgeMap,L"be320000a0200000");
    plungerGuardUntil=0;
    if(!anyFilter && !plungerGuard)return;
    if(plungerGuard && !motionAxes[0].device){
        bindMotion(ini,L"Mapping.Nudge0.AccX",0);
        bindMotion(ini,L"Mapping.Nudge0.AccY",1);
    }
    if(plungerFilter || softPlunger || plungerGuard)bindMotion(ini,L"Mapping.Plunger0.Position",2);
    speedDevice=0;
    if(softPlunger)bindSpeed(ini);
    if(speedDevice && guidedPercent<100){
        char line[96];
        snprintf(line,sizeof line,"Guided return strength %d%%.",guidedPercent);
        report(line);
    }
    if(!plungerFilter && !speedDevice && !plungerGuard)motionAxes[2].device=0;
    if(plungerGuard){
        plungerGuard=motionAxes[2].device && (motionAxes[0].device || motionAxes[1].device);
        report(plungerGuard?"Plunger guard on: no nudge while the plunger is out or for 0.4 s after.":"Plunger guard missing the plunger or nudge axis.");
    }
    if(settle<0 && (smoothMs || suppression || nudgeGain!=100))report(motionAxes[0].device && motionAxes[1].device?
        "Anti-Jiggy connected.":"Anti-Jiggy missing one or both mapped SDL axes.");
    if(plungerFilter)report(motionAxes[2].device?
        "Plunger filter connected.":"Plunger filter missing mapped SDL position axis.");
    if(!(motionAxes[0].device || motionAxes[1].device || motionAxes[2].device)){speedDevice=0;return;}
    previousFilter=NULL;
    previousData=NULL;
    getFilter(&previousFilter,&previousData);
    ringOn[0]=ringOn[1]=false;
    mashButtonCount=0;mashOn=false;
    if(settle>=0){
        for(int i=0;i<2;i++)if(motionAxes[i].device){xArcadeRing(&rings[i],i,settle);ringOn[i]=true;}
        report(ringOn[0] && ringOn[1]?"X-Arcade nudge sensor connected.":"X-Arcade nudge sensor missing one or both mapped SDL axes.");
        if(ringOn[0] || ringOn[1])bindMash(ini);
    }
    setFilter(filterMotion,NULL);
    filtering=true;
}
