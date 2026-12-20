/* The caller offset is verified only for this German Glide build, including
   the byte-identical RequiemGlide.exe. Do not assume it applies to D3D. */
#include <intrin.h>
static BOOL supported_glide(const WCHAR *path)
{
    static const BYTE known[32] = {
        0x3d,0x87,0xfa,0x31,0x8a,0x53,0xb1,0xd6,0x58,0xe9,0x9e,0xc4,0x12,0xc3,0x3b,0xcc,
        0xa0,0x1e,0xec,0x5a,0x66,0x56,0x46,0x35,0x98,0x82,0xf6,0x71,0xb2,0xb5,0x3d,0x65
    };
    BYTE buf[8192], digest[32];
    HCRYPTPROV provider = 0;
    HCRYPTHASH hash = 0;
    DWORD n, size = sizeof(digest);
    BOOL ok = FALSE;
    HANDLE file = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    if (file == INVALID_HANDLE_VALUE) return FALSE;
    if (!CryptAcquireContextW(&provider, NULL, NULL, PROV_RSA_AES, CRYPT_VERIFYCONTEXT) ||
        !CryptCreateHash(provider, CALG_SHA_256, 0, 0, &hash)) goto done;
    for (;;) {
        if (!ReadFile(file, buf, sizeof(buf), &n, NULL)) goto done;
        if (!n) break;
        if (!CryptHashData(hash, buf, n, 0)) goto done;
    }
    ok = CryptGetHashParam(hash, HP_HASHVAL, digest, &size, 0) &&
         size == sizeof(known) && !memcmp(digest, known, size);
done:
    if (hash) CryptDestroyHash(hash);
    if (provider) CryptReleaseContext(provider, 0);
    CloseHandle(file);
    return ok;
}

static BOOL budget_enabled;
static struct {
    LONGLONG start;
    unsigned moves;
    BOOL last_move, finished;
} budget;
typedef BOOL (WINAPI *LoopPeekFn)(LPMSG,HWND,UINT,UINT,UINT);
static LoopPeekFn loop_peek;
typedef struct {
    LONGLONG first, empty, peek_ticks, direct_ticks, pending_end;
    unsigned calls, moved, input, other, empty_count, direct_calls;
} LoopSample;
static LoopSample ls;
static DWORD loop_owner;
static unsigned yields;

static void record_peek(LONGLONG before,LONGLONG after,BOOL found,UINT msg)
{
    if (!ls.first) ls.first=before;
    ls.peek_ticks+=after-before;
    ++ls.calls;
    if (!found) {ls.empty=after; ++ls.empty_count;}
    else if (msg==WM_MOUSEMOVE) ++ls.moved;
    else if (msg==WM_INPUT) ++ls.input;
    else ++ls.other;
}

static BOOL pump_peek(LPMSG m,HWND w,UINT lo,UINT hi,UINT flags,LONGLONG before)
{
    BOOL ok;
    DWORD error;
    /* End this pump pass after a burst. Leave the next queued message untouched. */
    if (budget_enabled && !budget.finished && budget.moves>=3 && budget.last_move &&
        flags==PM_REMOVE && !w && !lo && !hi && qpc_ms(before-budget.start)>=2.0) {
        budget.finished=TRUE;
        if (mouse_log) {
            ++yields;
            ls.empty=before;
            ++ls.empty_count;
        }
        return FALSE;
    }
    ok=loop_peek(m,w,lo,hi,flags);
    error=GetLastError();
    if (budget_enabled && !budget.finished) {
        if (!budget.start) budget.start=before;
        budget.last_move=ok && m->message==WM_MOUSEMOVE;
        if (budget.last_move) ++budget.moves;
        if (!ok) budget.finished=TRUE;
    }
    if (mouse_log) record_peek(before,qpc_now(),ok,ok?m->message:0);
    SetLastError(error);
    return ok;
}

static BOOL WINAPI game_peek(LPMSG m,HWND w,UINT lo,UINT hi,UINT flags)
{
    if ((DWORD)_ReturnAddress()-(DWORD)GAME_MODULE!=0x5A706 ||
        (!mouse_log && (!budget_enabled || budget.finished)))
        return loop_peek(m,w,lo,hi,flags);
    if (mouse_log && !loop_owner) loop_owner=GetCurrentThreadId();
    return pump_peek(m,w,lo,hi,flags,qpc_now());
}

static void loop_report(LONGLONG previous,LONGLONG enter,LONGLONG end)
{
    static unsigned seq;
    ++seq;
    if (previous && (qpc_ms(end-previous)>25.0 || seq%60==0)) {
        fprintf(mouse_log,"# loop t=%.3f frame=%.3f pending=%.3f pump=%.3f peek=%.3f direct=%.3f swap=%.3f calls=%u move=%u input=%u other=%u empty=%u polls=%u yields=%u\n",
            qpc_ms(end-qpc_start.QuadPart),qpc_ms(end-previous),
            ls.pending_end>=previous?qpc_ms(ls.pending_end-previous):-1.0,
            ls.first && ls.empty>=ls.first?qpc_ms(ls.empty-ls.first):-1.0,
            qpc_ms(ls.peek_ticks),qpc_ms(ls.direct_ticks),qpc_ms(end-enter),
            ls.calls,ls.moved,ls.input,ls.other,ls.empty_count,ls.direct_calls,yields);
    }
    ZeroMemory(&ls,sizeof(ls));
}
