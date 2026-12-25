#pragma once
#include <math.h>
#include <stdbool.h>
#include <string.h>

// Nudge filter for X-Arcade Sensor mode, tuned against recorded sensor data
// from an X-Arcade tilt sensor.
//
// The cabinet tilt sensor behaves like a struck spring: after any hit it swings
// at one fixed rate and loses about a tenth of its height per swing. The filter
// swaps that lightly damped response for a well damped one of the same rate, so
// a hit arrives as one push at its own strength and the swings that follow
// cancel. Slow tilt passes unchanged.
//
// A deliberate shake drives the sensor at that same rate, so it would cancel
// too. Swings that keep their height are being driven by the player, not
// ringing down, and while that holds the sensor value passes as it is.
// Keeping height means a swing of at least 60% followed by one between 95%
// and 115% of it, shakeNeed times running. A slap must never qualify: its first
// swings each come out much higher than the one before, and a hard one pins
// the sensor at full travel for up to five swings before it rings down. In
// the recorded play of December 11 the old rule (three swings, growth and
// pinned swings counted) took 36 bursts of slaps for a shake and every tilt
// came from those. This rule passes the two real shakes in that recording.
//
// A passed shake is scaled by shakeGain. The sensor pins at full travel in
// any firm shake, and full travel back and forth at the sensor's rate swings
// VPX's plumb bob past 4 degrees within a second, so at full strength every
// jiggle tilted whatever the tilt angle. Motion.h sets the gain.
// The shake also comes in gradually, over shakeInMs. Switching from the
// filtered push to the raw sensor in mid swing is a jolt, and the jolt swung
// the plumb bob further than the shake itself. It goes out over 25 ms as before.
//
// After a strong hit the sensor rests a little off center for about a second.
// Left alone, that drifts across the game's dead zone as a string of small
// pushes. So once a strong push ends, hold the output at rest until the
// filtered signal has stayed calm, unless another strong hit arrives.
//
// Forward/back does not ring as cleanly, so that axis sets lockMs: after a
// strong push nothing else passes for that long, a much larger opposite push
// replaces a small first blip as the real one, and shakes get no pass-through.
//
// Cabinet return. VPX's Intent Sensor mode turns each push into a fixed 25 ms
// pulse and lets a simulated 113 kg cabinet on a spring answer it; the ball
// follows that cabinet. Its damping is so light that the cabinet rocks for
// over a second. With cabinetDamping set, the same pulse and the same spring
// run here, so the push still comes back like a real machine, and the damping
// decides how soon it settles (0.04 is VPX's side value). This needs VPX's
// direct Cabinet Sensor mode. The return is only about a third as high as the
// push, so VPX's dead zone must not cut it: the dead zone is applied to the
// sensor here, with the same rescale VPX uses, and the caller sends the
// result placed just outside VPX's dead zone so VPX recovers it unchanged.
// ownDead overrides the dead zone size; zero means VPX's own setting.
//
// Mute. While the caller sets mute, nothing new reaches the game: no push, no
// shake pass-through. A push already under way finishes and the simulated
// cabinet comes to rest by itself. The filter keeps following the sensor, so
// there is no jump when the mute ends. Motion.h sets it while both flippers
// are being hammered.
//
// Runs in fixed 1 ms steps. Values are full axis travel, -1 to 1.
typedef struct {
    double c[5],x1,x2,y1,y2,smooth,in,out,peak,previous,mix,carry;
    double gain,smoothMs,reboundMs,hit,lockMs,leadPeak,shakeGain,shakeInMs;
    int shakeNeed;
    double ownDead,cabinetDamping,cabinetRate,cabinetSpeed,cabinetOffset,pulseHeight;
    int pulseMs,pulseSign,pulseWas;
    bool pulse;
    int sign,score,decays,quietMs,lead,sinceOutMs,sinceLeadMs,heldMs,calmMs;
    bool driven,strong,held,mute;
} NudgeRing;

static void nudgeRingSetup(NudgeRing *r,double hz,double damping,double gain,double smoothMs,double reboundMs,double hit,double lockMs,
    double ownDead,double cabinetDamping,double cabinetHz){
    memset(r,0,sizeof *r);
    const double pi=3.14159265358979323846,newDamping=.7;
    double w=2*pi*hz,k=w/tan(w/2000.0);
    double a0=k*k+2*newDamping*w*k+w*w;
    r->c[0]=(k*k+2*damping*w*k+w*w)/a0;
    r->c[1]=(2*w*w-2*k*k)/a0;
    r->c[2]=(k*k-2*damping*w*k+w*w)/a0;
    r->c[3]=(2*w*w-2*k*k)/a0;
    r->c[4]=(k*k-2*newDamping*w*k+w*w)/a0;
    r->gain=gain;r->smoothMs=smoothMs;r->reboundMs=reboundMs;r->hit=hit;r->lockMs=lockMs;
    r->ownDead=ownDead;r->cabinetDamping=cabinetDamping;r->cabinetRate=2*pi*cabinetHz;
    r->sinceOutMs=r->sinceLeadMs=1000;
    r->shakeGain=1;r->shakeInMs=25;r->shakeNeed=6;
}

static double nudgeRingDead(double v,double dead){
    double size=fabs(v)>1?1:fabs(v);
    return size>dead?copysign((size-dead)/(1-dead),v):0;
}

static bool nudgeRingOwnsDead(const NudgeRing *r){return r->ownDead>0 || r->cabinetDamping>0;}

static void nudgeRingStep(NudgeRing *r,double dead){
    double v=r->in;
    bool own=r->ownDead>0 || r->cabinetDamping>0;
    if(r->ownDead>0)dead=r->ownDead;
    double o=r->c[0]*v+r->c[1]*r->x1+r->c[2]*r->x2-r->c[3]*r->y1-r->c[4]*r->y2;
    r->x2=r->x1;r->x1=v;r->y2=r->y1;r->y1=o;
    r->smooth+=(o-r->smooth)*(r->smoothMs>0?-expm1(-1.0/r->smoothMs):1);
    int sign=v>dead?1:v<-dead?-1:0;
    if(sign!=r->sign){
        if(r->sign){ // A sensor swing just ended. Was it held up, or fading?
            if(r->previous>0){
                if(r->previous>=.6 && r->peak>=.95*r->previous && r->peak<=1.15*r->previous){r->score++;r->decays=0;}
                else{
                    if(r->peak<.9*r->previous)r->decays++;
                    if(r->score)r->score--;
                }
                if(r->decays>=2){r->driven=false;r->score=0;}
                else if(r->lockMs<=0 && r->score>=r->shakeNeed && r->peak>=.6)r->driven=true;
            }
            r->previous=r->peak;
        }
        r->sign=sign;r->peak=0;
    }
    if(sign){if(fabs(v)>r->peak)r->peak=fabs(v);r->quietMs=0;}
    else if(++r->quietMs>250){r->previous=0;r->score=r->decays=0;r->driven=false;}
    r->mix+=((r->driven?1.0:0.0)-r->mix)/(r->driven?r->shakeInMs:25);
    double w=r->smooth*r->gain;
    int out=w>dead?1:w<-dead?-1:0;
    if(out){
        if(r->sinceOutMs>300){r->lead=out;r->sinceLeadMs=0;r->leadPeak=0;} // First push after quiet sets the direction.
        else if(r->lockMs>0 && out!=r->lead && fabs(w)>1.5*r->leadPeak){r->lead=out;r->sinceLeadMs=0;r->leadPeak=0;}
        if(out==r->lead && fabs(w)>r->leadPeak)r->leadPeak=fabs(w);
        r->sinceOutMs=0;
    }else if(r->sinceOutMs<100000)r->sinceOutMs++;
    if(r->sinceLeadMs<100000)r->sinceLeadMs++;
    // The box itself rebounds once after a hit. Fade that opposite push back in.
    if(r->reboundMs>0 && out && out!=r->lead && r->sinceLeadMs<r->reboundMs)w*=r->sinceLeadMs/r->reboundMs;
    if(r->hit>0){
        double size=fabs(w);
        if(r->held){
            if(size>=.7 && r->heldMs>=r->lockMs){r->held=false;r->strong=true;} // A new strong hit ends the hold.
            else{
                r->calmMs=size<dead?r->calmMs+1:0;
                if(r->calmMs>=400 || ++r->heldMs>=1500)r->held=false;
                else w=0;
            }
        }else if(r->strong){
            if(size<dead){r->strong=false;r->held=true;r->heldMs=r->calmMs=0;w=0;}
        }else if(size>=r->hit)r->strong=true;
    }
    if(r->mute){w=0;r->mix=0;r->driven=false;r->score=0;}
    if(own){
        v=nudgeRingDead(v,dead);
        w=nudgeRingDead(w,dead);
        if(r->cabinetDamping>0){
            // One standard pulse per push, as high as the push turns out to be.
            int now=w>0?1:w<0?-1:0;
            if(!r->pulse && now && !r->pulseWas){r->pulse=true;r->pulseMs=0;r->pulseSign=now;r->pulseHeight=0;}
            r->pulseWas=now;
            double force=0;
            if(r->pulse){
                if(now==r->pulseSign && fabs(w)>r->pulseHeight)r->pulseHeight=fabs(w);
                force=r->pulseSign*r->pulseHeight*.5*(1-cos(2*3.14159265358979323846*r->pulseMs/25.0));
                if(++r->pulseMs>25)r->pulse=false;
            }
            double rate=r->cabinetRate;
            double a=force-2*r->cabinetDamping*rate*r->cabinetSpeed-rate*rate*r->cabinetOffset;
            r->cabinetSpeed+=a*.001;
            r->cabinetOffset+=r->cabinetSpeed*.001;
            if(!r->pulse && fabs(a)<.004 && fabs(r->cabinetSpeed)*rate<.004){r->cabinetSpeed=r->cabinetOffset=0;a=0;}
            w=a;
        }
    }
    w+=r->mix*(v*r->shakeGain-w);
    r->out=w>1?1:w<-1?-1:w;
}

// Hold the last sensor value across elapsedMs, then the caller stores the new one.
static void nudgeRingAdvance(NudgeRing *r,double elapsedMs,double dead){
    r->carry+=elapsedMs;
    int steps=r->carry>250?250:(int)r->carry;
    r->carry=r->carry>250?0:r->carry-steps;
    while(steps-->0)nudgeRingStep(r,dead);
}
