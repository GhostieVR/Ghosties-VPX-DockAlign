#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <wincrypt.h>
#include <stdint.h>
#include <stdio.h>
#include <wchar.h>
#include <stdbool.h>
#include <strsafe.h>

#ifndef HOST_HASH
#define HOST_HASH "0FADE422A9F6A0AEEFA743220B3C13CB631BF73826DC8D39BC6A015B0469634D"
#endif
#ifndef STANDALONE_7267_HASH
#define STANDALONE_7267_HASH "6C80F993D207C48B817F23D52637EA7DC6894AAA9E0715B6D02B2F4C6C3D31A4"
#endif
#define N 32768
static wchar_t path[N], home[N], old[N], value[N], profile[N], logFile[N];
// One decision path for the settings window, private launch and automatic plugin.
// 0 incompatible, 1 verified, 2 undecided, 3 allowed, 4 skipped.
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
    // Both official 7267 packages. Standalone lacks Windows version resources.
    bool standalone=!strcmp(hex,STANDALONE_7267_HASH);
    if(standalone ||
       !strcmp(hex,"A7D39992FBE8230CAFE84C4F841547973CA5F5730220A3755FAB3B2BB9916309")){
        ms=MAKELONG(9,10);
        ls=MAKELONG(7267,0);
    }else if(!verified && !candidate(exe,&ms,&ls))return 0;
    if(ask==-1)return ms==MAKELONG(9,10)?109:108;
    if(verified || standalone)return 1;
    wchar_t file[N],message[768];
    if(FAILED(StringCchPrintfW(file,N,L"%ls\\settings\\compat-%hs.txt",root,hex)))return 0;
    FILE *f=_wfopen(file,L"rb");
    char decision[16]={0};
    if(f){fread(decision,1,sizeof(decision)-1,f);fclose(f);}
    int state=!strcmp(decision,"allow")?3:!strcmp(decision,"skip")?4:2;
    if(!ask || (ask==1 && state!=2))return state;
    StringCchPrintfW(message,768,L"VPX BGFX %u.%u.%u.%u has not been verified with Ghostie's DockAlign.\n\n"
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
    void *endpoint,*info;
    unsigned (*id)(const char*,const char*);
    void (*subscribe)(unsigned,unsigned,Event,void*);
    void (*unsubscribe)(unsigned,Event,void*);
    void (*broadcast)(unsigned,unsigned,void*);
    void *send;
    void (*release)(unsigned);
} Messages;
typedef struct {const char *path;float width,height;} TableInfo;
typedef struct {void *info;void (*table)(TableInfo*);} PlayerAPI;
static const Messages *messages;
static unsigned endpoint,startId;
static bool versionedMessages;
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
// VPX has one final room pose per process. A later playable session makes
// the old baseline ambiguous, even if it opens the same file again.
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
        if(f){fputs(removed?"Another game started before VPX exited. Align again to save this game.\n":
            "Could not clear previous capture. Ignore that position and align again.\n",f);fclose(f);}
    }
}
static void started(unsigned id,void *ctx,void *data){
    (void)id;(void)ctx;(void)data;
    SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
    const PlayerAPI *player=queryPlayer();
    if(!player || !player->table)return;
    TableInfo info={0};player->table(&info);
    static wchar_t table[N];
    if(GetEnvironmentVariableW(L"DOCKALIGN_VPX109",NULL,0)){
        // The standalone frontend reports an empty filename through GetTableInfo.
        bool menu=info.path && !*info.path;
        SetEnvironmentVariableW(L"DOCKALIGN_MENU",menu?L"1":NULL);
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
        // An unnamed editor table can also have an empty filename. Only the
        // verified standalone host uses the wheel geometry adjustment.
        char hash[65];
        bool standalone=fingerprint(value,hash) && !strcmp(hash,STANDALONE_7267_HASH);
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
        messages->unsubscribe(startId,started,NULL);
        messages->release(startId);messages=NULL;
        SetEnvironmentVariableW(L"DOCKALIGN_TABLE",NULL);
    }
    // Keep the process-local layer enabled for subsequent tables in the editor.
}
