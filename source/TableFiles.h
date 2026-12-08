#pragma once
#include <wincrypt.h>

// Same key as TableKey in Tables.cs. Never derive a destination from a display name.
static bool tableFile(wchar_t *out,const wchar_t *suffix){
    static wchar_t raw[32768],full[32768],upper[32768];
    static char utf[131072];
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_TABLE",raw,32768);
    if(!n || n>=32768 || !(n=GetFullPathNameW(raw,32768,full,NULL)) || n>=32768 ||
       n<5 || _wcsicmp(full+n-4,L".vpx"))return false;
    if(!LCMapStringEx(LOCALE_NAME_INVARIANT,LCMAP_UPPERCASE,full,-1,upper,32768,NULL,NULL,0))return false;
    int bytes=WideCharToMultiByte(CP_UTF8,WC_ERR_INVALID_CHARS,upper,-1,utf,sizeof utf,NULL,NULL);
    if(bytes<2)return false;
    HCRYPTPROV provider=0; HCRYPTHASH hash=0;
    BYTE digest[32]; DWORD size=sizeof digest;
    if(!CryptAcquireContextW(&provider,NULL,NULL,PROV_RSA_AES,CRYPT_VERIFYCONTEXT))return false;
    bool ok=CryptCreateHash(provider,CALG_SHA_256,0,0,&hash) &&
        CryptHashData(hash,(BYTE*)utf,bytes-1,0) && CryptGetHashParam(hash,HP_HASHVAL,digest,&size,0);
    if(hash)CryptDestroyHash(hash);
    CryptReleaseContext(provider,0);
    if(!ok)return false;
    wchar_t name[100]=L"table-";
    for(int i=0;i<16;i++)swprintf(name+6+i*2,3,L"%02X",digest[i]);
    wcscat(name,suffix);
    siblingPath(out,profilePath,name);
    return *out!=0;
}
static wchar_t motionTable[32768];
static bool changedTable(void){
    static wchar_t current[32768];
    DWORD n=GetEnvironmentVariableW(L"DOCKALIGN_TABLE",current,32768);
    if(!n || n>=32768)current[0]=0;
    if(!wcscmp(current,motionTable))return false;
    wcscpy(motionTable,current);
    return true;
}
static void rememberTable(void){
    static wchar_t path[32768],full[32768];
    static char utf[131072];
    if(!tableFile(path,L".recent"))return;
    DWORD n=GetFullPathNameW(motionTable,32768,full,NULL);
    if(!n || n>=32768 || GetFileAttributesW(full)==INVALID_FILE_ATTRIBUTES)return;
    int bytes=WideCharToMultiByte(CP_UTF8,0,full,-1,utf,sizeof utf,NULL,NULL);
    if(bytes<2)return;
    FILE *f=_wfopen(path,L"wb");
    if(f){fwrite(utf,1,bytes-1,f);fclose(f);}
}
