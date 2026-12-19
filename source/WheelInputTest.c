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
    // R8: a tap acts on release, a hold acts once at the hold time and never as a tap.
    assert(!favoriteAction(true,true,true,1000));                  // already held on entry
    assert(!favoriteAction(true,true,true,5000) && !favoriteAction(false,true,true,5010));
    assert(!favoriteAction(true,false,true,6000) && !favoriteAction(true,true,true,6599));
    assert(favoriteAction(false,true,true,6600)==1);               // released just in time
    assert(!favoriteAction(false,false,true,6700));
    assert(!favoriteAction(true,false,true,7000) && favoriteAction(true,true,true,7600)==2);
    assert(!favoriteAction(true,true,true,9000) && !favoriteAction(false,true,true,9100));
    assert(!favoriteAction(true,false,false,9200) && !favoriteAction(true,true,false,9900) && !favoriteAction(false,true,false,9950));
    assert(!favoriteAction(true,false,true,10000));
    resetWheelInput();
    assert(!favoriteAction(false,true,true,10100));                // a reset forgets the press
    puts("PASS R8 tap, hold, held on entry, shortcut off and reset");
    static const struct {const char *before,*after;int now;} docs[]={
        {"","{\n  \"User\": {\n    \"Favorite\": true\n  }\n}\n",1},
        {" \r\n","{\n  \"User\": {\n    \"Favorite\": true\n  }\n}\n",1},
        {"{}","{\n  \"User\": {\n    \"Favorite\": true\n  }\n}",1},
        {"{\"Info\":{\"Title\":\"A \\\"b\\\" {\"}}","{\n  \"User\": {\n    \"Favorite\": true\n  },\"Info\":{\"Title\":\"A \\\"b\\\" {\"}}",1},
        {"{\n  \"User\": {}\n}","{\n  \"User\": {\n    \"Favorite\": true\n  }\n}",1},
        {"{\"User\":{\"Rating\":7,\"Tags\":[\"a\",\"Favorite\"]}}","{\"User\":{\n    \"Favorite\": true,\"Rating\":7,\"Tags\":[\"a\",\"Favorite\"]}}",1},
        {"{\n  \"Info\": {\"Favorite\": true},\n  \"User\": {\n    \"Rating\": 0,\n    \"Favorite\": false,\n    \"Tags\": []\n  },\n  \"VPX\": {\"RunCount\": 3}\n}",
         "{\n  \"Info\": {\"Favorite\": true},\n  \"User\": {\n    \"Rating\": 0,\n    \"Favorite\": true,\n    \"Tags\": []\n  },\n  \"VPX\": {\"RunCount\": 3}\n}",1},
        {"\xEF\xBB\xBF{\"User\":{\"Favorite\":true}}","\xEF\xBB\xBF{\"User\":{\"Favorite\":false}}",0},
        {"{\"User\":{\"Favorite\":1}}","{\"User\":{\"Favorite\":false}}",0},
        {"{\"User\":{\"Favorite\":\"0\"}}","{\"User\":{\"Favorite\":true}}",1},
        {"{\"User\":{\"Favorite\":null}}","{\"User\":{\"Favorite\":true}}",1},
        {"{\"User\":{\"Favorite\":false,\"Favorite\":true}}","{\"User\":{\"Favorite\":false,\"Favorite\":false}}",0},
        {"[1]",NULL,0},{"{\"User\":3}",NULL,0},{"{\"User\":{\"Favorite\":tru",NULL,0},{"{\"a\":1} x",NULL,0},{"{\"User\":{\"Favorite\":true}",NULL,0}};
    for(size_t i=0;i<sizeof docs/sizeof *docs;i++){
        bool now=false;size_t length=0;
        char *out=flipFavorite(docs[i].before,strlen(docs[i].before),&now,&length);
        if(!docs[i].after){assert(!out);continue;}
        assert(out && length==strlen(docs[i].after) && !memcmp(out,docs[i].after,length) && now==(docs[i].now!=0));
        free(out);
    }
    // On disk: create, flip twice and leave an unreadable file alone.
    wchar_t folder[MAX_PATH],file[MAX_PATH+40];
    assert(GetTempPathW(MAX_PATH,folder));
    swprintf(file,MAX_PATH+40,L"%lsDockAlignFavorite-%lu.info",folder,GetCurrentProcessId());
    DeleteFileW(file);
    bool now=false;char text[128]={0};
    assert(flipFavoriteFile(file,&now) && now && flipFavoriteFile(file,&now) && !now && flipFavoriteFile(file,&now) && now);
    FILE *f=_wfopen(file,L"rb");assert(f);size_t n=fread(text,1,sizeof text-1,f);fclose(f);
    assert(n && !strcmp(text,"{\n  \"User\": {\n    \"Favorite\": true\n  }\n}\n"));
    f=_wfopen(file,L"wb");fputs("not json",f);fclose(f);
    assert(!flipFavoriteFile(file,&now));
    f=_wfopen(file,L"rb");n=fread(text,1,sizeof text-1,f);fclose(f);text[n]=0;
    assert(!strcmp(text,"not json"));
    // The state shown on the model follows the file through each change.
    DeleteFileW(file);
    assert(!favoriteFile(file));
    assert(flipFavoriteFile(file,&now) && now && favoriteFile(file) && favoriteFile(file));
    assert(flipFavoriteFile(file,&now) && !now && !favoriteFile(file));
    f=_wfopen(file,L"wb");fputs("{\"User\":{\"Favorite\":1}} ",f);fclose(f);
    assert(favoriteFile(file));
    f=_wfopen(file,L"wb");fputs("not json at all, longer",f);fclose(f);
    assert(!favoriteFile(file));
    DeleteFileW(file);
    assert(!favoriteFile(file));
    for(int added=0;added<2;added++){
        const unsigned char *wave=favoriteWave(added);
        uint32_t riff,data;int16_t first,last,sample;int top=0;
        memcpy(&riff,wave+4,4);memcpy(&data,wave+40,4);memcpy(&first,wave+44,2);memcpy(&last,wave+44+data-2,2);
        assert(!memcmp(wave,"RIFF",4) && !memcmp(wave+8,"WAVEfmt ",8) && !memcmp(wave+36,"data",4) && riff==36+data && data==2*CUE_SAMPLES);
        for(int i=0;i<CUE_SAMPLES;i++){memcpy(&sample,wave+44+2*i,2);if(abs(sample)>top)top=abs(sample);}
        assert(!first && abs(last)<8 && top>1500 && top<5000 && favoriteWave(added)==wave);
    }
    assert(memcmp(favoriteCue[0],favoriteCue[1],sizeof favoriteCue[0]));
    puts("PASS favorite flag added, flipped and created, other content kept, invalid files refused, state read back, quiet cue for each");
    return 0;
}
