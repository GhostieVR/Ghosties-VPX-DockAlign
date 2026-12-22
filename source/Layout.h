// Where VPX keeps the private state DockAlign reads on the games list.
// VPX has no public API for it, and every build moves it. Official Windows
// packages ship VPinballX_BGFX64.pdb beside the executable, so look each item
// up by name there instead of carrying one table per build. A lookup only
// succeeds when the PDB matches the executable, every name is found exactly
// once and every type and signature is the one this code was written for.
// The result is cached per executable fingerprint. Names say where a value
// lives, never what it means: the callers keep their own live sanity checks.
#include <dbghelp.h>
#include <stddef.h>
// DIA symbol tags (cvconst.h), which the MinGW headers omit.
enum {LayoutTagFunction=5,LayoutTagData=7,LayoutTagUDT=11,LayoutTagFunctionType=13,LayoutTagPointerType=14};
#define SymTagFunction LayoutTagFunction
#define SymTagData LayoutTagData
#define SymTagUDT LayoutTagUDT
#define SymTagFunctionType LayoutTagFunctionType
#define SymTagPointerType LayoutTagPointerType

typedef struct {
    uint32_t player,select,newSlot,setSlot;             // image RVAs
    uint32_t liveUI,vrDevice,input;                     // Player
    uint32_t frontend;                                  // LiveUI
    uint32_t viewOrder,owner,selected;                  // FrontendUI
    uint32_t actions,viewUp,viewDown,centering;         // InputManager
    uint32_t pressed,actionId;                          // InputAction
    uint32_t roomYaw,roomOffset,interactive,reanchor,pose,poseValid,width,positioning; // VRDevice
    // Favorites (R8). Optional as a group: all zero when this build lacks any one of them.
    uint32_t settings,filterProp,setInt;                // image RVAs
    uint32_t appSettings,tableOverride;                 // SettingsService
    uint32_t navFilter,catalog;                         // FrontendUI
    uint32_t entries;                                   // TableCatalog
    uint32_t entrySize,infoPath;                        // TableCatalog::Entry
} Layout;
#define LAYOUT_FIELDS (sizeof(Layout)/sizeof(uint32_t))
#define LAYOUT_REQUIRED (offsetof(Layout,settings)/sizeof(uint32_t))
#define LAYOUT_HEADER "DockAlign layout 2"
__attribute__((unused)) static bool layoutFavorites(const Layout *layout){
    return layout->settings && layout->filterProp && layout->setInt && layout->entrySize;
}

#define FAVORITES_7328 0x188d7a0,0x18947f8,0x2513f0,0x0,0x110,0x1c,0x210,0x0,0x250,0x20
#define STANDALONE_7328_HASH "EEB68B1D3EE965D2D81BCA545597D1F8DC2E27E6149E9453710872E55508A157"
// Standalone 10.9.0 Beta 2, build 7328. Read from its PDB by resolveLayout,
// confirmed against the running player and played by the owner.
static const Layout layout7328={
    0x188ca78,0x673aa0,0x2bf7c0,0x2bf7f0,
    0x52050,0x520d0,0x52180,
    0x1ca8,
    0x0,0x1f8,0x2d4,
    0x90,0x150,0x154,0x168,
    0xe8,0x100,
    0x38,0x3c,0x171,0x172,0x1d4,0x1f0,0x488,0x511,
    FAVORITES_7328};
#define STANDALONE_7447_HASH "9ADD5C9B04F4A8B96368CE9A94066997072E3E97749A611DF501BF4E4E72256B"
// Standalone 10.9.0 RC, build 7447 (v10.9.0-7447-53174468b). Read from its PDB
// by resolveLayout, confirmed against the running player and played by the owner.
static const Layout layout7447={
    0x192ab78,0x698de0,0x2c7a10,0x2c7a40,
    0x52050,0x520d0,0x52180,
    0x22f8,
    0x0,0x1f8,0x2fc,
    0x90,0x150,0x154,0x168,
    0xe8,0x100,
    0x38,0x3c,0x171,0x172,0x1d4,0x1f0,0x488,0x511,
    0x192b8b0,0x19326f4,0x2596a0,0x0,0x110,0x1c,0x210,0x0,0x250,0x20};
// Standalone 10.9.0 build 7267, verified by hand against its PDB and in play.
// Its favorites items were never looked up, so R8 stays off there.
static const Layout layout7267={
    0x186bcb8,0x664010,0x2bb9f0,0x2bba20,
    0x52050,0x520d0,0x52188,
    0x1b98,
    0x0,0x1d8,0x2b4,
    0x90,0x150,0x154,0x168,
    0xe8,0x100,
    0x38,0x3c,0x171,0x172,0x1d4,0x1f0,0x488,0x511};

enum {LAYOUT_GLOBAL,LAYOUT_CALL,LAYOUT_MEMBER,LAYOUT_SIZE};
typedef struct {
    int kind;
    const wchar_t *owner,*name;   // class and member, or full symbol name
    const wchar_t *type;          // class of an embedded member or pointee, when it matters
    unsigned size;                // member size, or return size of a call
    int args[3];                  // sizes of the explicit arguments of a call, -1 or 0 for none
    int intArg;                   // 1-based argument that must be a plain int, to tell overloads apart
} LayoutItem;
// Same order as the Layout fields.
static const LayoutItem layoutItems[]={
    {LAYOUT_GLOBAL,NULL,L"g_pplayer",L"Player",8,{-1,-1}},
    {LAYOUT_CALL,NULL,L"VPX::Frontend::FrontendUI::SetSelectedIndex",NULL,0,{4,1}},
    {LAYOUT_CALL,NULL,L"InputAction::NewDirectStateSlot",NULL,4,{-1,-1}},
    {LAYOUT_CALL,NULL,L"InputAction::SetDirectState",NULL,0,{4,1}},
    {LAYOUT_MEMBER,L"Player",L"m_liveUI",L"LiveUI",8,{-1,-1}},
    {LAYOUT_MEMBER,L"Player",L"m_vrDevice",L"VRDevice",8,{-1,-1}},
    {LAYOUT_MEMBER,L"Player",L"m_pininput",L"InputManager",0,{-1,-1}},
    {LAYOUT_MEMBER,L"LiveUI",L"m_frontendUI",L"VPX::Frontend::FrontendUI",0,{-1,-1}},
    {LAYOUT_MEMBER,L"VPX::Frontend::FrontendUI",L"m_viewOrder",NULL,24,{-1,-1}},
    {LAYOUT_MEMBER,L"VPX::Frontend::FrontendUI",L"m_liveUI",L"LiveUI",8,{-1,-1}},
    {LAYOUT_MEMBER,L"VPX::Frontend::FrontendUI",L"m_selected",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"InputManager",L"m_inputActions",NULL,24,{-1,-1}},
    {LAYOUT_MEMBER,L"InputManager",L"m_vrViewUpActionId",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"InputManager",L"m_vrViewDownActionId",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"InputManager",L"m_vrControllerViewCenteringActionId",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"InputAction",L"m_isPressed",NULL,1,{-1,-1}},
    {LAYOUT_MEMBER,L"InputAction",L"m_actionId",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_roomYaw",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_roomOffset",L"Vertex3Ds",12,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_uiLayerInteractive",NULL,1,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_uiLayerReanchor",NULL,1,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_uiLayerPose",L"XrPosef",28,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_uiLayerPoseValid",NULL,1,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_uiLayerWidth",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"VRDevice",L"m_controllerRecenterEnabled",NULL,1,{-1,-1}},
    {LAYOUT_GLOBAL,NULL,L"g_settingsService",L"SettingsService",0,{-1,-1}},
    {LAYOUT_GLOBAL,NULL,L"Settings::m_propFrontend_NavFilter",L"VPX::Properties::PropertyRegistry::PropId",4,{-1,-1}},
    {LAYOUT_CALL,NULL,L"Settings::Set",NULL,0,{4,4,1},2},
    {LAYOUT_MEMBER,L"SettingsService",L"m_appSettings",L"Settings",0,{-1,-1}},
    {LAYOUT_MEMBER,L"SettingsService",L"m_tableOverride",L"Settings",8,{-1,-1}},
    {LAYOUT_MEMBER,L"VPX::Frontend::FrontendUI",L"m_navFilter",NULL,4,{-1,-1}},
    {LAYOUT_MEMBER,L"VPX::Frontend::FrontendUI",L"m_catalog",L"TableCatalog",0,{-1,-1}},
    {LAYOUT_MEMBER,L"TableCatalog",L"m_entries",NULL,24,{-1,-1}},
    {LAYOUT_SIZE,L"TableCatalog::Entry",L"",NULL,0,{-1,-1}},
    {LAYOUT_MEMBER,L"TableCatalog::Entry",L"infoPath",L"std::filesystem::path",32,{-1,-1}},
};
typedef char layoutItemsMatchFields[sizeof layoutItems/sizeof *layoutItems==LAYOUT_FIELDS?1:-1];

typedef struct {
    HMODULE lib;
    HANDLE id;
    DWORD64 base;
    BOOL (WINAPI *init)(HANDLE,PCWSTR,BOOL);
    BOOL (WINAPI *cleanup)(HANDLE);
    DWORD (WINAPI *getOptions)(void);
    DWORD (WINAPI *setOptions)(DWORD);
    DWORD64 (WINAPI *load)(HANDLE,HANDLE,PCWSTR,PCWSTR,DWORD64,DWORD,void*,DWORD);
    BOOL (WINAPI *moduleInfo)(HANDLE,DWORD64,PIMAGEHLP_MODULEW64);
    BOOL (WINAPI *enumSymbols)(HANDLE,ULONG64,PCWSTR,PSYM_ENUMERATESYMBOLS_CALLBACKW,PVOID);
    BOOL (WINAPI *typeFromName)(HANDLE,ULONG64,PCWSTR,PSYMBOL_INFOW);
    BOOL (WINAPI *typeInfo)(HANDLE,DWORD64,ULONG,IMAGEHLP_SYMBOL_TYPE_INFO,PVOID);
} Symbols;

static bool symInfo(const Symbols *s,ULONG type,IMAGEHLP_SYMBOL_TYPE_INFO what,void *out){
    return s->typeInfo(s->id,s->base,type,what,out)!=0;
}
static bool symNamed(const Symbols *s,ULONG type,const wchar_t *wanted){
    WCHAR *name=NULL;
    if(!symInfo(s,type,TI_GET_SYMNAME,&name) || !name)return false;
    bool same=!wcscmp(name,wanted);
    LocalFree(name);
    return same;
}
static ULONG64 symLength(const Symbols *s,ULONG type){
    ULONG64 length=0;
    return symInfo(s,type,TI_GET_LENGTH,&length)?length:0;
}
// The class itself, or a pointer to it.
static bool symClass(const Symbols *s,ULONG type,const wchar_t *wanted){
    DWORD tag=0;
    if(!symInfo(s,type,TI_GET_SYMTAG,&tag))return false;
    if(tag==SymTagPointerType && (!symInfo(s,type,TI_GET_TYPEID,&type) || !symInfo(s,type,TI_GET_SYMTAG,&tag)))return false;
    return tag==SymTagUDT && symNamed(s,type,wanted);
}
// Children of a class or function type. The caller frees the result.
static TI_FINDCHILDREN_PARAMS *symChildren(const Symbols *s,ULONG type){
    DWORD count=0;
    if(!symInfo(s,type,TI_GET_CHILDRENCOUNT,&count) || count>100000)return NULL;
    TI_FINDCHILDREN_PARAMS *list=calloc(1,sizeof *list+count*sizeof(ULONG));
    if(!list)return NULL;
    list->Count=count;
    if(count && !symInfo(s,type,TI_FINDCHILDREN,list)){free(list);return NULL;}
    return list;
}
// A name can have several overloads. Keep each one for the signature check.
typedef struct {const wchar_t *name;ULONG tag;int found;ULONG type[8];ULONG64 address[8];} SymbolHit;
static BOOL CALLBACK symbolHit(PSYMBOL_INFOW info,ULONG size,PVOID context){
    (void)size;
    SymbolHit *hit=context;
    if(info->Tag==hit->tag && !wcscmp(info->Name,hit->name)){
        if(hit->found<8){hit->type[hit->found]=info->TypeIndex;hit->address[hit->found]=info->Address;}
        hit->found++;
    }
    return TRUE;
}
// The return size, the count and sizes of the explicit arguments, and where asked a plain int.
static bool symSignature(const Symbols *s,ULONG type,const LayoutItem *item){
    DWORD tag=0;ULONG result=0;
    if(!symInfo(s,type,TI_GET_SYMTAG,&tag) || tag!=SymTagFunctionType ||
       !symInfo(s,type,TI_GET_TYPEID,&result) || symLength(s,result)!=item->size)return false;
    TI_FINDCHILDREN_PARAMS *list=symChildren(s,type);
    if(!list)return false;
    int wanted=0;
    while(wanted<3 && item->args[wanted]>0)wanted++;
    bool same=(int)list->Count==wanted;
    for(int i=0;same && i<wanted;i++){
        ULONG arg=0;DWORD base=0;
        same=symInfo(s,list->ChildId[i],TI_GET_TYPEID,&arg) && symLength(s,arg)==(ULONG64)item->args[i];
        // btInt in cvconst.h. A float or bool of the same size is another overload.
        if(same && item->intArg==i+1)same=symInfo(s,arg,TI_GET_BASETYPE,&base) && base==6;
    }
    free(list);
    return same;
}
static bool resolveItem(const Symbols *s,const LayoutItem *item,uint32_t *out){
    if(item->kind==LAYOUT_MEMBER || item->kind==LAYOUT_SIZE){
        union {SYMBOL_INFOW info;char room[sizeof(SYMBOL_INFOW)+512];} owner={0};
        owner.info.SizeOfStruct=sizeof(SYMBOL_INFOW);owner.info.MaxNameLen=250;
        if(!s->typeFromName(s->id,s->base,item->owner,&owner.info))return false;
        if(item->kind==LAYOUT_SIZE){
            ULONG64 length=symLength(s,owner.info.TypeIndex);
            if(!length || length>0x100000)return false;
            *out=(uint32_t)length;
            return true;
        }
        TI_FINDCHILDREN_PARAMS *list=symChildren(s,owner.info.TypeIndex);
        if(!list)return false;
        int found=0;
        for(ULONG i=0;i<list->Count;i++){
            DWORD tag=0,offset=0;ULONG type=0;
            if(!symInfo(s,list->ChildId[i],TI_GET_SYMTAG,&tag) || tag!=SymTagData ||
               !symNamed(s,list->ChildId[i],item->name))continue;
            // A static member has no offset. Never accept one.
            if(!symInfo(s,list->ChildId[i],TI_GET_OFFSET,&offset) ||
               !symInfo(s,list->ChildId[i],TI_GET_TYPEID,&type) ||
               (item->size && symLength(s,type)!=item->size) ||
               (item->type && !symClass(s,type,item->type))){found=2;break;}
            found++;*out=offset;
        }
        free(list);
        return found==1;
    }
    SymbolHit hit={item->name,item->kind==LAYOUT_CALL?SymTagFunction:SymTagData,0,{0},{0}};
    if(!s->enumSymbols(s->id,s->base,item->name,symbolHit,&hit) || hit.found<1 || hit.found>8)return false;
    int match=-1;
    for(int i=0;i<hit.found;i++){
        bool fits=item->kind==LAYOUT_GLOBAL?
            (!item->size || symLength(s,hit.type[i])==item->size) && symClass(s,hit.type[i],item->type):
            symSignature(s,hit.type[i],item);
        if(!fits)continue;
        if(match>=0)return false; // Two candidates. Never guess.
        match=i;
    }
    if(match<0 || hit.address[match]<=s->base || hit.address[match]-s->base>0x7fffffff)return false;
    *out=(uint32_t)(hit.address[match]-s->base);
    return true;
}
// Reads the PDB beside exe. On failure, why names the first problem.
static bool resolveLayout(const wchar_t *exe,Layout *layout,char *why,size_t whyLen){
    static wchar_t folder[32768];
    Symbols s={0};
    bool ok=false,started=false;
    DWORD options=0;
    snprintf(why,whyLen,"Windows symbol support (dbghelp.dll) is unavailable.");
    if(FAILED(StringCchCopyW(folder,32768,exe)) || !wcsrchr(folder,L'\\'))return false;
    *wcsrchr(folder,L'\\')=0;
    s.lib=LoadLibraryExW(L"dbghelp.dll",NULL,LOAD_LIBRARY_SEARCH_SYSTEM32);
    if(!s.lib)return false;
#define LAYOUT_API(field,name) if(!(s.field=(void*)GetProcAddress(s.lib,name)))goto done
    LAYOUT_API(init,"SymInitializeW");LAYOUT_API(cleanup,"SymCleanup");
    LAYOUT_API(getOptions,"SymGetOptions");LAYOUT_API(setOptions,"SymSetOptions");
    LAYOUT_API(load,"SymLoadModuleExW");LAYOUT_API(moduleInfo,"SymGetModuleInfoW64");
    LAYOUT_API(enumSymbols,"SymEnumSymbolsW");LAYOUT_API(typeFromName,"SymGetTypeFromNameW");
    LAYOUT_API(typeInfo,"SymGetTypeInfo");
#undef LAYOUT_API
    // A private session. VPX may hold its own for crash reports.
    s.id=(HANDLE)(uintptr_t)(0xD0C0000u+(GetCurrentProcessId()&0xffff));
    options=s.getOptions();
    s.setOptions(SYMOPT_EXACT_SYMBOLS|SYMOPT_FAIL_CRITICAL_ERRORS|SYMOPT_NO_PROMPTS);
    started=s.init(s.id,folder,FALSE)!=0;
    if(!started)goto done;
    snprintf(why,whyLen,"VPinballX_BGFX64.pdb is missing beside the player or belongs to another build.");
    s.base=s.load(s.id,NULL,exe,NULL,0x140000000ull,0,NULL,0);
    IMAGEHLP_MODULEW64 module={0};
    module.SizeOfStruct=sizeof module;
    if(!s.base || !s.moduleInfo(s.id,s.base,&module) || module.SymType!=SymPdb || module.PdbUnmatched)goto done;
    uint32_t *fields=(uint32_t*)layout;
    why[0]=0;
    for(size_t i=0;i<LAYOUT_FIELDS;i++)
        if(!resolveItem(&s,&layoutItems[i],&fields[i])){
            snprintf(why,whyLen,"This VPX build no longer has %ls%s%ls as DockAlign expects.",
                layoutItems[i].owner?layoutItems[i].owner:L"",layoutItems[i].owner?"::":"",layoutItems[i].name);
            if(i<LAYOUT_REQUIRED)goto done;
            // The rest of the games list still works. why stays set as a note for the log.
            memset(fields+LAYOUT_REQUIRED,0,(LAYOUT_FIELDS-LAYOUT_REQUIRED)*sizeof(uint32_t));
            break;
        }
    ok=true;
done:
    if(started)s.cleanup(s.id);
    if(s.setOptions)s.setOptions(options);
    FreeLibrary(s.lib);
    return ok;
}
static const char *const layoutKeys[]={
    "g_pplayer","SetSelectedIndex","NewDirectStateSlot","SetDirectState",
    "Player.m_liveUI","Player.m_vrDevice","Player.m_pininput","LiveUI.m_frontendUI",
    "FrontendUI.m_viewOrder","FrontendUI.m_liveUI","FrontendUI.m_selected",
    "InputManager.m_inputActions","InputManager.m_vrViewUpActionId","InputManager.m_vrViewDownActionId",
    "InputManager.m_vrControllerViewCenteringActionId","InputAction.m_isPressed","InputAction.m_actionId",
    "VRDevice.m_roomYaw","VRDevice.m_roomOffset","VRDevice.m_uiLayerInteractive","VRDevice.m_uiLayerReanchor",
    "VRDevice.m_uiLayerPose","VRDevice.m_uiLayerPoseValid","VRDevice.m_uiLayerWidth","VRDevice.m_controllerRecenterEnabled",
    "g_settingsService","Settings.m_propFrontend_NavFilter","Settings.SetInt",
    "SettingsService.m_appSettings","SettingsService.m_tableOverride",
    "FrontendUI.m_navFilter","FrontendUI.m_catalog","TableCatalog.m_entries",
    "TableCatalog.Entry.size","TableCatalog.Entry.infoPath"};
typedef char layoutKeysMatchFields[sizeof layoutKeys/sizeof *layoutKeys==LAYOUT_FIELDS?1:-1];
static bool readLayoutFile(const wchar_t *file,Layout *layout){
    FILE *f=_wfopen(file,L"r");
    if(!f)return false;
    char line[160],key[96];
    uint32_t *fields=(uint32_t*)layout;
    bool ok=fgets(line,sizeof line,f) && !strncmp(line,LAYOUT_HEADER,strlen(LAYOUT_HEADER)) &&
            (line[strlen(LAYOUT_HEADER)]=='\n' || line[strlen(LAYOUT_HEADER)]=='\r');
    for(size_t i=0;ok && i<LAYOUT_FIELDS;i++){
        unsigned value=0;char extra;
        ok=fgets(line,sizeof line,f) && sscanf(line,"%95s %x %c",key,&value,&extra)==2 &&
           !strcmp(key,layoutKeys[i]) && value<=0x7fffffff;
        fields[i]=value;
    }
    fclose(f);
    return ok && layout->player && layout->select && layout->newSlot && layout->setSlot;
}
static void writeLayoutFile(const wchar_t *file,const Layout *layout){
    static wchar_t tmp[32768];
    if(FAILED(StringCchPrintfW(tmp,32768,L"%ls.%lu.tmp",file,GetCurrentProcessId())))return;
    FILE *f=_wfopen(tmp,L"w");
    if(!f)return;
    const uint32_t *fields=(const uint32_t*)layout;
    bool ok=fputs(LAYOUT_HEADER "\n",f)>=0;
    for(size_t i=0;ok && i<LAYOUT_FIELDS;i++)ok=fprintf(f,"%s %x\n",layoutKeys[i],fields[i])>0;
    if(fclose(f))ok=false;
    if(!ok || !MoveFileExW(tmp,file,MOVEFILE_REPLACE_EXISTING))DeleteFileW(tmp);
}
// The editor edition carries the Win32 editor dialogs. The standalone player has none.
static BOOL CALLBACK firstDialog(HMODULE module,LPCWSTR type,LPWSTR name,LONG_PTR found){
    (void)module;(void)type;(void)name;
    *(bool*)found=true;
    return FALSE;
}
// The test plugin uses only the built-in table, so these two may be unused there.
__attribute__((unused)) static bool editorEdition(const wchar_t *exe){
    HMODULE image=LoadLibraryExW(exe,NULL,LOAD_LIBRARY_AS_DATAFILE|LOAD_LIBRARY_AS_IMAGE_RESOURCE);
    if(!image)return true; // Unknown. Treat as the edition without games list support.
    bool found=false;
    EnumResourceNamesW(image,MAKEINTRESOURCEW(5),firstDialog,(LONG_PTR)&found); // RT_DIALOG
    FreeLibrary(image);
    return found;
}
// 0 unavailable, 1 built in, 2 saved earlier, 3 read from the PDB now.
// settings may be NULL or missing. Then nothing is saved. On success why is
// empty, or names the favorites item this build lacks (favorites then stay off).
__attribute__((unused)) static int layoutFor(const wchar_t *exe,const char *hash,const wchar_t *settings,Layout *layout,char *why,size_t whyLen){
    static wchar_t file[32768];
    why[0]=0;
    if(!strcmp(hash,ROOM_LAYOUT_7267_HASH)){*layout=layout7267;return 1;}
    if(!strcmp(hash,STANDALONE_7328_HASH)){*layout=layout7328;return 1;}
    if(!strcmp(hash,STANDALONE_7447_HASH)){*layout=layout7447;return 1;}
    bool named=settings && SUCCEEDED(StringCchPrintfW(file,32768,L"%ls\\layout-%hs.txt",settings,hash));
    if(named && readLayoutFile(file,layout))return 2;
    if(!resolveLayout(exe,layout,why,whyLen))return 0;
    if(named)writeLayoutFile(file,layout);
    return 3;
}
