#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mmsystem.h>
#include <assert.h>

static unsigned waveCalls, systemCalls, lastSystemCue;
static ULONGLONG now=1000;
static BOOL fakeWave(LPCWSTR file, HMODULE module, DWORD flags) {
    assert(flags&SND_ASYNC);
    waveCalls++;
    return TRUE;
}
static BOOL fakeBeep(UINT type) {
    systemCalls++;
    lastSystemCue=type;
    return TRUE;
}
static ULONGLONG fakeClock(void) { return now; }
#define PlaySoundW fakeWave
#define MessageBeep fakeBeep
#define GetTickCount64 fakeClock
#define DOCKALIGN_NO_CABINET_XR
#include "align.c"

static void settings(const char *line) {
    FILE *file=_wfopen(soundSettings,L"w");
    assert(file);
    fputs(line,file);
    fclose(file);
}

int wmain(int argc, wchar_t **argv) {
    assert(argc==2 && wcslen(argv[1])<32768);
    wcscpy(soundSettings,argv[1]); tracking=true;
    playStartCue();
    assert(waveCalls==1 && systemCalls==0 && lockCue==CUE_CHIME);
    playLockCue();
    assert(waveCalls==1 && systemCalls==0);
    now+=249;
    playPendingCue();
    assert(waveCalls==1 && systemCalls==0);
    now++;
    playPendingCue();
    playPendingCue();
    assert(waveCalls==2 && systemCalls==0);
    settings("off information");
    playStartCue();
    playLockCue();
    assert(systemCalls==1 && lastSystemCue==MB_ICONASTERISK);

    settings("off warning");
    playStartCue();
    playLockCue();
    assert(waveCalls==2 && systemCalls==2 && lastSystemCue==MB_ICONEXCLAMATION);

    settings("chime off");
    playStartCue();
    playLockCue();
    now+=500;
    playPendingCue();
    assert(waveCalls==3 && systemCalls==2);
    settings("tap chime");
    playStartCue();
    assert(missingCue==CUE_VOICE && timeoutCue==CUE_VOICE);
    assert(waveCalls==4);
    alert(missingCue,2);
    assert(waveCalls==5);
    now+=5000;
    settings("off off");
    playStartCue();
    assert(missingCue==CUE_OFF && timeoutCue==CUE_OFF);
    settings("tap chime warning off");
    playStartCue();
    assert(missingCue==CUE_WARNING && timeoutCue==CUE_OFF);
    puts("PASS tracking reminder, legacy mute and independent choices.");
    puts("PASS start and lock cues, immediate-lock spacing, reloaded choices and mute.");
    return 0;
}
