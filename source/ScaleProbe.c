#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdbool.h>
#include <stdio.h>
#include <math.h>
#include "NativeScale.h"
// Exercise production lookup, including repeated table changes in one process.
int wmain(int argc,wchar_t **argv){
    int bad=0;
    for(int i=1;i<argc;i++){
        if(!_wcsicmp(argv[i],L"-Ini") || !_wcsicmp(argv[i],L"-TableIni")){i++;continue;}
        SetEnvironmentVariableW(L"DOCKALIGN_TABLE",argv[i]);
        double width,span;
        if(!alignmentWidth(&width,&span)){puts("ERROR");bad++;continue;}
        printf("%.9f %.9f\n",width,span);
    }
    return bad?1:0;
}
