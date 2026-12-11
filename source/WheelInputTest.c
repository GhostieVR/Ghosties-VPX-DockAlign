// Standalone unit checks. No VPX process or installed settings are needed.
#define DOCKALIGN_TEST_ROOM
#include "plugin.c"
#include <assert.h>
// Optional SDL364.dll path exercises the same polling path as the frontend.
static void testPullPorts(const char *path){
    HMODULE lib=LoadLibraryA(path);assert(lib);
    bool (*init)(uint32_t)=(void*)GetProcAddress(lib,"SDL_Init");
    uint32_t (*attach)(void*)=(void*)GetProcAddress(lib,"SDL_AttachVirtualJoystick");
    void *(*openPad)(uint32_t)=(void*)GetProcAddress(lib,"SDL_OpenJoystick");
    bool (*axis)(void*,int,int16_t)=(void*)GetProcAddress(lib,"SDL_SetJoystickVirtualAxis");
    void (*pump)(void)=(void*)GetProcAddress(lib,"SDL_PumpEvents");
    WheelGuid (*guid)(uint32_t)=(void*)GetProcAddress(lib,"SDL_GetJoystickGUIDForID");
    assert(init(0x2200));
    uint8_t desc[136]={136};desc[12]=6;desc[14]=11;
    uint32_t mainId=attach(desc),otherId=attach(desc);
    void *pad=openPad(mainId),*other=openPad(otherId);assert(pad && other);
    WheelGuid g=guid(mainId);char device[80]="SDLJoy_";
    for(int i=0;i<16;i++)sprintf(device+7+2*i,"%02x",g.bytes[i]);
    menuRunning=true;
    for(int port=1;port<=2;port++){
        char config[512],mapping[128];
        sprintf(config,"%s_1|0",device);
        for(int i=0;i<22;i++)strcat(config,"|-");
        sprintf(mapping,"|%s_%d;516;P;0;%d;1",device,port,port==1?1:-1);
        strcat(config,mapping);SetEnvironmentVariableA("DOCKALIGN_PANEL",config);
        void *rod=port==1?pad:other;
        assert(axis(rod,4,port==1?16384:-16384));pump();wheelFrame(0,NULL,NULL);
        assert(lastPull==500);
        assert(axis(rod,4,0));pump();wheelFrame(0,NULL,NULL);assert(!lastPull);
    }
    puts("PASS live SDL main port and reversed separate plunger with unchanged buttons");
}
int main(int argc,char **argv){
    if(argc==2)testPullPorts(argv[1]);
    assert(otherIndex(0,0)==-1 && otherIndex(1,0)==-1 && otherIndex(3,-1)==-1);
    assert(otherIndex(2,0)==1 && otherIndex(2,1)==0);
    unsigned seen=0;
    for(int k=0;k<512;k++){
        int i=otherIndex(11,4);
        assert(i>=0 && i<11 && i!=4);
        seen|=1u<<i;
    }
    assert(seen==(2047u ^ 16u));
    assert(parseSignal("256").code==256 && parseSignal("515;x;-0.5").sign==-1);
    assert(parseSignal("517;o;0.5").sign==1 && parseSignal("-").code<0);
    WheelPull pull=parsePull("SDLJoy_main;516;P;0;1;1");
    assert(pull.axis==4 && pullPosition(&pull,0)==0 && pullPosition(&pull,-32768)==0);
    assert(pullPosition(&pull,16384)==500 && pullPosition(&pull,32767)==1000);
    pull=parsePull("SDLJoy_other;513;P;0.25;-2;0.4");
    assert(pull.axis==1 && !pullPosition(&pull,-8192) && pullPosition(&pull,-32768)==800);
    assert(!parsePull(NULL).device[0] && !parsePull("SDLJoy_a;512;P;1;1;1").device[0]);
    publishPull(500);assert(GetEnvironmentVariableA("DOCKALIGN_PULL",NULL,0));
    resetWheelInput();assert(!GetEnvironmentVariableA("DOCKALIGN_PULL",NULL,0));
    puts("PASS plunger rest, partial, full, reversal, limits, invalid mapping and reset");
    unsigned keys=(1u<<5)|(1u<<18),rest=(1u<<14)|(1u<<17);
    resetWheelInput();
    applyMask(1u<<5,keys);assert(!showGameLabels); // already held on entry
    applyMask(rest,keys);assert(!showGameLabels);
    applyMask(rest|(1u<<5),keys);assert(showGameLabels);
    applyMask(1u<<5,keys);assert(showGameLabels);
    applyMask(0,keys);applyMask(1u<<5,keys);assert(!showGameLabels);
    applyMask(0,0);applyMask(1u<<5,0);assert(!showGameLabels);
    resetWheelInput();
    puts("PASS other visible index, one-table guard, signal decoding, held inputs, L2 toggle and conflicts");
    return 0;
}
