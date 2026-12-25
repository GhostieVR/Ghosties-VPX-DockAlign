#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mmsystem.h>
#include <wincrypt.h>
#include <stdint.h>
#include <stdio.h>
#include <wchar.h>
#include <stdbool.h>
#include <math.h>
#include <strsafe.h>
#include <stdlib.h>
#include <string.h>

#ifndef HOST_HASH
#define HOST_HASH "0FADE422A9F6A0AEEFA743220B3C13CB631BF73826DC8D39BC6A015B0469634D"
#endif
#define ROOM_LAYOUT_7267_HASH "6C80F993D207C48B817F23D52637EA7DC6894AAA9E0715B6D02B2F4C6C3D31A4"
#ifndef STANDALONE_7267_HASH
#define STANDALONE_7267_HASH ROOM_LAYOUT_7267_HASH
#endif
#define N 32768
static wchar_t path[N], home[N], old[N], value[N], profile[N], logFile[N];
// One decision path for the settings window, private launch and automatic plugin.
// 0 incompatible, 1 verified or a known release, 2 undecided, 3 allowed, 4 skipped.
// Any build of a release DockAlign already knows (10.8.1 from 5436, 10.9.0) is
// state 1 whatever its build number. Only another release (10.9.1, 10.10.0) asks.
// ask -1 returns the profile family (108 or 109) instead.
// ask -2 returns 1 when the games list features can run on this executable.
static bool fingerprint(const wchar_t *path,char hex[65]) {
    FILE *f=_wfopen(path,L"rb");
    if (!f) return false;
    HCRYPTPROV provider=0;
    HCRYPTHASH hash=0;
    BYTE block[16384], digest[32];
    DWORD size=sizeof digest;
    bool ok=CryptAcquireContextW(&provider,NULL,NULL,PROV_RSA_AES,CRYPT_VERIFYCONTEXT)
        && CryptCreateHash(provider,CALG_SHA_256,0,0,&hash);
    size_t got;
    while (ok && (got=fread(block,1,sizeof block,f))!=0)
        ok=CryptHashData(hash,block,(DWORD)got,0);
    ok=ok && !ferror(f) && CryptGetHashParam(hash,HP_HASHVAL,digest,&size,0);
    fclose(f);
    if(hash) CryptDestroyHash(hash);
    if(provider) CryptReleaseContext(provider,0);
    if(!ok) return false;

    for(int i=0;i<32;i++) sprintf(hex+2*i,"%02X",digest[i]);
    return true;
}
#include "Layout.h"
static bool candidate(const wchar_t *exe,DWORD *ms,DWORD *ls){
    FILE *f=_wfopen(exe,L"rb");
    if(!f)return false;
    IMAGE_DOS_HEADER dos;
    IMAGE_NT_HEADERS64 nt;
    bool ok=fread(&dos,1,sizeof dos,f)==sizeof dos && dos.e_magic==IMAGE_DOS_SIGNATURE &&
        dos.e_lfanew>0 && !fseek(f,dos.e_lfanew,SEEK_SET) && fread(&nt,1,sizeof nt,f)==sizeof nt &&
        nt.Signature==IMAGE_NT_SIGNATURE && nt.FileHeader.Machine==IMAGE_FILE_MACHINE_AMD64 &&
        nt.OptionalHeader.Magic==IMAGE_NT_OPTIONAL_HDR64_MAGIC && !(nt.FileHeader.Characteristics&IMAGE_FILE_DLL);
    fclose(f);
    if(!ok)return false;
    DWORD ignored=0,n=GetFileVersionInfoSizeW(exe,&ignored);
    if(!n)return false;
    void *data=malloc(n);
    if(!data)return false;
    VS_FIXEDFILEINFO *v=NULL;
    WORD *langs=NULL;
    UINT len=0;
    ok=GetFileVersionInfoW(exe,0,n,data) && VerQueryValueW(data,L"\\",(void**)&v,&len)
        && len>=sizeof(*v) && v->dwSignature==VS_FFI_SIGNATURE;
    if(ok){
        *ms=v->dwFileVersionMS;*ls=v->dwFileVersionLS;
        ok=(*ms>MAKELONG(8,10) || (*ms==MAKELONG(8,10) && *ls>=MAKELONG(5436,1)));
    }
    bool product=false;
    if(ok && VerQueryValueW(data,L"\\VarFileInfo\\Translation",(void**)&langs,&len)){
        for(UINT i=0;i+1<len/sizeof(WORD);i+=2){
            wchar_t key[96],*name=NULL;UINT chars=0;
            swprintf(key,96,L"\\StringFileInfo\\%04x%04x\\ProductName",langs[i],langs[i+1]);
            if(VerQueryValueW(data,key,(void**)&name,&chars) && chars &&
                wcsstr(name,L"Visual Pinball") && wcsstr(name,L"BGFX"))product=true;
        }
    }
    free(data);
    return ok && product;
}
__declspec(dllexport) int DockAlignCheckBuild(const wchar_t *exe,const wchar_t *root,int ask){
    char hex[65];
    const wchar_t *name=wcsrchr(exe,L'\\');
    if(!name || _wcsicmp(name+1,L"VPinballX_BGFX64.exe") || !fingerprint(exe,hex))return 0;
    bool verified=!strcmp(hex,HOST_HASH) ||
        !strcmp(hex,"11CE7185CADC2048940E5FE1AB0E5FAEF3D86ED1E29A7E9598D066A8F7BAEDD4");
    DWORD ms=0,ls=0;
    // Both official 7267 packages (standalone lacks Windows version resources)
    // and the standalone Beta 2 (7328) and RC (7447) players.
    bool beta2=!strcmp(hex,STANDALONE_7328_HASH),rc=!strcmp(hex,STANDALONE_7447_HASH);
    bool standalone=!strcmp(hex,STANDALONE_7267_HASH) || beta2 || rc;
    if(standalone ||
       !strcmp(hex,"A7D39992FBE8230CAFE84C4F841547973CA5F5730220A3755FAB3B2BB9916309")){
        ms=MAKELONG(9,10);
        ls=MAKELONG(rc?7447:beta2?7328:7267,0);
    }else if(!verified && !candidate(exe,&ms,&ls))return 0;
    // Major.minor.patch of a known release. The build number is not compared.
    bool known=(ms==MAKELONG(8,10) && HIWORD(ls)==1) || (ms==MAKELONG(9,10) && HIWORD(ls)==0);
    if(ask==-1)return ms==MAKELONG(9,10)?109:108;
    if(ask!=-2 && (verified || standalone || known))return 1;
    static wchar_t file[N];
    wchar_t message[768];
    if(FAILED(StringCchPrintfW(file,N,L"%ls\\settings\\compat-%hs.txt",root,hex)))return 0;
    FILE *f=_wfopen(file,L"rb");
    char decision[16]={0};
    if(f){fread(decision,1,sizeof(decision)-1,f);fclose(f);}
    int state=!strcmp(decision,"allow")?3:!strcmp(decision,"skip")?4:2;
    if(ask==-2){
        // Games list features: a verified standalone player (7267, 7328, 7447), or any other
        // 10.9 standalone player whose own PDB supplies the layout. Another 10.9.0 build
        // needs no approval. A later release needs the owner to have allowed it.
        if(standalone)return 1;
#ifdef DOCKALIGN_TEST_ROOM
        return 0;
#else
        if(verified || (state!=3 && !known) || ms!=MAKELONG(9,10) || editorEdition(exe))return 0;
        Layout found;
        char why[256];
        if(FAILED(StringCchPrintfW(file,N,L"%ls\\settings",root)))return 0;
        return layoutFor(exe,hex,file,&found,why,sizeof why)?1:0;
#endif
    }
    if(!ask || (ask==1 && state!=2))return state;
    StringCchPrintfW(message,768,L"VPX BGFX %u.%u.%u.%u is a newer VPX release than Ghostie's DockAlign was tested with.\n\n"
        L"Try VR alignment with this build? Tracking or table placement may be wrong if VPX changed its controller handling.\n\n"
        L"Yes enables a trial. No skips alignment. DockAlign remembers your choice for this executable only. "
        L"Change it under Automatic alignment > Compatibility settings. Cancel keeps your previous choice.",
        HIWORD(ms),LOWORD(ms),HIWORD(ls),LOWORD(ls));
    int answer=MessageBoxW(NULL,message,L"Ghostie's DockAlign  /  Untested VPX build",
        MB_YESNOCANCEL|MB_SETFOREGROUND|MB_ICONWARNING|MB_DEFBUTTON2);
    if(answer!=IDYES && answer!=IDNO)return state;
    f=_wfopen(file,L"wb");
    bool saved=false;
    if(f){bool wrote=fputs(answer==IDYES?"allow":"skip",f)>=0;saved=fclose(f)==0 && wrote;}
    if(!saved){
        MessageBoxW(NULL,L"Could not save your choice in DockAlign settings. Alignment was skipped.",L"Ghostie's DockAlign",MB_ICONWARNING);
        return 2;
    }
    return answer==IDYES?3:4;
}
static bool prepend(const wchar_t *key,const wchar_t *item) {
    old[0]=0;
    if(GetEnvironmentVariableW(key,old,N)>=N) return false;
    if(FAILED(StringCchPrintfW(value,N,L"%ls%ls%ls",item,*old?L";":L"",old))) return false;
    return SetEnvironmentVariableW(key,value)!=0;
}
// Public x64 ABI prefixes from MsgPlugin.h and VPXPlugin.h. Only query
// the active table during OnGameStart, when VPX guarantees it exists.
typedef void (*Event)(unsigned,void*,void*);
typedef struct {
    const char *propId;
    const char *name;
    const char *description;
    const int isUserEditable;
    const int type;
    union {
        struct {
            const float minVal, maxVal, step, defVal;
            float (*Get)(void);
            void (*Set)(float);
        } floatDef;
        struct {
            const int minVal, maxVal, defVal;
            const char **values;
            int (*Get)(void);
            void (*Set)(int);
        } intDef;
        struct {
            int defVal;
            int (*Get)(void);
            void (*Set)(int);
        } boolDef;
        struct {
            const char *defVal;
            const char *(*Get)(void);
            void (*Set)(const char *);
        } stringDef;
        struct {
            const char *defVal;
            const char *(*Get)(void);
            void (*Set)(const char *);
        } folderDef;
        struct {
            const char *defVal, *fileFilter;
            const char *(*Get)(void);
            void (*Set)(const char *);
        } fileDef;
    };
} PluginSettingDef;
typedef struct {
    void *endpoint,*info;
    unsigned (*id)(const char*,const char*);
    void (*subscribe)(unsigned,unsigned,Event,void*);
    void (*unsubscribe)(unsigned,Event,void*);
    void (*broadcast)(unsigned,unsigned,void*);
    void *send;
    void (*release)(unsigned);
    void (*registerSetting)(uint32_t,PluginSettingDef*);
    void (*saveSetting)(uint32_t,PluginSettingDef*);
} Messages;
typedef struct {const char *path;const char *prefPath;} VpxInfo;
typedef struct {const char *path;float width,height;} TableInfo;
// The start of VPX's public VPXPluginAPI: information, then on-screen notifications.
typedef struct {void (*info)(VpxInfo*);void (*table)(TableInfo*);unsigned (*notify)(const char*,int);} PlayerAPI;
static const Messages *messages;
static unsigned endpoint,startId,endId;
static bool playing;
static bool versionedMessages;
static wchar_t cabinetFile[N], modeFile[N];
static int showCabinetVal;
static int showCabinetGet(void){return showCabinetVal;}
static void syncCabinetFile(int on){
    if(!cabinetFile[0])return;
    // Only the first field is ours. Everything after it (trim, opacity,
    // pedestal stand) belongs to the settings utility and is kept as written.
    char old[512]={0};
    FILE *rf=_wfopen(cabinetFile,L"r");
    if(rf){
        if(!fgets(old,sizeof old,rf))old[0]=0;
        fclose(rf);
    }
    char *tail=old;
    while(*tail==' ' || *tail=='\t')tail++;
    bool same=tail[0]==(on?'1':'0') && (!tail[1] || tail[1]==' ' || tail[1]=='\t' || tail[1]=='\r' || tail[1]=='\n');
    if(same)return;
    while(*tail && *tail!=' ' && *tail!='\t' && *tail!='\r' && *tail!='\n')tail++;
    while(*tail==' ' || *tail=='\t')tail++;
    for(char *end=tail;;end++)if(!*end || *end=='\r' || *end=='\n'){*end=0;break;}
    FILE *wf=_wfopen(cabinetFile,L"w");
    if(wf){
        if(*tail)fprintf(wf,"%d %s\n",on?1:0,tail);
        else fprintf(wf,"%d\n",on?1:0);
        fclose(wf);
    }
}
static void showCabinetSet(int val){
    showCabinetVal=val?1:0;
    SetEnvironmentVariableW(L"DOCKALIGN_WHEEL_CABINET",showCabinetVal?L"1":L"0");
    syncCabinetFile(showCabinetVal);
}
static PluginSettingDef showCabinetSetting={
    .propId="ShowCabinetInWheel",
    .name="Always show X-Arcade in VR games list",
    .description="Show the Arcade2TV-XR as soon as the VR games list opens. One-press alignment can place it at the physical controller.",
    .isUserEditable=1,
    .type=2,
    .boolDef={1,showCabinetGet,showCabinetSet}
};
static int followHeight=1;
static int getFollowHeight(void){return followHeight;}
static void setFollowHeight(int on){
    followHeight=!!on;
    SetEnvironmentVariableA("DOCKALIGN_FOLLOW_HEIGHT",on?"1":"0");
}
static PluginSettingDef heightSetting={
    .propId="FollowWheelHeight",
    .name="Move cabinet with games list height",
    .description="Height up and down move the virtual cabinet with the list. Turn off to keep the cabinet at its aligned height. Align resets the temporary adjustment.",
    .isUserEditable=1,.type=2,
    .boolDef={1,getFollowHeight,setFollowHeight}
};
static bool isGenericCabinet(void){
    if(!modeFile[0])return false;
    FILE *f=_wfopen(modeFile,L"r");
    if(!f)return false;
    char mode[64]={0};
    bool gen=fscanf(f,"%63s",mode)==1 && !_stricmp(mode,"generic");
    fclose(f);
    return gen;
}
static void initCabinetSettingsPaths(void){
    cabinetFile[0]=modeFile[0]=0;
    if(!profile[0] && !GetEnvironmentVariableW(L"DOCKALIGN_PROFILE",profile,N))return;
    static wchar_t base[N];
    if(FAILED(StringCchCopyW(base,N,profile)))return;
    wchar_t *slash=wcsrchr(base,L'\\');
    if(!slash)return;
    *slash=0;
    StringCchPrintfW(cabinetFile,N,L"%ls\\wheel-cabinet.txt",base);
    StringCchPrintfW(modeFile,N,L"%ls\\cabinet-mode.txt",base);
}
static void registerCabinetSetting(uint32_t session){
    if(!versionedMessages || !messages || !messages->registerSetting)return;
    if(!GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_SUPPORTED",NULL,0))return;
    initCabinetSettingsPaths();
    if(isGenericCabinet())return;
    int initial=1;
    if(cabinetFile[0]){
        FILE *f=_wfopen(cabinetFile,L"r");
        if(f){
            int v=0;
            if(fscanf(f,"%d",&v)==1)initial=(v==1)?1:0;
            fclose(f);
        }
    }
    showCabinetVal=initial;
    showCabinetSetting.boolDef.defVal=initial;
    SetEnvironmentVariableW(L"DOCKALIGN_WHEEL_CABINET",initial?L"1":L"0");
    messages->registerSetting(session,&showCabinetSetting);
    setFollowHeight(1);
    messages->registerSetting(session,&heightSetting);
}
// ABI 1 prepends an int (padded to pointer alignment on Windows x64)
// to both function tables. Legacy hosts start with a function pointer.
typedef struct {int version; Messages functions;} MessagesV1;
typedef struct {int version; PlayerAPI functions;} PlayerV1;
static const PlayerAPI *queryPlayer(void){
    const void *raw=NULL;
    unsigned query=messages->id("VPX",versionedMessages?"GetAPI:1":"GetAPI");
    messages->broadcast(endpoint,query,&raw);
    messages->release(query);
    if(!raw || !versionedMessages)return raw;
    const PlayerV1 *api=raw;
    return api->version==1 ? &api->functions : NULL;
}
// VPX broadcasts OnGameEnd before replacing the table or destroying VRDevice.
// Its public API does not expose room coordinates or the games list. Read them
// through the layout of this exact executable: a verified built-in table, or
// names looked up in the PDB shipped with the running build (Layout.h).
// Never infer a layout from a version number or from another build.
static Layout host;
static int hostSource,hostChecked; // hostChecked: 0 pending, 1 confirmed live, -1 refused
static void roomLog(const char *msg){
    FILE *f=_wfopen(logFile,L"a");
    if(f){fprintf(f,"%s\n",msg);fclose(f);}
}
static bool hostLayout(void){
    static wchar_t exe[N];
    char hash[65];
    hostSource=hostChecked=0;
    DWORD n=GetModuleFileNameW(NULL,exe,N);
    if(!n || n>=N || !fingerprint(exe,hash))return false;
#ifdef DOCKALIGN_TEST_ROOM
    if(strcmp(hash,STANDALONE_7267_HASH))return false;
    host=layout7267;hostSource=1;
#else
    static wchar_t settings[N];
    char why[256],line[400];
    wchar_t *slash;
    if(FAILED(StringCchCopyW(settings,N,logFile)) || !(slash=wcsrchr(settings,L'\\')))return false;
    *slash=0;
    hostSource=layoutFor(exe,hash,settings,&host,why,sizeof why);
    if(!hostSource){
        snprintf(line,sizeof line,"Games list features are off for this VPX build. %s",why);
        roomLog(line);
        return false;
    }
    if(why[0]){
        snprintf(line,sizeof line,"Favorites on R8 are off for this VPX build. %s",why);
        roomLog(line);
    }
#endif
    return true;
}
static bool copyField(uintptr_t address,void *dst,size_t len){
    SIZE_T got=0;
    return address && ReadProcessMemory(GetCurrentProcess(),(void*)address,dst,len,&got) && got==len;
}
// A looked-up function must still sit in executable memory of the player image.
static void *hostCall(uint32_t rva){
    uintptr_t image=(uintptr_t)GetModuleHandleW(NULL);
    MEMORY_BASIC_INFORMATION region;
    if(!rva || !VirtualQuery((void*)(image+rva),&region,sizeof region) || (uintptr_t)region.AllocationBase!=image ||
       region.State!=MEM_COMMIT || !(region.Protect & (PAGE_EXECUTE|PAGE_EXECUTE_READ)))return NULL;
    return (void*)(image+rva);
}
static uintptr_t livePlayer(void){
    uintptr_t player=0;
#ifdef DOCKALIGN_TEST_ROOM
    uintptr_t slot=(uintptr_t)GetProcAddress(GetModuleHandleW(NULL),"testPlayer");
#else
    uintptr_t slot=hostSource?(uintptr_t)GetModuleHandleW(NULL)+host.player:0;
#endif
    return copyField(slot,&player,sizeof player)?player:0;
}
static uintptr_t liveDevice(void){
    uintptr_t player=livePlayer(),device=0;
    if(!hostSource || !player || !copyField(player+host.vrDevice,&device,sizeof device))return 0;
    return device;
}
static bool readRoom(float room[4]){
    uintptr_t device=liveDevice();
    if(!device || !copyField(device+host.roomYaw,room,sizeof(float)) ||
       !copyField(device+host.roomOffset,room+1,3*sizeof(float)))return false;
    for(int i=0;i<4;i++)if(!isfinite(room[i]) || fabsf(room[i])>(i?1000.f:360.f))return false;
    return true;
}
#include "WheelInput.h"
static void ended(unsigned id,void *ctx,void *data){
    (void)id;(void)ctx;(void)data;
    menuRunning=false;resetWheelInput();resetWheelHeight();resetWheelStop();
    if(!playing || !GetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL,0))return;
    playing=false;
    wchar_t token[32],*end=NULL;
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_PENDING",token,32);
    if(!n || n>=32)return;
    unsigned long long key=wcstoull(token,&end,10);
    if(!key || *end)return;
    float room[4];
    // A verified built-in table needs no live check to read the room. A looked-up one does.
    if((hostSource!=1 && !hostConfirmed()) || !readRoom(room)){
        roomLog("Live room unavailable. Exit VPX before starting another game to capture this adjustment.");
        return;
    }
    static wchar_t dir[N],file[N],tmp[N],exe[N],cmd[N];
    n=GetEnvironmentVariableW(L"DOCKALIGN_PROFILE",dir,N);
    if(!n || n>=N)return;
    wchar_t *slash=wcsrchr(dir,L'\\');if(!slash)return;*slash=0;
    DWORD pid=GetCurrentProcessId();
    if(FAILED(StringCchPrintfW(file,N,L"%ls\\wheel-room.bin",dir)) ||
       FAILED(StringCchPrintfW(tmp,N,L"%ls.%lu.tmp",file,pid)))return;
    // Publish a token-bound snapshot before returning to VPX. Even an unchanged
    // game must never import subsequent wheel motion from the process exit INI.
    FILE *f=_wfopen(tmp,L"wb");
    bool ok=f && fwrite(&key,8,1,f)==1 && fwrite(&pid,4,1,f)==1 && fwrite(room,4,4,f)==4;
    if(f && fclose(f))ok=false;
    if(!ok || !MoveFileExW(tmp,file,MOVEFILE_REPLACE_EXISTING)){
        DeleteFileW(tmp);roomLog("Could not snapshot the room. Exit VPX before starting another game.");return;
    }
    roomLog("Captured final table room at VPX game end.");
    if(FAILED(StringCchPrintfW(file,N,L"%ls\\auto-save.txt",dir)) ||
       GetFileAttributesW(file)==INVALID_FILE_ATTRIBUTES)return;
    slash=wcsrchr(dir,L'\\');if(!slash)return;*slash=0;
    if(FAILED(StringCchPrintfW(exe,N,L"%ls\\DockAlign.exe",dir)) ||
       FAILED(StringCchPrintfW(cmd,N,L"\"%ls\" --finish-table %llu %lu",exe,key,pid)))return;
    // Serialize with the next game so a same-table replay sees its new profile.
    // Bound the wait. A late helper still has to match the current lock to commit.
    STARTUPINFOW si={0};si.cb=sizeof(si);
    PROCESS_INFORMATION pi={0};
    if(!CreateProcessW(exe,cmd,NULL,NULL,FALSE,CREATE_NO_WINDOW,NULL,NULL,&si,&pi)){
        roomLog("Could not start table save. Exit VPX before switching games.");return;
    }
    DWORD code=1;
    if(WaitForSingleObject(pi.hProcess,3000)!=WAIT_OBJECT_0 ||
       !GetExitCodeProcess(pi.hProcess,&code) || code)
        roomLog("Table save incomplete. Check alignment.log before switching games.");
    CloseHandle(pi.hThread);CloseHandle(pi.hProcess);
}
// A new playable session retires the previous review lock, including same-file replay.
static void nextGame(void){
    wchar_t token[32];
    if(!GetEnvironmentVariableW(L"DOCKALIGN_PENDING",token,32))return;
    SetEnvironmentVariableW(L"DOCKALIGN_PENDING",NULL);
    static wchar_t file[N];
    if(FAILED(StringCchCopyW(file,N,logFile)))return;
    wchar_t *tail=wcsrchr(file,L'\\');
    if(!tail || FAILED(StringCchCopyW(tail,N-(tail-file),L"\\height-lock.txt")))return;
    FILE *f=_wfopen(file,L"rb");
    if(!f)return;
    unsigned long long id=0;
    unsigned long pid=0;
    int fields=fscanf(f,"v4 %llu %lu",&id,&pid);
    fclose(f);
    if(fields==2 && pid==GetCurrentProcessId() && id==_wcstoui64(token,NULL,10)){
        BOOL removed=DeleteFileW(file);
        f=_wfopen(logFile,L"a");
        if(f){fputs(removed?"Previous review closed. Align again to save this game.\n":
            "Could not clear previous capture. Ignore that position and align again.\n",f);fclose(f);}
    }
}
static void started(unsigned id,void *ctx,void *data){
    (void)id;(void)ctx;(void)data;
    menuRunning=false;resetWheelInput();resetWheelHeight();resetWheelStop();
    playing=false;
    SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
    const PlayerAPI *player=queryPlayer();
    if(!player || !player->table)return;
    if(versionedMessages && player->info){
        VpxInfo vpxInfo={0};
        player->info(&vpxInfo);
        if(vpxInfo.prefPath && *vpxInfo.prefPath){
            static wchar_t prefW[N];
            if(MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,vpxInfo.prefPath,-1,prefW,N) ||
               MultiByteToWideChar(CP_ACP,0,vpxInfo.prefPath,-1,prefW,N))
                SetEnvironmentVariableW(L"DOCKALIGN_PREF_PATH",prefW);
        }
    }
    TableInfo info={0};player->table(&info);
    static wchar_t table[N];
    if(GetEnvironmentVariableW(L"DOCKALIGN_VPX109",NULL,0)){
        // The standalone frontend reports an empty filename through GetTableInfo.
        bool menu=info.path && !*info.path;
        SetEnvironmentVariableW(L"DOCKALIGN_MENU",menu?L"1":NULL);
        menuRunning=menu;
        if(menu && wheelFrameId)hostConfirmed();
        if(menu && wheelFrameId && hostSource && canStopWheel())SetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API","1");
        if(menu){
            FILE *log=_wfopen(logFile,L"a");
            if(log){fputs("VPX menu or unnamed session. Align VR view centers the panel from the headset.\n",log);fclose(log);}
            return;
        }
        nextGame();
    }
    if(info.path && (MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,info.path,-1,table,N) ||
                     MultiByteToWideChar(CP_ACP,0,info.path,-1,table,N)))
        if(SetEnvironmentVariableW(L"DOCKALIGN_TABLE",table)){
            FILE *log=_wfopen(logFile,L"a");
            playing=true;
            if(log){fputs("Active table identified for position capture.\n",log);fclose(log);}
        }
}
static void watchTable(unsigned session,const void *api){
    if(!api || messages)return;
    int version;
    memcpy(&version,api,sizeof version);
    versionedMessages=version==1;
    if(versionedMessages){
        messages=&((const MessagesV1*)api)->functions;
    }else{
        const Messages *legacy=api;
        MEMORY_BASIC_INFORMATION region;
        if(!VirtualQuery(legacy->endpoint,&region,sizeof region) ||
           !(region.Protect & (PAGE_EXECUTE|PAGE_EXECUTE_READ|PAGE_EXECUTE_READWRITE|PAGE_EXECUTE_WRITECOPY)))return;
        messages=legacy;
    }
    endpoint=session;
    startId=messages->id("VPX",versionedMessages?"OnGameStart:1":"OnGameStart");
    messages->subscribe(session,startId,started,NULL);
    if(versionedMessages && GetEnvironmentVariableW(L"DOCKALIGN_WHEEL_SUPPORTED",NULL,0) && hostLayout()){
        wheelFrameId=messages->id("VPX","OnPrepareFrame:1");
        messages->subscribe(session,wheelFrameId,wheelFrame,NULL);
        SetEnvironmentVariableA("DOCKALIGN_PANEL_SUPPORTED","1");
        SetEnvironmentVariableA("DOCKALIGN_FAVORITES",layoutFavorites(&host)?"1":NULL);
        endId=messages->id("VPX","OnGameEnd:1");
        messages->subscribe(session,endId,ended,NULL);
        roomLog(hostSource==1?"VPX game-end room capture enabled for a verified standalone build.":
                hostSource==2?"VPX game-end room capture enabled. Layout saved earlier from this build's VPX symbols.":
                "VPX game-end room capture enabled. Layout read from this build's VPX symbols.");
    }
    registerCabinetSetting(session);
}
__declspec(dllexport) void DockAlignPluginLoad(uint32_t session,const void *api) {
    (void)session; (void)api;
    if(GetEnvironmentVariableW(L"DOCKALIGN_PROFILE",value,N)){
        // VPX can unload and reload plugins between games in one editor process.
        if(GetEnvironmentVariableW(L"DOCKALIGN_NATIVE",value,N)){
            GetEnvironmentVariableW(L"DOCKALIGN_LOG",logFile,N);
            watchTable(session,api);
        }
        return;
    }
    DWORD len=GetModuleFileNameW(NULL,value,N);
    if(!len || len>=N || !wcsrchr(value,L'\\') ||
       _wcsicmp(wcsrchr(value,L'\\')+1,L"VPinballX_BGFX64.exe"))return;
    HMODULE mod;
    if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        (LPCWSTR)&DockAlignPluginLoad,&mod)) return;
    DWORD n=GetModuleFileNameW(mod,path,N);
    if(!n || n>=N || !wcsrchr(path,L'\\')) return;
    *wcsrchr(path,L'\\')=0;
    if(FAILED(StringCchCatW(path,N,L"\\home.bin"))) return;
    FILE *f=_wfopen(path,L"rb");
    if(!f) return;
    size_t count=fread(home,sizeof(wchar_t),N,f);
    fclose(f);
    if(!count || count>=N) return;
    home[count]=0;
    if(FAILED(StringCchPrintfW(profile,N,L"%ls\\settings\\cabinet.txt",home)) ||
       FAILED(StringCchPrintfW(logFile,N,L"%ls\\settings\\alignment.log",home)) ||
       FAILED(StringCchPrintfW(path,N,L"%ls\\layer\\DockAlign.dll",home)) ||
       GetFileAttributesW(profile)==INVALID_FILE_ATTRIBUTES || GetFileAttributesW(path)==INVALID_FILE_ATTRIBUTES) return;
    int state=DockAlignCheckBuild(value,home,1);
    if(state!=1 && state!=3){
        f=_wfopen(logFile,L"a");
        if(f){fprintf(f,"Alignment skipped. %s See Automatic alignment in Ghostie's DockAlign.\n",
            state==0?"Expected a Windows x64 VPX BGFX build from 10.8.1.5436 onward.":"Alignment is disabled for this executable.");fclose(f);}
        return;
    }
    if(DockAlignCheckBuild(value,home,-1)==109){
        // An unnamed editor table can also have an empty filename. Only a
        // standalone host with a known layout uses the wheel geometry adjustment.
        bool standalone=DockAlignCheckBuild(value,home,-2)==1;
        if(!SetEnvironmentVariableW(L"DOCKALIGN_WHEEL_SUPPORTED",standalone?L"1":NULL))return;
        DWORD size=ExpandEnvironmentStringsW(L"%APPDATA%\\VPinballX\\10.9\\VPinballX.ini",old,N);
        if(!size || size>N || !SetEnvironmentVariableW(L"DOCKALIGN_INPUT_INI",old) ||
           !SetEnvironmentVariableW(L"DOCKALIGN_VPX109",L"1"))return;
    }
    *wcsrchr(path,L'\\')=0;
    if(!SetEnvironmentVariableW(L"DOCKALIGN_TRIAL",state==3?L"1":NULL))return;
    if(!SetEnvironmentVariableW(L"DOCKALIGN_LOG",logFile) ||
       !SetEnvironmentVariableW(L"DOCKALIGN_PROFILE",profile) ||
       !prepend(L"XR_API_LAYER_PATH",path) ||
       !prepend(L"XR_ENABLE_API_LAYERS",L"XR_APILAYER_LOCAL_dock_align")) return;
    SetEnvironmentVariableW(L"DISABLE_XR_APILAYER_VIRTUALDESKTOP_OCULUS_COMPATIBILITY",L"1");
    SetEnvironmentVariableW(L"SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS",L"1");
    SetEnvironmentVariableW(L"DOCKALIGN_NATIVE",L"1");
    typedef bool (*Hint)(const char*,const char*,int);
    HMODULE sdl=GetModuleHandleW(L"SDL364.dll");
    Hint set=sdl?(Hint)GetProcAddress(sdl,"SDL_SetHintWithPriority"):NULL;
    if(set) set("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1",2);
    watchTable(session,api);
    f=_wfopen(logFile,L"a");
    if(f){fprintf(f,"Automatic DockAlign enabled in VPX (PID %lu).\n",GetCurrentProcessId()); fclose(f);}
}
__declspec(dllexport) void DockAlignPluginUnload(void) {
    if(messages){
        if(wheelFrameId){
            menuRunning=false;resetWheelInput();resetWheelHeight();resetWheelStop();
            messages->unsubscribe(wheelFrameId,wheelFrame,NULL);messages->release(wheelFrameId);wheelFrameId=0;
            SetEnvironmentVariableA("DOCKALIGN_PANEL_SUPPORTED",NULL);
            SetEnvironmentVariableA("DOCKALIGN_FAVORITES",NULL);
        }
        if(endId){messages->unsubscribe(endId,ended,NULL);messages->release(endId);endId=0;}
        playing=false;
        messages->unsubscribe(startId,started,NULL);
        messages->release(startId);messages=NULL;
        SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
        SetEnvironmentVariableW(L"DOCKALIGN_MENU",NULL);
    }
    // Keep the process-local layer enabled for subsequent tables in the editor.
}
