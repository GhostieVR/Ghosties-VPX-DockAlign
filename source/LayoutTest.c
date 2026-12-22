// Checks the PDB lookup in Layout.h against real VPX packages.
// Build as a console program with the same compiler as plugin.c:
//   gcc -Wall LayoutTest.c -o LayoutTest.exe
// LayoutTest <VPinballX_BGFX64.exe> [7267|7328|7447]  print the layout read from the
//                                            PDB beside it. With a build number,
//                                            require that build's built-in table.
// LayoutTest --cache <folder>                round trip and reject damaged files.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>
#include <stdbool.h>
#include <strsafe.h>
#define ROOM_LAYOUT_7267_HASH "6C80F993D207C48B817F23D52637EA7DC6894AAA9E0715B6D02B2F4C6C3D31A4"
#include "Layout.h"

static int fail(const char *what){printf("FAIL %s\n",what);return 1;}
int wmain(int argc,wchar_t **argv){
    static wchar_t file[32768],full[32768];
    char why[256];
    Layout layout={0},other={0};
    if(argc==3 && !wcscmp(argv[1],L"--cache")){
        StringCchPrintfW(file,32768,L"%ls\\layout-TEST.txt",argv[2]);
        writeLayoutFile(file,&layout7267);
        if(!readLayoutFile(file,&other) || memcmp(&other,&layout7267,sizeof other))return fail("cache round trip");
        if(layoutFor(L"C:\\missing\\VPinballX_BGFX64.exe","TEST",argv[2],&other,why,sizeof why)!=2)return fail("saved layout not used");
        if(layoutFor(L"C:\\missing\\VPinballX_BGFX64.exe",ROOM_LAYOUT_7267_HASH,NULL,&other,why,sizeof why)!=1 ||
           memcmp(&other,&layout7267,sizeof other))return fail("built-in 7267 layout");
        if(layoutFor(L"C:\\missing\\VPinballX_BGFX64.exe",STANDALONE_7328_HASH,NULL,&other,why,sizeof why)!=1 ||
           memcmp(&other,&layout7328,sizeof other))return fail("built-in 7328 layout");
        if(layoutFor(L"C:\\missing\\VPinballX_BGFX64.exe",STANDALONE_7447_HASH,NULL,&other,why,sizeof why)!=1 ||
           memcmp(&other,&layout7447,sizeof other))return fail("built-in 7447 layout");
        if(layoutFor(L"C:\\missing\\VPinballX_BGFX64.exe","NONE",argv[2],&other,why,sizeof why) || !why[0])
            return fail("missing PDB accepted");
        // Damaged, truncated, reordered and older-format files must all be refused.
        const char *bad[]={
            "DockAlign layout 1\ng_pplayer 1\n",
            LAYOUT_HEADER "\ng_pplayer 186bcb8\nSetSelectedIndex 664010\n",
            LAYOUT_HEADER "\nSetSelectedIndex 664010\ng_pplayer 186bcb8\n",
            LAYOUT_HEADER "\ng_pplayer zz\n",
            ""};
        for(int i=0;i<5;i++){
            FILE *f=_wfopen(file,L"w");
            if(!f)return fail("write");
            fputs(bad[i],f);fclose(f);
            if(readLayoutFile(file,&other))return fail("damaged cache accepted");
        }
        // A complete file with one renamed key.
        writeLayoutFile(file,&layout7267);
        FILE *f=_wfopen(file,L"rb");
        char text[4096];size_t n=fread(text,1,sizeof text-1,f);fclose(f);text[n]=0;
        char *key=strstr(text,"VRDevice.m_roomYaw");
        if(!key)return fail("key missing");
        key[9]='n';
        f=_wfopen(file,L"wb");fwrite(text,1,n,f);fclose(f);
        if(readLayoutFile(file,&other))return fail("renamed key accepted");
        DeleteFileW(file);
        puts("PASS layout cache round trip, built-in 7267, 7328 and 7447 tables and five damaged files refused");
        return 0;
    }
    if(argc<2)return fail("usage");
    if(!GetFullPathNameW(argv[1],32768,full,NULL))return fail("path");
    if(!resolveLayout(full,&layout,why,sizeof why)){printf("UNAVAILABLE %s\n",why);return 2;}
    const uint32_t *fields=(const uint32_t*)&layout;
    for(size_t i=0;i<LAYOUT_FIELDS;i++)printf("%-52s %x\n",layoutKeys[i],fields[i]);
    printf("Edition: %s\n",editorEdition(full)?"editor":"standalone");
    if(argc>2 && (!wcscmp(argv[2],L"7267") || !wcscmp(argv[2],L"7328") || !wcscmp(argv[2],L"7447"))){
        const Layout *builtIn=!wcscmp(argv[2],L"7447")?&layout7447:!wcscmp(argv[2],L"7328")?&layout7328:&layout7267;
        if(memcmp(&layout,builtIn,sizeof layout))return fail("PDB lookup differs from the built-in table");
        printf("PASS PDB lookup reproduces the built-in %ls table\n",argv[2]);
    }
    return 0;
}
