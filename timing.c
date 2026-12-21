/* Explicit Lua entry points. No loader callbacks, worker or frame hook. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <timeapi.h>

static SRWLOCK guard = SRWLOCK_INIT;
static LONG clients;

/* Lua calls begin(true). Leave the supplied true value at the top on
   success. Reporting zero results on failure requires no Lua ABI imports. */
__declspec(dllexport) int __cdecl CouncilTimingBegin(void *state) {
    int ok = 0;
    if (state == NULL) return 0;
    AcquireSRWLockExclusive(&guard);
    if (clients || timeBeginPeriod(1) == TIMERR_NOERROR) {
        ++clients;
        ok = 1;
    }
    ReleaseSRWLockExclusive(&guard);
    return ok;
}

__declspec(dllexport) int __cdecl CouncilTimingEnd(void *state) {
    (void)state;
    AcquireSRWLockExclusive(&guard);
    if (clients && --clients == 0) timeEndPeriod(1);
    ReleaseSRWLockExclusive(&guard);
    return 0;
}
