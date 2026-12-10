// Standalone unit checks. No VPX process or installed settings are needed.
#define DOCKALIGN_TEST_ROOM
#include "plugin.c"
#include <assert.h>
int main(void){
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
