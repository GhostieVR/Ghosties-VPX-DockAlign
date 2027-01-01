// Standalone 10.9 only. Called on VPX's logic thread during OnPrepareFrame.
// The host layout (Layout.h) identifies the embedded FrontendUI, its normal
// selection method and the settings call behind its table filter. Never patch
// the catalog, synthesize navigation keys or launch a game.
static unsigned wheelFrameId;
static bool menuRunning,showGameLabels;
static void publishFavorite(bool enabled,ULONGLONG now);
static unsigned previousMask;
static bool sampled;
static ULONGLONG favoriteSince;
static int lastPull;
static void publishPull(int value){
    if(value==lastPull)return;
    lastPull=value;
    char text[16];sprintf(text,"%d",value);
    SetEnvironmentVariableA("DOCKALIGN_PULL",value?text:NULL);
}
// The X-Arcade's right stick on its VPX firmware (axes 3 and 4), for the VR model. Thousandths of full travel.
static int lastStick[2];
static void publishStick(int x,int y){
    x=x*1000/32768;y=y*1000/32768;
    if(abs(x)<60)x=0;
    if(abs(y)<60)y=0;
    if(abs(x-lastStick[0])<15 && abs(y-lastStick[1])<15 && (x || y || (!lastStick[0] && !lastStick[1])))return;
    lastStick[0]=x;lastStick[1]=y;
    char text[32];sprintf(text,"%d %d",x,y);
    SetEnvironmentVariableA("DOCKALIGN_STICK",x || y?text:NULL);
}
static void resetWheelInput(void){
    sampled=false;previousMask=0;showGameLabels=false;favoriteSince=0;publishPull(0);publishStick(0,0);
    SetEnvironmentVariableA("DOCKALIGN_KEYS",NULL);
    publishFavorite(false,0);
}
static int otherIndex(int count,int current){
    if(count<2 || current<0 || current>=count)return -1;
    HCRYPTPROV provider;
    if(!CryptAcquireContextW(&provider,NULL,NULL,PROV_RSA_FULL,CRYPT_VERIFYCONTEXT))return -1;
    unsigned range=(unsigned)count-1,draw=0;
    do {
        if(!CryptGenRandom(provider,sizeof draw,(BYTE*)&draw)){CryptReleaseContext(provider,0);return -1;}
    }while(draw<(-range)%range);
    CryptReleaseContext(provider,0);
    int pick=(int)(draw%range);
    return pick>=current?pick+1:pick;
}
static bool hostConfirmed(void);
static bool randomWheel(void){
    uintptr_t image=(uintptr_t)GetModuleHandleW(NULL),player=0,ui=0,owner=0,range[3];
    int current;
#ifdef DOCKALIGN_TEST_ROOM
    return false;
#endif
    typedef void (*Select)(void*,int,bool);
    Select select=(Select)hostCall(host.select);
    if(!hostConfirmed() || !select || !copyField(image+host.player,&player,8) || !player ||
       !copyField(player+host.liveUI,&ui,8) || !ui)return false;
    uintptr_t wheel=ui+host.frontend;
    if(!copyField(wheel+host.owner,&owner,8) || owner!=ui ||
       !copyField(wheel+host.viewOrder,range,sizeof range) || !range[0] || range[1]<range[0] ||
       range[2]<range[1] || (range[1]-range[0])%4 || range[1]-range[0]>4000000 ||
       !copyField(wheel+host.selected,&current,4))return false;
    int count=(int)((range[1]-range[0])/4),pick=otherIndex(count,current);
    if(pick<0)return false;
    select((void*)wheel,pick,true);
    char line[128];
    snprintf(line,sizeof line,"Random wheel selection %d -> %d of %d.",current+1,pick+1,count);
    roomLog(line);
    return true;
}

// R8 on the games list. A short press switches VPX's own table filter between
// favorites only and what was shown before, through the settings call VPX's
// navigation page makes. Holding marks or unmarks the highlighted table in its
// .info companion file. VPX watches the table folders and reloads the file by
// itself, so the catalog in memory is never written. Off unless this build's
// layout has every favorites item (Layout.h).
#define FAVORITE_BIT (1u<<19)
#define FAVORITE_HOLD_MS 600
static bool favoriteDone;
static int earlierFilter;
// 0 nothing, 1 a short press was released, 2 the hold time was reached.
static int favoriteAction(bool down,bool wasDown,bool enabled,ULONGLONG now){
    if(!enabled){favoriteSince=0;return 0;}
    if(down && !wasDown){favoriteSince=now?now:1;favoriteDone=false;return 0;}
    if(down && favoriteSince && !favoriteDone && now-favoriteSince>=FAVORITE_HOLD_MS){favoriteDone=true;return 2;}
    if(!down && favoriteSince){
        bool tap=!favoriteDone;
        favoriteSince=0;
        return tap?1:0;
    }
    return 0;
}
static const char *jsonSpace(const char *p,const char *end){
    while(p<end && (*p==' ' || *p=='\t' || *p=='\r' || *p=='\n'))p++;
    return p;
}
// Each returns the position after the item, or NULL when it is not valid JSON.
static const char *jsonString(const char *p,const char *end){
    if(p>=end || *p!='"')return NULL;
    for(p++;p<end;p++){
        if(*p=='\\'){p++;continue;}
        if(*p=='"')return p+1;
        if((unsigned char)*p<0x20)return NULL;
    }
    return NULL;
}
static const char *jsonValue(const char *p,const char *end,int depth){
    p=jsonSpace(p,end);
    if(p>=end || depth>64)return NULL;
    if(*p=='"')return jsonString(p,end);
    if(*p=='{' || *p=='['){
        bool object=*p=='{';
        char close=object?'}':']';
        p=jsonSpace(p+1,end);
        if(p<end && *p==close)return p+1;
        for(;;){
            if(object){
                p=jsonString(jsonSpace(p,end),end);
                if(!p)return NULL;
                p=jsonSpace(p,end);
                if(p>=end || *p!=':')return NULL;
                p++;
            }
            p=jsonValue(p,end,depth+1);
            if(!p)return NULL;
            p=jsonSpace(p,end);
            if(p>=end)return NULL;
            if(*p==close)return p+1;
            if(*p!=',')return NULL;
            p++;
        }
    }
    const char *start=p;
    while(p<end && ((*p>='0' && *p<='9') || (*p>='a' && *p<='z') || *p=='E' || *p=='-' || *p=='+' || *p=='.'))p++;
    return p>start?p:NULL;
}
// The value of a key in the object at p. VPX's reader keeps the last duplicate.
static bool jsonMember(const char *p,const char *end,const char *key,const char **from,const char **to){
    size_t length=strlen(key);
    bool found=false;
    p=jsonSpace(p+1,end);
    if(p<end && *p=='}')return false;
    for(;;){
        const char *name=jsonSpace(p,end),*after=jsonString(name,end);
        if(!after)return found;
        p=jsonSpace(after,end);
        if(p>=end || *p!=':')return found;
        const char *value=jsonSpace(p+1,end),*last=jsonValue(value,end,1);
        if(!last)return found;
        if((size_t)(after-name)==length+2 && !memcmp(name+1,key,length)){*from=value;*to=last;found=true;}
        p=jsonSpace(last,end);
        if(p>=end || *p!=',')return found;
        p++;
    }
}
// A copy of a .info document with User.Favorite flipped and every other byte
// kept. NULL when the text is not a JSON object: never replace a file this
// code cannot read. An empty or missing file becomes a new document, as in VPX.
static char *flipFavorite(const char *text,size_t n,bool *now,size_t *outLength){
    const char *end=text+n,*p=text,*from,*to,*cut=NULL,*resume=NULL;
    char piece[80];
    if(n>=3 && !memcmp(p,"\xEF\xBB\xBF",3))p+=3;
    p=jsonSpace(p,end);
    *now=true;
    if(p==end){
        cut=text;resume=end;
        strcpy(piece,"{\n  \"User\": {\n    \"Favorite\": true\n  }\n}\n");
    }else{
        const char *last=*p=='{'?jsonValue(p,end,0):NULL;
        if(!last || jsonSpace(last,end)!=end)return NULL;
        if(jsonMember(p,end,"User",&from,&to)){
            const char *user=from,*userEnd=to;
            if(*user!='{')return NULL;
            if(jsonMember(user,userEnd,"Favorite",&from,&to)){
                // As VPX reads it: a boolean, or any number or numeric text other than zero.
                bool was=*from=='t' || (*from=='"' && strtoll(from+1,NULL,10)!=0) ||
                    (*from!='"' && *from!='f' && *from!='n' && *from!='[' && *from!='{' && (long long)strtod(from,NULL)!=0);
                *now=!was;
                cut=from;resume=to;
                strcpy(piece,was?"false":"true");
            }else{
                cut=resume=user+1;
                strcpy(piece,*jsonSpace(user+1,userEnd)=='}'?"\n    \"Favorite\": true\n  ":"\n    \"Favorite\": true,");
            }
        }else{
            cut=resume=p+1;
            strcpy(piece,"\n  \"User\": {\n    \"Favorite\": true\n  }");
            strcat(piece,*jsonSpace(p+1,end)=='}'?"\n":",");
        }
    }
    size_t add=strlen(piece),head=(size_t)(cut-text),tail=(size_t)(end-resume);
    char *out=malloc(head+add+tail+1);
    if(!out)return NULL;
    memcpy(out,text,head);memcpy(out+head,piece,add);memcpy(out+head+add,resume,tail);
    *outLength=head+add+tail;
    return out;
}
// Replaces the file in one step, so VPX never reads half of it.
static bool flipFavoriteFile(const wchar_t *file,bool *now){
    static wchar_t tmp[32768];
    char *text=NULL,*next=NULL;
    size_t n=0,length=0;
    bool ok=false;
    FILE *f=_wfopen(file,L"rb");
    if(f){
        text=malloc(1<<20);
        n=text?fread(text,1,1<<20,f):0;
        bool whole=text && n<(1<<20) && !ferror(f);
        fclose(f);
        if(!whole)goto done;
    }else if(GetFileAttributesW(file)!=INVALID_FILE_ATTRIBUTES || GetLastError()!=ERROR_FILE_NOT_FOUND)goto done;
    next=flipFavorite(text?text:"",n,now,&length);
    if(!next || FAILED(StringCchPrintfW(tmp,32768,L"%ls.%lu.tmp",file,GetCurrentProcessId())))goto done;
    f=_wfopen(tmp,L"wb");
    if(!f)goto done;
    ok=fwrite(next,1,length,f)==length;
    if(fclose(f))ok=false;
    if(ok)ok=MoveFileExW(tmp,file,MOVEFILE_REPLACE_EXISTING)!=0;
    if(!ok)DeleteFileW(tmp);
done:
    free(text);free(next);
    return ok;
}
// A soft two-note cue for a favorite: up when added, down when removed. Built
// once and played from memory on the Windows default output, like the layer's
// alignment cues. 44.1 kHz, 16 bit, one channel, about a tenth of full volume.
#define CUE_RATE 44100
#define CUE_NOTE (CUE_RATE*9/100)
#define CUE_SAMPLES (2*CUE_NOTE+CUE_RATE*8/100)
static unsigned char favoriteCue[2][44+2*CUE_SAMPLES];
static const unsigned char *favoriteWave(bool added){
    unsigned char *wave=favoriteCue[added];
    if(wave[0])return wave;
    const double first=783.99,second=added?1046.5:587.33;
    uint32_t header[11]={0x46464952,36+2*CUE_SAMPLES,0x45564157,0x20746d66,16,0x00010001,CUE_RATE,2*CUE_RATE,0x00100002,0x61746164,2*CUE_SAMPLES};
    for(int i=0;i<CUE_SAMPLES;i++){
        double sum=0;
        for(int note=0;note<2;note++){
            double t=(i-note*CUE_NOTE)/(double)CUE_RATE;
            if(t<0)continue;
            // A quick soft start, then dying away.
            double rise=t<.006?.5-.5*cos(3.14159265358979323846*t/.006):1;
            sum+=rise*exp(-t/.045)*sin(2*3.14159265358979323846*(note?second:first)*t);
        }
        double end=i>CUE_SAMPLES-441?(CUE_SAMPLES-i)/441.0:1;
        int16_t sample=(int16_t)lround(.1*32767*sum*end);
        memcpy(wave+44+2*i,&sample,2);
    }
    memcpy(wave,header,44);
    return wave;
}
// Whether a .info file marks its table as a favorite. A missing or unreadable
// file is not one. Read again only when the file's name, time or size changes.
static bool favoriteFile(const wchar_t *file){
    static wchar_t known[32768];
    static FILETIME knownTime;
    static DWORD knownSize;
    static bool knownState;
    WIN32_FILE_ATTRIBUTE_DATA data;
    if(!GetFileAttributesExW(file,GetFileExInfoStandard,&data)){known[0]=0;return false;}
    if(!wcscmp(known,file) && !CompareFileTime(&knownTime,&data.ftLastWriteTime) && knownSize==data.nFileSizeLow)return knownState;
    bool state=false;
    FILE *f=data.nFileSizeHigh || data.nFileSizeLow>=(1<<20)?NULL:_wfopen(file,L"rb");
    if(f){
        char *text=malloc(data.nFileSizeLow+1);
        size_t n=text?fread(text,1,data.nFileSizeLow,f):0,length;
        bool flipped;
        char *other=text?flipFavorite(text,n,&flipped,&length):NULL;
        state=other && !flipped;
        free(other);free(text);
        fclose(f);
    }
    if(wcslen(file)<32768)wcscpy(known,file);
    knownTime=data.ftLastWriteTime;knownSize=data.nFileSizeLow;knownState=state;
    return state;
}
#ifndef DOCKALIGN_TEST_ROOM
static void favoriteSound(bool added){
    PlaySoundA((const char*)favoriteWave(added),NULL,SND_MEMORY|SND_ASYNC|SND_NODEFAULT);
}
static void wheelNotice(const char *text){
    const PlayerAPI *player=messages && versionedMessages?queryPlayer():NULL;
    if(player && player->notify)player->notify(text,2500);
}
// The games list of the running player, checked against its owner.
static uintptr_t liveWheel(void){
    uintptr_t player=livePlayer(),ui=0,owner=0;
    if(!hostConfirmed() || !layoutFavorites(&host) || !player || !copyField(player+host.liveUI,&ui,8) || !ui)return 0;
    uintptr_t wheel=ui+host.frontend;
    return copyField(wheel+host.owner,&owner,8) && owner==ui?wheel:0;
}
static bool switchFavoritesFilter(void){
    typedef void (*SetInt)(void*,uint32_t,int,bool);
    SetInt set=(SetInt)hostCall(host.setInt);
    uintptr_t wheel=liveWheel(),service=(uintptr_t)GetModuleHandleW(NULL)+host.settings,override=0,probe;
    uint32_t property=0;
    int current;
    // The filter the list was last built from: -1 until its first build, then 0 to 4.
    // A property id is its store (1 for integers), one unused byte and a 16-bit index.
    if(!set || !wheel || !copyField(wheel+host.navFilter,&current,4) || current<0 || current>4 ||
       !copyField(service-host.settings+host.filterProp,&property,4) || (property&0xff)!=1 || property>>16>=8192 ||
       !copyField(service+host.tableOverride,&override,8) || (override && !copyField(override,&probe,8)))return false;
    int next=current==1?earlierFilter:1;
    if(current!=1)earlierFilter=current;
    // As VPX's own page does: on the active settings, never as a table override.
    set((void*)(override?override:service+host.appSettings),property,next,false);
    char line[96];
    snprintf(line,sizeof line,"Games list filter %d -> %d (R8).",current,next);
    roomLog(line);
    wheelNotice(next==1?"Favorites only":next?"Earlier filter restored":"All tables");
    return true;
}
// The .info file VPX uses for the highlighted table, or the name it would create.
static bool selectedInfoFile(wchar_t *out,size_t cap){
    uintptr_t wheel=liveWheel(),order[3],entries[3];
    int current,index;
    // MSVC's std::filesystem::path is one std::wstring: up to seven characters
    // in place or a pointer, then the length and the capacity.
    struct {union {wchar_t text[8];uintptr_t heap;};size_t length,capacity;} path;
    if(!wheel || !copyField(wheel+host.viewOrder,order,sizeof order) || !order[0] || order[1]<order[0] || (order[1]-order[0])%4 ||
       !copyField(wheel+host.selected,&current,4) || current<0 || (uintptr_t)current>=(order[1]-order[0])/4 ||
       !copyField(order[0]+4*(uintptr_t)current,&index,4) || index<0 ||
       !copyField(wheel+host.catalog+host.entries,entries,sizeof entries) || !entries[0] || entries[1]<entries[0] ||
       (entries[1]-entries[0])%host.entrySize || (uintptr_t)index>=(entries[1]-entries[0])/host.entrySize ||
       !copyField(entries[0]+(uintptr_t)index*host.entrySize+host.infoPath,&path,sizeof path) ||
       path.length<6 || path.length>=cap || path.capacity<path.length || path.capacity<7)return false;
    if(path.capacity>7){
        if(!copyField(path.heap,out,path.length*sizeof(wchar_t)))return false;
    }else memcpy(out,path.text,path.length*sizeof(wchar_t));
    out[path.length]=0;
    return wcslen(out)==path.length && !_wcsicmp(out+path.length-5,L".info");
}
static bool markFavorite(void){
    static wchar_t file[32768];
    bool now;
    if(!selectedInfoFile(file,32768)){
        roomLog("Favorite not changed. No table is highlighted, or its companion file name is unavailable.");
        wheelNotice("Highlight a table first");
        return false;
    }
    if(!flipFavoriteFile(file,&now)){
        roomLog("Favorite not changed. The table's .info file could not be read as JSON or written.");
        wheelNotice("Favorite not saved");
        return false;
    }
    roomLog(now?"Table added to favorites (R8 held).":"Table removed from favorites (R8 held).");
    wheelNotice(now?"Added to favorites":"Removed from favorites");
    favoriteSound(now);
    return true;
}
// Tells the layer whether the highlighted table is a favorite, for R8 on the
// model. Looked up a few times a second, from the file VPX itself reads.
static void publishFavorite(bool enabled,ULONGLONG now){
    static wchar_t file[32768];
    static ULONGLONG checked;
    static int shown;
    if(enabled && checked && now-checked<200)return;
    checked=now;
    int state=enabled && selectedInfoFile(file,32768) && favoriteFile(file);
    if(state==shown)return;
    shown=state;
    SetEnvironmentVariableA("DOCKALIGN_FAVORITE",state?"1":NULL);
}
#else
static bool switchFavoritesFilter(void){return false;}
static bool markFavorite(void){return false;}
static void publishFavorite(bool enabled,ULONGLONG now){}
#endif

typedef struct {unsigned char bytes[16];} WheelGuid;
static uint32_t *(*wheelIds)(int*);
static WheelGuid (*wheelGuid)(uint32_t);
static void (*wheelFree)(void*);
static void *(*wheelJoy)(uint32_t);
static bool (*wheelButton)(void*,int);
static uint8_t (*wheelHat)(void*,int);
static int16_t (*wheelAxis)(void*,int);
static uint32_t findWheelDevice(const char *wanted){
    HMODULE lib=GetModuleHandleW(L"SDL364.dll");
    if(!lib)return 0;
#define GETSDL(fn,name) if(!(fn=(void*)GetProcAddress(lib,"SDL_" name)))return 0
    GETSDL(wheelIds,"GetJoysticks");GETSDL(wheelGuid,"GetJoystickGUIDForID");
    GETSDL(wheelFree,"free");GETSDL(wheelJoy,"GetJoystickFromID");
    GETSDL(wheelButton,"GetJoystickButton");GETSDL(wheelHat,"GetJoystickHat");GETSDL(wheelAxis,"GetJoystickAxis");
#undef GETSDL
    int n=0,index=0;uint32_t result=0,*ids=wheelIds(&n);
    for(int i=0;ids && i<n;i++){
        WheelGuid g=wheelGuid(ids[i]);char name[80]="SDLJoy_";
        for(int j=0;j<16;j++)sprintf(name+7+2*j,"%02x",g.bytes[j]);
        if(_strnicmp(name,wanted,39))continue;
        sprintf(name+39,"_%d",++index);
        if(!_stricmp(name,wanted)){result=ids[i];break;}
    }
    wheelFree(ids);return result;
}
// Display only. Read the same signed physical axis and calibration as the
// cabinet travel meter, without injecting input or changing table physics.
typedef struct {
    char device[128];
    int axis;
    double dead,scale,limit;
    uint32_t joystick;
    ULONGLONG retry;
} WheelPull;
static WheelPull parsePull(const char *mapping){
    WheelPull p={0};int code;char extra;
    if(!mapping || sscanf(mapping,"%127[^;];%d;P;%lf;%lf;%lf%c",p.device,&code,&p.dead,&p.scale,&p.limit,&extra)!=5 ||
       _strnicmp(p.device,"SDLJoy_",7) || code<512 || code>767 ||
       !(p.dead>=0 && p.dead<1 && isfinite(p.scale) && p.limit>=0 && p.limit<=1))
        return (WheelPull){0};
    p.axis=code-512;
    return p;
}
static int pullPosition(const WheelPull *p,int16_t raw){
    double signedPull=raw*(p->scale<0?-1.:1.)/32768.;
    double usable=fmax(0.,signedPull-p->dead)/(1.-p->dead);
    return (int)(1000.*fmin(1.,fmin(p->limit,usable)*fabs(p->scale))+.5);
}
static int readPull(WheelPull *p,const char *mainDevice,void *joy,ULONGLONG now){
    if(!p->device[0])return 0;
    if(_stricmp(mainDevice,p->device)){
        if(!p->joystick && now>=p->retry){
            p->joystick=findWheelDevice(p->device);
            p->retry=now+750;
        }
        joy=p->joystick?wheelJoy(p->joystick):NULL;
        if(!joy){p->joystick=0;return 0;}
    }
    return pullPosition(p,wheelAxis(joy,p->axis));
}
typedef struct {int code,sign,threshold;} WheelSignal;
static WheelSignal parseSignal(const char *s){
    WheelSignal sig={-1,0,0};int code;char dir;double level;
    if(sscanf(s,"%d",&code)!=1 || code<0 || code>767)return sig;
    if(code>=512){
        if(sscanf(s,"%d;%c;%lf",&code,&dir,&level)!=3 || (dir!='x' && dir!='o') || !(fabs(level)<=1))return sig;
        sig.sign=dir=='x'?-1:1;sig.threshold=(int)(fabs(level)*32767);
    }
    sig.code=code;return sig;
}
static bool pressed(void *joy,WheelSignal sig){
    static const int hats[]={8,2,1,4};
    int n=sig.code;
    if(n<0)return false;
    if(n<256)return wheelButton(joy,n);
    if(n<512)return (wheelHat(joy,(n-256)/4)&hats[n%4])!=0;
    return sig.sign*wheelAxis(joy,n-512)>sig.threshold;
}
static void applyMask(unsigned mask,unsigned shortcuts){
    unsigned edges=sampled?(mask & ~previousMask):0;
    if(sampled && mask==previousMask)return;
    previousMask=mask;sampled=true;
    if(edges & shortcuts & (1u<<5))showGameLabels=!showGameLabels; // L2
    if((edges & shortcuts & (1u<<18)) && !randomWheel())roomLog("Random unavailable. Open a list containing at least two games.");
    char value[32];sprintf(value,"%u %d",mask,showGameLabels);
    SetEnvironmentVariableA("DOCKALIGN_KEYS",value);
}

// Standalone 10.9 with a known layout only, on the player logic thread. VPX ignores
// OpenXR button mappings while pointing at the menu. End one-press placement
// through the normal calibration action, after the physical button is up.
// Never toggle an already stopped player or send input to a table.
static int alignmentSlot=-1;
static uintptr_t slotAction;
static bool waitingRelease;
#ifndef DOCKALIGN_TEST_ROOM
static uintptr_t heightActions[2];
static unsigned char heightHeld[2];
#endif
static void resetWheelStop(void){
    alignmentSlot=-1;slotAction=0;waitingRelease=false;
    SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
#ifndef DOCKALIGN_TEST_ROOM
    memset(heightActions,0,sizeof heightActions);
    memset(heightHeld,0,sizeof heightHeld);
#endif
    SetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API",NULL);
    SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
}
static bool canStopWheel(void){
#ifdef DOCKALIGN_TEST_ROOM
    return GetProcAddress(GetModuleHandleW(NULL),"testWheelStop") &&
           GetEnvironmentVariableA("TEST_FIRST_HEIGHT",NULL,0);
#else
    return true;
#endif
}
#ifndef DOCKALIGN_TEST_ROOM
static uintptr_t wheelAction(uintptr_t input,unsigned offset){
    uintptr_t actions[2],action;
    unsigned id,actual;
    if(!copyField(input+offset,&id,4) || id>=1024 ||
       !copyField(input+host.actions,actions,sizeof actions) || !actions[0] ||
       actions[1]<actions[0] || (actions[1]-actions[0])/8<=id ||
       !copyField(actions[0]+8*id,&action,8) || !action ||
       !copyField(action+host.actionId,&actual,4) || actual!=id)return 0;
    return action;
}
// A layout says where each value lives, not that this build still uses it the
// same way. Before the first use, check it against the running player: the
// games list must point back at its owner, the three VR actions must carry
// their own ids and the three functions must be code in the player image.
// Not ready is not a failure: the player and its UI appear during startup.
static bool hostConfirmed(void){
    if(hostChecked)return hostChecked>0;
    uintptr_t player=livePlayer(),ui=0,owner=0;
    if(!hostSource || !player || !copyField(player+host.liveUI,&ui,8) || !ui)return false;
    uintptr_t input=player+host.input;
    bool ok=copyField(ui+host.frontend+host.owner,&owner,8) && owner==ui &&
        wheelAction(input,host.viewUp) && wheelAction(input,host.viewDown) && wheelAction(input,host.centering) &&
        hostCall(host.select) && hostCall(host.newSlot) && hostCall(host.setSlot);
    hostChecked=ok?1:-1;
    if(!ok){
        hostSource=0;
        SetEnvironmentVariableA("DOCKALIGN_MENU_STOP_API",NULL);
        roomLog("Games list layout does not match the running VPX. Games list features are off. Table alignment is unaffected.");
    }else if(hostSource!=1)roomLog("Games list layout confirmed against the running VPX.");
    return ok;
}
// Record transitions only. This distinguishes missing VPX input from a
// placement lock and from a panel that moved without its overlay.
static void traceHeightButtons(void){
    uintptr_t vr=liveDevice();
    if(!vr)return;
    for(int i=0;i<2;i++){
        if(!heightActions[i])heightActions[i]=wheelAction(livePlayer()+host.input,i?host.viewDown:host.viewUp);
        unsigned char held,placing;
        if(!heightActions[i] || !copyField(heightActions[i]+host.pressed,&held,1) || held==heightHeld[i])continue;
        heightHeld[i]=held;
        if(held && copyField(vr+host.positioning,&placing,1)){
            char line[128];
            snprintf(line,sizeof line,"VPX height %s pressed. Positioning %s, cabinet follow %s.",
                     i?"down":"up",placing?"active":"off",getFollowHeight()?"on":"off");
            roomLog(line);
        }
    }
}
static bool pulseCalibration(uintptr_t player,bool start){
    typedef int (*NewSlot)(void*);
    typedef void (*SetSlot)(void*,int,bool);
    NewSlot newSlot=(NewSlot)hostCall(host.newSlot);
    SetSlot set=(SetSlot)hostCall(host.setSlot);
    uintptr_t action=wheelAction(player+host.input,host.centering);
    unsigned char held;
    if(!newSlot || !set || !action || !copyField(action+host.pressed,&held,1))return false;
    if(held){
        if(start)return false; // A physical press already owns the toggle.
        if(!waitingRelease)roomLog("Wheel placement complete. Release Align to enable height changes.");
        waitingRelease=true;return false;
    }
    if(slotAction!=action || alignmentSlot<0){
        alignmentSlot=newSlot((void*)action);
        slotAction=action;
    }
    if(alignmentSlot<0)return false;
    set((void*)action,alignmentSlot,true);
    set((void*)action,alignmentSlot,false);
    return true;
}
#else
static bool hostConfirmed(void){return hostSource!=0;}
static bool pulseCalibration(uintptr_t player,bool start){
    typedef bool (*TestPulse)(uintptr_t);
    TestPulse pulse=(TestPulse)GetProcAddress(GetModuleHandleW(NULL),start?"testWheelStart":"testWheelStop");
    return pulse && pulse(player);
}
#endif
// The layer asks for this when it restores the saved dock on return to the
// games list. A synthetic OpenXR thumbstick press is discarded whenever a
// controller ray rests on the panel, so start positioning through the same
// direct action used to end it. Wait for the panel and for a released button.
// The layer withdraws a request that VPX has not honored after two seconds.
static void startWheelPlacement(void){
    char request[32];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_MENU_START",request,sizeof request);
    if(!n || n>=sizeof request)return;
    ULONGLONG age=GetTickCount64()-strtoull(request,NULL,10);
    uintptr_t player=livePlayer(),vr=liveDevice();
    unsigned char enabled,interactive;
    if(age>3000 || !player || !vr || !copyField(vr+host.positioning,&enabled,1) ||
       !copyField(vr+host.interactive,&interactive,1) || enabled){
        SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
        roomLog("Saved wheel placement not started. Positioning already on, unavailable or request expired.");
        return;
    }
    if(interactive!=1 || !pulseCalibration(player,true))return;
    SetEnvironmentVariableA("DOCKALIGN_MENU_START",NULL);
    if(copyField(vr+host.positioning,&enabled,1) && enabled)
        roomLog("Wheel positioning started for the saved dock.");
    else roomLog("VPX did not start wheel positioning. Dock both controllers and align manually.");
}
static void finishWheelPlacement(void){
    char request[32];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_MENU_STOP",request,sizeof request);
    if(!n || n>=sizeof request)return;
    ULONGLONG age=GetTickCount64()-strtoull(request,NULL,10);
    if(age<120)return; // Allow the render thread to consume the grip pair.
    uintptr_t player=livePlayer(),vr=liveDevice();
    unsigned char enabled,interactive;
    if(age>15000 || !player || !vr || !copyField(vr+host.positioning,&enabled,1) ||
       !copyField(vr+host.interactive,&interactive,1) || interactive!=1 || enabled!=1){
        SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
        waitingRelease=false;
        roomLog("Wheel stop cleared. Positioning already off, unavailable or request expired.");
        return;
    }
    if(!pulseCalibration(player,false))return;
    SetEnvironmentVariableA("DOCKALIGN_MENU_STOP",NULL);
    waitingRelease=false;
    if(copyField(vr+host.positioning,&enabled,1) && !enabled)
        roomLog("Wheel positioning ended. Height adjustments enabled.");
    else roomLog("VPX did not end wheel positioning. Press Align again to exit positioning.");
}

// Only subscribed for a standalone image with a known layout. Its public API has
// no panel pose. Sample the applied height, including holds and custom bindings,
// independently of SDL discovery. Never write to the player or saved dock.
static bool havePanel;
static float baseY,lastOffset,lastWidth,lastRotation[4];
static void resetWheelHeight(void){
    havePanel=false;lastOffset=0;
    SetEnvironmentVariableA("DOCKALIGN_PANEL_DY",NULL);
}
static void updateWheelHeight(void){
    uintptr_t vr=liveDevice();
    // Matching PDB: interactive, reanchor, pose (quaternion then xyz),
    // pose valid, width and continuous controller positioning.
    unsigned char flags[2],valid,positioning;
    float pose[7],width;
    if(!vr || !copyField(vr+host.interactive,flags,1) || flags[0]!=1 ||
       !copyField(vr+host.reanchor,flags+1,1) || flags[1] ||
       !copyField(vr+host.poseValid,&valid,1) || valid!=1 ||
       !copyField(vr+host.positioning,&positioning,1) || positioning ||
       !copyField(vr+host.pose,pose,sizeof pose) || !isfinite(pose[5]) ||
       !copyField(vr+host.width,&width,4) || !isfinite(width) || width<=0){
        if(havePanel)resetWheelHeight();
        return;
    }
    if(!havePanel || width!=lastWidth || memcmp(lastRotation,pose,sizeof lastRotation) ||
       GetEnvironmentVariableA("DOCKALIGN_REBASE_HEIGHT",NULL,0)){
        SetEnvironmentVariableA("DOCKALIGN_REBASE_HEIGHT",NULL);
        resetWheelHeight();
        baseY=pose[5];lastWidth=width;memcpy(lastRotation,pose,sizeof lastRotation);
        havePanel=true;
    }
    float dy=pose[5]-baseY;
    if(!isfinite(dy) || dy==lastOffset)return;
    if(lastOffset==0 && dy!=0)roomLog("VPX games list height changed.");
    lastOffset=dy;
    char microns[32];snprintf(microns,sizeof microns,"%.0f",dy*1000000.);
    SetEnvironmentVariableA("DOCKALIGN_PANEL_DY",microns);
}
static void wheelFrame(unsigned id,void *ctx,void *data){
    (void)id;(void)ctx;(void)data;
    if(!menuRunning)return;
    if(hostConfirmed()){
#ifndef DOCKALIGN_TEST_ROOM
        traceHeightButtons();
#endif
        startWheelPlacement();
        finishWheelPlacement();
        updateWheelHeight();
    }
    static char previous[2048],device[128];
    static WheelSignal signals[22];
    static WheelPull pull;
    static unsigned shortcuts;
    static uint32_t joystick;
    static ULONGLONG retry;
    char config[2048];
    DWORD n=GetEnvironmentVariableA("DOCKALIGN_PANEL",config,sizeof config);
    if(!n || n>=sizeof config){if(sampled)resetWheelInput();return;}
    if(strcmp(previous,config)){
        publishPull(0);strcpy(previous,config);joystick=0;retry=0;sampled=false;
        char *cursor=NULL,*token=strtok_s(config,"|",&cursor);
        if(!token || strlen(token)>=sizeof device){previous[0]=0;return;}
        strcpy(device,token);
        token=strtok_s(NULL,"|",&cursor);shortcuts=token?strtoul(token,NULL,10):0;
        for(int i=0;i<22;i++){token=strtok_s(NULL,"|",&cursor);signals[i]=parseSignal(token?token:"");}
        pull=parsePull(strtok_s(NULL,"|",&cursor));
    }
    ULONGLONG now=GetTickCount64();
    if(!joystick && now>=retry){joystick=findWheelDevice(device);retry=now+750;}
    void *joy=joystick?wheelJoy(joystick):NULL;
    if(!joy){joystick=0;if(sampled)resetWheelInput();return;}
    unsigned mask=0;
    for(int i=0;i<22;i++)if(pressed(joy,signals[i]))mask|=1u<<i;
    publishPull(readPull(&pull,device,joy,now));
    if(strlen(device)>=31 && !_strnicmp(device+15,"be320000a0200000",16))publishStick(wheelAxis(joy,3),wheelAxis(joy,4));
    bool held=(mask&FAVORITE_BIT)!=0;
    int favorite=favoriteAction(held,sampled?(previousMask&FAVORITE_BIT)!=0:held,(shortcuts&FAVORITE_BIT)!=0,now);
    if(favorite==1 && !switchFavoritesFilter())roomLog("Favorites filter unavailable. The games list is not ready.");
    if(favorite==2)markFavorite();
    publishFavorite((shortcuts&FAVORITE_BIT)!=0,favorite==2?0:now);
    applyMask(mask,shortcuts);
}
