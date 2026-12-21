/* Focus-only layout switching within this process. No global input hook,
   synthetic keystrokes, language installation or system preference writes. */
#define WIN32_LEAN_AND_MEAN
#define _WIN32_WINNT 0x0601
#include <windows.h>

#ifdef COUNCIL_TEST
#define LOCAL __declspec(dllexport)
#else
#define LOCAL static
#endif

static WORD language(HKL h) {
    return PRIMARYLANGID(LOWORD((ULONG_PTR)h));
}

/* Keep the complete handle, including variant/device ID, in Windows list order.
   An IME's internal Latin mode still has a Chinese input language. */
LOCAL HKL ChooseEnglish(HKL current, HKL const *items, int count) {
    int i;
    if (language(current) != LANG_CHINESE) return NULL;
    for (i=0; i<count; ++i)
        if (language(items[i]) == LANG_ENGLISH) return items[i];
    return NULL;
}

static DWORD gameThread(HWND w) {
    DWORD pid=0;
    DWORD thread;
    if (!w || w!=GetForegroundWindow() || IsIconic(w) || !IsWindowVisible(w)) return 0;
    thread=GetWindowThreadProcessId(w,&pid);
    if (pid!=GetCurrentProcessId() || (GetWindowLongPtrW(w,GWL_EXSTYLE)&WS_EX_TOOLWINDOW)) return 0;
    return thread;
}

static void requestEnglish(HWND w) {
    DWORD tid=gameThread(w);
    HKL now,desired,*items;
    int n;
    if (!tid) return;
    now=GetKeyboardLayout(tid);
    if (language(now)!=LANG_CHINESE) return;
    n=GetKeyboardLayoutList(0,NULL);
    if (n<=0) return;
    items=(HKL*)HeapAlloc(GetProcessHeap(),0,(SIZE_T)n*sizeof(HKL));
    if (!items) return;
    desired=ChooseEnglish(now,items,GetKeyboardLayoutList(n,items));
    HeapFree(GetProcessHeap(),0,items);
    if (desired && tid==gameThread(w) && GetKeyboardLayout(tid)==now)
        PostMessageW(w,WM_INPUTLANGCHANGEREQUEST,0,(LPARAM)desired);
}

/* Out-of-context notifications arrive on this private message-loop thread.
   Filter by our PID at registration and recheck ownership at dispatch. */
#define FOCUS_NOTICE (WM_APP+79)
static void CALLBACK onForeground(HWINEVENTHOOK eventHook,DWORD event,HWND w,
                                 LONG object,LONG child,DWORD sender,DWORD stamp) {
    (void)eventHook; (void)object; (void)child; (void)sender; (void)stamp;
    if (event==EVENT_SYSTEM_FOREGROUND && w)
        PostThreadMessageW(GetCurrentThreadId(),FOCUS_NOTICE,(WPARAM)w,0);
}

typedef struct {
    HMODULE module;
    HANDLE stop;
} Listener;
static SRWLOCK startup=SRWLOCK_INIT;
static HANDLE stopSignal;
static LONG users;

static DWORD WINAPI listenForGame(void *arg) {
    Listener *ctx=(Listener*)arg;
    HANDLE stop=ctx->stop;
    HMODULE module=ctx->module;
    HWND recent;
    HWINEVENTHOOK hook;
    MSG msg;
    DWORD delay;
    HeapFree(GetProcessHeap(),0,ctx);
    PeekMessageW(&msg,NULL,0,0,PM_NOREMOVE);
    hook=SetWinEventHook(EVENT_SYSTEM_FOREGROUND,EVENT_SYSTEM_FOREGROUND,NULL,
                         onForeground,GetCurrentProcessId(),0,WINEVENT_OUTOFCONTEXT);
    recent=GetForegroundWindow();
    if (WaitForSingleObject(stop,0)!=WAIT_OBJECT_0) requestEnglish(recent);
    delay=90;
    for (;;) {
        DWORD result=MsgWaitForMultipleObjectsEx(1,&stop,delay,QS_ALLINPUT,MWMO_INPUTAVAILABLE);
        if (result==WAIT_TIMEOUT) {
            /* One delayed check for the input profile restored by Windows
               during activation. No polling between focus transitions. */
            requestEnglish(recent);
            delay=INFINITE;
            if (!hook) break;
        } else if (result==WAIT_OBJECT_0+1) {
            while (PeekMessageW(&msg,NULL,0,0,PM_REMOVE)) {
                if (msg.message==WM_QUIT) goto finished;
                if (!msg.hwnd && msg.message==FOCUS_NOTICE) {
                    recent=(HWND)msg.wParam;
                    if (gameThread(recent)) {
                        requestEnglish(recent);
                        delay=90;
                    }
                } else DispatchMessageW(&msg);
            }
        } else break;
    }
finished:
    if (hook) UnhookWinEvent(hook);
    CloseHandle(stop);
    FreeLibraryAndExitThread(module,0);
}

static int launchListener(void) {
    HANDLE process=GetCurrentProcess(),thread;
    Listener *ctx=(Listener*)HeapAlloc(GetProcessHeap(),HEAP_ZERO_MEMORY,sizeof(*ctx));
    if (!ctx) return 0;
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,(LPCWSTR)&startup,&ctx->module))
        goto failed;
    stopSignal=CreateEventW(NULL,TRUE,FALSE,NULL);
    if (!stopSignal || !DuplicateHandle(process,stopSignal,process,&ctx->stop,SYNCHRONIZE,FALSE,0))
        goto failed;
    thread=CreateThread(NULL,0,listenForGame,ctx,0,NULL);
    if (!thread) goto failed;
    CloseHandle(thread);
    return 1;
failed:
    if (stopSignal) CloseHandle(stopSignal);
    stopSignal=NULL;
    if (ctx->stop) CloseHandle(ctx->stop);
    if (ctx->module) FreeLibrary(ctx->module);
    HeapFree(GetProcessHeap(),0,ctx);
    return 0;
}

__declspec(dllexport) int __cdecl CouncilKeyboardBegin(void *state) {
    int ok=0;
    if (!state) return 0;
    AcquireSRWLockExclusive(&startup);
    if (users || launchListener()) { ++users; ok=1; }
    ReleaseSRWLockExclusive(&startup);
    return ok;
}
__declspec(dllexport) int __cdecl CouncilKeyboardEnd(void *state) {
    (void)state;
    AcquireSRWLockExclusive(&startup);
    if (users && --users==0) {
        SetEvent(stopSignal);
        CloseHandle(stopSignal);
        stopSignal=NULL;
    }
    ReleaseSRWLockExclusive(&startup);
    return 0;
}
