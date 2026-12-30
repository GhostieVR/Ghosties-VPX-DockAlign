#pragma once
#define COBJMACROS
#include <objbase.h>
#include <shellapi.h>
#include <strsafe.h>

// VPX 5436 reports the right edge via GetTableInfo, not right minus left.
// Read the saved bounds once per alignment, never in the frame sampling loop.
static bool nativeWidth(const wchar_t *path, double *metres) {
    IStorage *root=NULL,*game=NULL;
    IStream *stream=NULL;
    unsigned char b[36];
    ULONG got=0;
    bool ok=false;
    HRESULT init=CoInitializeEx(NULL,COINIT_MULTITHREADED);
    if(FAILED(init) && init!=RPC_E_CHANGED_MODE)return false;
    if(FAILED(StgOpenStorage(path,NULL,STGM_READ|STGM_SHARE_DENY_WRITE,NULL,0,&root)))goto done;
    if(FAILED(root->lpVtbl->OpenStorage(root,L"GameStg",NULL,STGM_READ|STGM_SHARE_EXCLUSIVE,NULL,0,&game)))goto done;
    if(FAILED(game->lpVtbl->OpenStream(game,L"GameData",NULL,STGM_READ|STGM_SHARE_EXCLUSIVE,0,&stream)))goto done;
    if(FAILED(stream->lpVtbl->Read(stream,b,sizeof b,&got)) || got!=sizeof b)goto done;
    if(memcmp(b,"\x08\0\0\0LEFT",8) || memcmp(b+12,"\x08\0\0\0TOPX",8) ||
       memcmp(b+24,"\x08\0\0\0RGHT",8))goto done;
    float left,right;
    memcpy(&left,b+8,4);memcpy(&right,b+32,4);
    // Same conversion and cabinet allowance as VPX VRDevice.cpp.
    double cm=(right-left)*(2.54*1.0625/50.)+2.25*2.54;
    if(!(right>left && cm>=10 && cm<=250))goto done;
    *metres=cm/100.;
    ok=true;
done:
    if(stream)stream->lpVtbl->Release(stream);
    if(game)game->lpVtbl->Release(game);
    if(root)root->lpVtbl->Release(root);
    if(SUCCEEDED(init))CoUninitialize();
    return ok;
}

// Height of the glass above the playfield at the lockbar end, as VPX loads it.
// VPX sets the playfield this far below the aligned controllers (times scale),
// so tables whose authors chose different values land at different heights.
// Stops before the script. Files older than 10.8 have a level glass.
static bool nativeGlassBottom(const wchar_t *path, double *metres) {
    IStorage *root=NULL,*game=NULL;
    IStream *stream=NULL;
    bool ok=false;
    float top=210.f,bottom=210.f;
    bool haveBottom=false;
    int version=0;
    ULONG got=0;
    HRESULT init=CoInitializeEx(NULL,COINIT_MULTITHREADED);
    if(FAILED(init) && init!=RPC_E_CHANGED_MODE)return false;
    if(FAILED(StgOpenStorage(path,NULL,STGM_READ|STGM_SHARE_DENY_WRITE,NULL,0,&root)))goto done;
    if(FAILED(root->lpVtbl->OpenStorage(root,L"GameStg",NULL,STGM_READ|STGM_SHARE_EXCLUSIVE,NULL,0,&game)))goto done;
    if(FAILED(game->lpVtbl->OpenStream(game,L"Version",NULL,STGM_READ|STGM_SHARE_EXCLUSIVE,0,&stream)))goto done;
    if(FAILED(stream->lpVtbl->Read(stream,&version,4,&got)) || got!=4)goto done;
    stream->lpVtbl->Release(stream);stream=NULL;
    if(FAILED(game->lpVtbl->OpenStream(game,L"GameData",NULL,STGM_READ|STGM_SHARE_EXCLUSIVE,0,&stream)))goto done;
    for(int i=0;i<100000;i++){
        unsigned char h[8];
        int size;
        if(FAILED(stream->lpVtbl->Read(stream,h,8,&got)) || got!=8)goto done;
        memcpy(&size,h,4);
        if(size<4)goto done;
        if(!memcmp(h+4,"CODE",4) || !memcmp(h+4,"ENDB",4))break;
        bool isTop=!memcmp(h+4,"GLAS",4),isBottom=!memcmp(h+4,"GLAB",4);
        if((isTop || isBottom) && size==8){
            float v;
            if(FAILED(stream->lpVtbl->Read(stream,&v,4,&got)) || got!=4)goto done;
            if(isTop)top=v;else{bottom=v;haveBottom=true;}
            continue;
        }
        LARGE_INTEGER skip;
        skip.QuadPart=size-4;
        if(FAILED(stream->lpVtbl->Seek(stream,skip,STREAM_SEEK_CUR,NULL)))goto done;
    }
    if(version<1080 || !haveBottom)bottom=top;
    double cm=bottom*(2.54*1.0625/50.);
    if(!(cm>0 && cm<=100))goto done;
    *metres=cm/100.;
    ok=true;
done:
    if(stream)stream->lpVtbl->Release(stream);
    if(game)game->lpVtbl->Release(game);
    if(root)root->lpVtbl->Release(root);
    if(SUCCEEDED(init))CoUninitialize();
    return ok;
}

static bool readMultiplier(const wchar_t *file,double *scale) {
    wchar_t value[96],*end;
    DWORD n=GetPrivateProfileStringW(L"PlayerVR",L"ControllerLockbarScale",L"",value,96,file);
    if(!n)return true; // Empty overrides inherit the global value.
    double v=wcstod(value,&end);
    if(n>=95 || *end || !(v>=0.5 && v<=2.0))return false;
    *scale=v;
    return true;
}

static wchar_t globalIni[32768],tableIni[32768];
static bool alignmentWidth(double *width,double *span) {
    static wchar_t table[32768],folder[32768];
    wchar_t *global=globalIni,*side=tableIni;
    global[0]=side[0]=0;
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_TABLE",table,32768);
    if(!n || n>=32768 || !nativeWidth(table,width))return false;

    n=GetEnvironmentVariableW(L"DOCKALIGN_INPUT_INI",global,32768);
    if(n>=32768)return false;
    if(!n)n=ExpandEnvironmentStringsW(L"%APPDATA%\\VPinballX\\10.8\\VPinballX.ini",global,32768);
    if(!n || n>32768)return false;
    wcscpy(side,table);
    wchar_t *ext=wcsrchr(side,L'.');
    if(!ext || _wcsicmp(ext,L".vpx"))return false;
    wcscpy(ext,L".ini");
    if(GetFileAttributesW(side)==INVALID_FILE_ATTRIBUTES){
        wcscpy(folder,table);
        wchar_t *slash=wcsrchr(folder,L'\\');
        if(!slash)return false;
        *slash=0;slash=wcsrchr(folder,L'\\');
        if(slash && FAILED(StringCchPrintfW(side,32768,L"%ls\\%ls.ini",folder,slash+1)))return false;
    }
    int argc=0;
    wchar_t **argv=CommandLineToArgvW(GetCommandLineW(),&argc);
    if(!argv)return false;
    bool valid=true;
    for(int i=1;i+1<argc;i++){
        if(argv[i][0]!=L'-' && argv[i][0]!=L'/')continue;
        wchar_t *dst=!_wcsicmp(argv[i]+1,L"Ini")?global:!_wcsicmp(argv[i]+1,L"TableIni")?side:NULL;
        if(dst){DWORD len=GetFullPathNameW(argv[++i],32768,dst,NULL);if(!len || len>=32768)valid=false;}
    }
    LocalFree(argv);
    if(!valid)return false;
    if(GetEnvironmentVariableW(L"DOCKALIGN_PRIVATE_CAPTURE",NULL,0)){*span=*width;return true;}
    // 10.9 measures controller span directly and ignores the legacy multiplier.
    if(GetEnvironmentVariableW(L"DOCKALIGN_VPX109",NULL,0)){*span=*width;return true;}
    double multiplier=1.;
    if(!readMultiplier(global,&multiplier) || !readMultiplier(side,&multiplier))return false;
    *span=*width/multiplier;
    return true;
}
