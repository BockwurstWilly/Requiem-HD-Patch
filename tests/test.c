#include <windows.h>
static HMODULE mapped;
#define GAME_MODULE mapped
#include "../src/dinput/reqfix_dinput.c"
#include <assert.h>
#include <string.h>
static int consumed, swaps;
static UINT next_msg=WM_MOUSEMOVE;
static BOOL WINAPI fake_peek(LPMSG m, HWND w, UINT lo, UINT hi, UINT flags)
{
    ++consumed;
    m->message=next_msg;
    SetLastError(123);
    return next_msg!=0;
}
static void WINAPI fake_swap(DWORD interval) { ++swaps; }
static void exercise(BOOL enabled, BOOL log, BOOL glide)
{
    MSG m={0};
    int i,frame;
    BOOL result;
    LONGLONG start=qpc_now(), delay=(qpc_freq.QuadPart+499)/500;
    assert(!!mouse_log==log && budget_enabled==enabled);
    if(!glide){
        assert(!loop_peek && !real_swap && !real_pending && !real_lfb_lock && !real_lfb_unlock);
        return;
    }
    assert(!!loop_peek==(enabled||log) && !!real_swap==(enabled||log));
    assert(!!real_pending==log && !!real_lfb_lock==log && !!real_lfb_unlock==log);
    if(!loop_peek) return;
    loop_peek=fake_peek;
    real_swap=fake_swap;
    for(frame=0;frame<3;++frame){
        consumed=0;
        next_msg=WM_MOUSEMOVE;
        for(i=0;i<3;i++)
            assert(pump_peek(&m,NULL,0,0,PM_REMOVE,start+i));
        assert(pump_peek(&m,NULL,0,0,PM_REMOVE,start+delay-1));
        next_msg=WM_KEYDOWN;
        result=pump_peek(&m,NULL,0,0,PM_REMOVE,start+delay);
        assert(result==!enabled && consumed==(enabled?4:5));
        if(enabled) assert(pump_peek(&m,NULL,0,0,PM_REMOVE,start+delay+1));
        assert(m.message==WM_KEYDOWN && consumed==5 && GetLastError()==123);
        Hook_grBufferSwap(0);
        assert(!budget.start && !budget.finished && !ls.calls);
    }
    assert(swaps==3 && yields==(enabled && log ? 3u:0u));
    next_msg=0;
    assert(!pump_peek(&m,NULL,0,0,PM_REMOVE,start));
    next_msg=WM_MOUSEMOVE;
    for(i=0;i<5;i++) assert(pump_peek(&m,NULL,0,0,PM_REMOVE,start+i*delay));
    if(!log) assert(!ls.calls && !ft_frames && !ft_last_swap);
}
int wmain(int argc,WCHAR **argv)
{
    HANDLE file, image;
    FILE *f;
    char row[1024];
    assert(argc==5);
    file=CreateFileW(argv[1],GENERIC_READ,FILE_SHARE_READ,NULL,OPEN_EXISTING,0,NULL);
    assert(file!=INVALID_HANDLE_VALUE);
    image=CreateFileMappingW(file,NULL,PAGE_READONLY|SEC_IMAGE_NO_EXECUTE,0,0,NULL);
    assert(image);
    mapped=(HMODULE)MapViewOfFile(image,FILE_MAP_READ,0,0,0);
    assert(mapped);
    load_settings();
    init_engine(argv[1]);
    exercise(_wtoi(argv[2]),_wtoi(argv[3]),_wtoi(argv[4]));
    if(mouse_log) { fclose(mouse_log); mouse_log=NULL; }
    UnmapViewOfFile(mapped);
    CloseHandle(image);
    CloseHandle(file);
    f=tmpfile();
    assert(f);
    mouse_log=f;
    ZeroMemory(&ls,sizeof(ls));
    qpc_freq.QuadPart=1000;
    qpc_start.QuadPart=0;
    ls.pending_end=1016;
    record_peek(1017,1018,TRUE,WM_MOUSEMOVE);
    record_peek(1030,1032,TRUE,WM_INPUT);
    record_peek(1040,1041,TRUE,WM_KEYDOWN);
    record_peek(1050,1051,FALSE,0);
    ls.direct_ticks=3;ls.direct_calls=1;
    loop_report(1000,1058,1060);
    assert(!ls.calls && !ls.peek_ticks && !ls.first && !ls.direct_ticks);
    loop_report(1060,1076,1077);
    rewind(f);
    assert(fgets(row,sizeof(row),f));
    puts(row);
    assert(strstr(row,"frame=60.000 pending=16.000 pump=34.000 peek=5.000 direct=3.000 swap=2.000"));
    assert(strstr(row,"calls=4 move=1 input=1 other=1 empty=1 polls=1"));
    assert(!fgets(row,sizeof(row),f));
    fclose(f);
    mouse_log=NULL;
    return 0;
}
