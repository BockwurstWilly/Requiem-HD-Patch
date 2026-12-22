/*
 * Requiem: Avenging Angel - dinput.dll proxy (3DFX.exe and D3D.exe)
 *
 * 1. Timer: the game measures frame times with timeGetTime() but never raises
 *    the timer resolution. Since Windows 10 2004 the resolution is per process,
 *    so it runs on the default ~15.6 ms tick. We request 1 ms once.
 *
 * 2. Mouse look: the game turns by (mouse counts x slider) degrees, slider 0..1.
 *    One count is 0.5 deg at the default slider - made for ~400 DPI mice. Modern
 *    mice report 4x+ the counts, so look is far too fast and coarse, and the only
 *    way down is the slider's 0 position, which disables mouse look entirely.
 *    The look code's reads of the slider value are redirected to a copy scaled
 *    by [Mouse] LookScale, refreshed on every mouse poll.
 *
 * 2b. Raw mouse: on current Windows a non-exclusive DirectInput mouse reports
 *    the accelerated, pixel-rounded cursor motion ("enhance pointer precision"):
 *    slow movements are swallowed completely, fast ones amplified. The deltas the
 *    game sees are replaced with Raw Input counts (exact sensor counts, no
 *    acceleration). Buttons and wheel still come from DirectInput.
 *
 * 3. Menu cursor: menus clip the Windows cursor to the 640x480 game area while
 *    dgVoodoo scales the picture up to the monitor, so the cursor crosses the menu
 *    several times faster than on the desktop. While the game is foreground and
 *    not polling DirectInput (= a menu is open), a low-level mouse hook slows the
 *    cursor down by [Mouse] MenuCursorScale (auto = desktop speed).
 *
 * 4. Startup focus: if keyboard/mouse cannot be acquired because the window is not in front,
 *    bring it forward and retry instead of letting the game quit with an error box.
 *
 * 5. Subtitles: speech the original plays as audio only (off-screen comments, announcements,
 *    lines started without "wait") gets its Sound.txt text shown as well. See patch_subtitles().
 *
 * Settings: reqfix.ini in the game folder. Diagnostics: if reqfix_debug.txt
 * exists, mouse polls are logged to reqfix_mouse.log.
 *
 * 6. [Engine] MouseBudget=1 enables the 2 ms Glide pump budget independently
 * of the diagnostic marker. Build x86 with build.cmd.
 */
#include <windows.h>
#include <wincrypt.h>
#include <mmsystem.h>
#include <stdio.h>
#include <stdlib.h>
#include "probe.h"

typedef HRESULT (WINAPI *DirectInputCreateA_t)(HINSTANCE, DWORD, void **, void *);
typedef HRESULT (STDMETHODCALLTYPE *CreateDevice_t)(void *self, REFGUID guid, void **device, void *outer);
typedef HRESULT (STDMETHODCALLTYPE *GetDeviceState_t)(void *self, DWORD size, void *data);
typedef HRESULT (STDMETHODCALLTYPE *Acquire_t)(void *self);
typedef HRESULT (STDMETHODCALLTYPE *SetCooperativeLevel_t)(void *self, HWND hwnd, DWORD flags);

#define VT_ACQUIRE             7
#define VT_SETCOOPERATIVELEVEL 13
#define DI_OK                  0
#define DIERR_OTHERAPPHASPRIO_ ((HRESULT)0x80070005L) /* E_ACCESSDENIED */

/* IDirectInputA / IDirectInputDeviceA vtable slots */
#define VT_CREATEDEVICE   3
#define VT_GETDEVICESTATE 9

/* A mouse poll younger than this means gameplay (DirectInput) owns the mouse */
#define INGAME_POLL_MS 250

static const GUID GUID_SysMouse_ = { 0x6F1D2B60, 0xD5A0, 0x11CF, { 0xBF, 0xC7, 0x44, 0x45, 0x53, 0x54, 0x00, 0x00 } };

static HINSTANCE self_module;
static HMODULE real_dinput;
static DirectInputCreateA_t real_create;
static CreateDevice_t real_create_device;
static GetDeviceState_t real_get_state;
static Acquire_t real_acquire;
static SetCooperativeLevel_t real_set_coop;
static HWND coop_window;

static float look_scale = 0.25f;
static float menu_scale;          /* 0 = off */
static BOOL menu_scale_auto = TRUE;
static float *game_sens;          /* the slider value inside the exe */
static float scaled_sens;         /* what the look code reads instead */
static volatile LONG last_poll_ms;

static BOOL raw_mouse = TRUE;     /* [Mouse] RawInput */
static BOOL subtitles_all = TRUE; /* [Subtitles] AllSpeech */
static volatile LONG raw_active;  /* raw input registered and only relative motion seen */
static volatile LONG raw_dx, raw_dy;
static volatile LONG raw_rel_events, raw_abs_events;

static FILE *mouse_log;
static BOOL budget_requested;
static unsigned log_lines;
static LARGE_INTEGER qpc_freq, qpc_start;

static void game_dir_file(char *path, const char *name)
{
    char *slash;

    GetModuleFileNameA(NULL, path, MAX_PATH);
    slash = strrchr(path, '\\');
    lstrcpyA(slash ? slash + 1 : path, name);
}

static void load_settings(void)
{
    char ini[MAX_PATH], buf[32];

    game_dir_file(ini, "reqfix.ini");
    budget_requested = GetPrivateProfileIntA("Engine", "MouseBudget", 0, ini) == 1;
    GetPrivateProfileStringA("Mouse", "LookScale", "0.25", buf, sizeof(buf), ini);
    look_scale = (float)atof(buf);
    if (look_scale <= 0.0f)
        look_scale = 1.0f;
    GetPrivateProfileStringA("Mouse", "MenuCursorScale", "0", buf, sizeof(buf), ini);
    menu_scale_auto = lstrcmpiA(buf, "auto") == 0;
    menu_scale = menu_scale_auto ? 1.0f : (float)atof(buf);
    raw_mouse = GetPrivateProfileIntA("Mouse", "RawInput", 1, ini) != 0;
    subtitles_all = GetPrivateProfileIntA("Subtitles", "AllSpeech", 1, ini) != 0;
}

static BOOL load_real(void)
{
    char path[MAX_PATH];
    UINT len;

    if (real_create)
        return TRUE;
    len = GetSystemDirectoryA(path, MAX_PATH - 12);
    if (len == 0 || len >= MAX_PATH - 12)
        return FALSE;
    lstrcatA(path, "\\dinput.dll");
    real_dinput = LoadLibraryA(path);
    if (!real_dinput)
        return FALSE;
    real_create = (DirectInputCreateA_t)GetProcAddress(real_dinput, "DirectInputCreateA");
    return real_create != NULL;
}

static void *patch_vtable(void *obj, int slot, void *hook)
{
    void **vtbl = *(void ***)obj;
    void *orig = vtbl[slot];
    DWORD old;

    if (orig == hook)
        return NULL;
    if (VirtualProtect(&vtbl[slot], sizeof(void *), PAGE_EXECUTE_READWRITE, &old)) {
        vtbl[slot] = hook;
        VirtualProtect(&vtbl[slot], sizeof(void *), old, &old);
    }
    return orig;
}

#ifndef GAME_MODULE /* tests point this at a mapped exe */
#define GAME_MODULE GetModuleHandleA(NULL)
#endif

static BYTE *code_range(DWORD *size)
{
    BYTE *base = (BYTE *)GAME_MODULE;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);

    *size = nt->OptionalHeader.SizeOfCode;
    return base + nt->OptionalHeader.BaseOfCode;
}

/*
 * Find the look code by its shape:
 *   mov eax,[lX]; mov ecx,[lY]; mov [ebp-40h],eax; mov dl,[..]; mov [ebp-28h],ecx; fld dword [SENS]
 * then point every "fld/fmul dword [SENS]" at scaled_sens. The slider code uses
 * mov/fstp forms and keeps working on the real value.
 */
static void patch_look_sensitivity(void)
{
    DWORD size, i, patched = 0, old;
    BYTE *code = code_range(&size);
    float **ref;

    for (i = 0; i + 29 < size; i++) {
        BYTE *p = code + i;
        if (p[0] == 0xA1 && p[5] == 0x8B && p[6] == 0x0D && p[11] == 0x89 && p[12] == 0x45 && p[13] == 0xC0 &&
            p[14] == 0x8A && p[15] == 0x15 && p[20] == 0x89 && p[21] == 0x4D && p[22] == 0xD8 &&
            p[23] == 0xD9 && p[24] == 0x05) {
            game_sens = *(float **)(p + 25);
            break;
        }
    }
    if (!game_sens || IsBadReadPtr(game_sens, sizeof(float)))
        return;
    scaled_sens = *game_sens * look_scale;
    for (i = 0; i + 6 < size; i++) {
        BYTE *p = code + i;
        if (((p[0] == 0xD9 && p[1] == 0x05) || (p[0] == 0xD8 && p[1] == 0x0D)) && *(float **)(p + 2) == game_sens) {
            ref = (float **)(p + 2);
            if (VirtualProtect(ref, sizeof(*ref), PAGE_EXECUTE_READWRITE, &old)) {
                *ref = &scaled_sens;
                VirtualProtect(ref, sizeof(*ref), old, &old);
                patched++;
            }
        }
    }
    if (mouse_log) {
        fprintf(mouse_log, "# sens var %p, %lu look sites patched, LookScale %.3f\n", (void *)game_sens, patched, look_scale);
        fflush(mouse_log);
    }
}

/* ---- subtitles -------------------------------------------------------------- */

/*
 * Only the script "speak" command shows a line's text, and only if its optional third argument
 * is absent or 1. Everything else that plays speech - 2D voice-overs (Malachi's comments,
 * loudspeakers), lines the scripts start without "wait", AI talk - never shows text, even with
 * "text on screen" on. The three sound start functions are detoured: when a dialogue sound
 * (Sound.txt flag 1, an .mp3 voice file with a description) really starts, its text is shown
 * through the game's own subtitle function. A line already shown by the speak command is just
 * shown again by the game right after (same text). Lower-priority lines (Sound.txt column A-D)
 * never cut off a higher-priority text that is still on screen.
 */
typedef int (__fastcall *Play2D_t)(void *mgr, void *edx, DWORD idx, DWORD flags);
typedef int (__fastcall *Play3D_t)(void *mgr, void *edx, DWORD idx, DWORD x, DWORD y, DWORD z, DWORD flags);
typedef int (__fastcall *Play3DEx_t)(void *mgr, void *edx, DWORD idx, DWORD x, DWORD y, DWORD z, DWORD flags, DWORD extra);
typedef void (__fastcall *ShowText_t)(void *hud, void *edx, const char *text, DWORD ms, DWORD top);

static Play2D_t real_play2d;
static Play3D_t real_play3d;
static Play3DEx_t real_play3d_ex;
static ShowText_t show_text;
static void **sub_hud;              /* game's subtitle/HUD object pointer */
static DWORD *sub_options;          /* option flags, 0x40000 = text on screen */
static char **sub_desc, **sub_file; /* per sound: description, file name */
static DWORD *sub_len;              /* per sound: length in ms */
static BYTE *sub_flags, *sub_prio;  /* per sound: 0x40 = dialogue; priority 0..3 (stride 2) */
static int sub_count;
static DWORD sub_until, sub_cur_prio;

static BYTE *find_pattern(BYTE *from, BYTE *end, const char *pat, const char *mask)
{
    size_t n = strlen(mask), i;

    for (; from + n <= end; from++) {
        for (i = 0; i < n && (mask[i] == '?' || from[i] == (BYTE)pat[i]); i++)
            ;
        if (i == n)
            return from;
    }
    return NULL;
}

static void *rel_target(BYTE *call) /* E8/E9 rel32 */
{
    return call + 5 + *(LONG *)(call + 1);
}

/* Detour a function whose first 5 bytes are whole instructions without relative operands. */
static void *detour(BYTE *fn, void *hook)
{
    BYTE *tramp = VirtualAlloc(NULL, 16, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    DWORD old;

    if (!tramp || !VirtualProtect(fn, 5, PAGE_EXECUTE_READWRITE, &old))
        return NULL;
    memcpy(tramp, fn, 5);
    tramp[5] = 0xE9;
    *(LONG *)(tramp + 6) = (LONG)(fn + 5) - (LONG)(tramp + 10);
    fn[0] = 0xE9;
    *(LONG *)(fn + 1) = (LONG)hook - (LONG)(fn + 5);
    VirtualProtect(fn, 5, old, &old);
    FlushInstructionCache(GetCurrentProcess(), fn, 5);
    return tramp;
}

static BOOL is_voice_file(const char *name)
{
    size_t n = name ? strlen(name) : 0;

    return n > 4 && lstrcmpiA(name + n - 4, ".mp3") == 0;
}

static void speech_started(DWORD idx_arg, int voice, const char *how)
{
    short idx = (short)idx_arg;
    const char *text, *skip = NULL;
    DWORD now, ms, prio;

    if (idx < 0 || idx >= sub_count)
        return;
    if (!(sub_flags[idx] & 0x40) || !is_voice_file(sub_file[idx]))
        return;
    text = sub_desc[idx];
    now = GetTickCount();
    prio = sub_prio[idx * 2];
    ms = sub_len[idx] ? sub_len[idx] : 3000;
    if (!(short)voice)
        skip = "not started";
    else if (!text || !text[strspn(text, " \t")])
        skip = "no text";
    else if (!(*sub_options & 0x40000))
        skip = "text off";
    else if (!*sub_hud)
        skip = "no hud";
    else if ((LONG)(sub_until - now) > 0 && prio > sub_cur_prio)
        skip = "busy";
    if (!skip) {
        show_text(*sub_hud, NULL, text, ms, 0);
        sub_until = now + ms;
        sub_cur_prio = prio;
    }
    if (mouse_log) {
        fprintf(mouse_log, "# speech %s %d %s prio %lu %s\n", how, idx, sub_file[idx], prio, skip ? skip : "shown");
        fflush(mouse_log);
    }
}

static int __fastcall Hook_Play2D(void *mgr, void *edx, DWORD idx, DWORD flags)
{
    int v = real_play2d(mgr, edx, idx, flags);
    speech_started(idx, v, "2d");
    return v;
}

static int __fastcall Hook_Play3D(void *mgr, void *edx, DWORD idx, DWORD x, DWORD y, DWORD z, DWORD flags)
{
    int v = real_play3d(mgr, edx, idx, x, y, z, flags);
    speech_started(idx, v, "3d");
    return v;
}

static int __fastcall Hook_Play3DEx(void *mgr, void *edx, DWORD idx, DWORD x, DWORD y, DWORD z, DWORD flags, DWORD extra)
{
    int v = real_play3d_ex(mgr, edx, idx, x, y, z, flags, extra);
    speech_started(idx, v, "3dx");
    return v;
}

static void patch_subtitles(void)
{
    /* the "play and show text" helper of the speak command: sound manager, 3D play, tables, HUD */
    static const char speak[] =
        "\x8B\x0D????\x52\x56\xE8????\x8B\x04\xB5????\x85\xC0\x0F\x84????\xF7\x05????\x00\x00\x04\x00"
        "\x0F\x84????\x8B\x0C\xB5????\x57\x51\x8B\x0D????\x50\xE8????";
    static const char speak_m[] =
        "xx????xxx????xxx????xxxx????xx????xxxxxx????xxx????xxxx????xx????";
    static const char play2d[] = "\x8A\x01\x56\xA8\x01\x74?\x8B\x44\x24\x0C\x8B\x54\x24\x08\x50\x52\xE8";
    static const char play2d_m[] = "xxxxxx?xxxxxxxxxxx";
    static const char play3d[] = "\x55\x8B\xEC\x8A\x01\x53\x56\x57\xA8\x01\x0F\x84????\x8B\x75\x08\x66\x85\xF6\x0F\x8C????\x66\x81\xFE";
    static const char play3d_m[] = "xxxxxxxxxxxx????xxxxxxxx????xxx";
    static const char flags[] = "\xF6\x87????\x40\x75";
    static const char flags_m[] = "xx????xx";
    static const char prio[] = "\x8A\x0C\x45????\x8B\x14\x85????";
    static const char prio_m[] = "xxx????xxx????";
    DWORD size;
    BYTE *code = code_range(&size), *end = code + size, *p, *q, *f2d, *f3d[2];
    int n3d = 0;

    if (!subtitles_all)
        return;
    if (!(p = find_pattern(code, end, speak, speak_m)) || find_pattern(p + 1, end, speak, speak_m))
        goto fail;
    sub_desc = *(char ***)(p + 16);
    sub_options = *(DWORD **)(p + 30);
    sub_len = *(DWORD **)(p + 47);
    sub_hud = *(void ***)(p + 55);
    show_text = (ShowText_t)rel_target(p + 60);
    if (!(q = find_pattern(code, end, flags, flags_m)))
        goto fail;
    sub_flags = *(BYTE **)(q + 2);
    if (!(q = find_pattern(code, end, prio, prio_m)) || find_pattern(q + 1, end, prio, prio_m))
        goto fail;
    sub_prio = *(BYTE **)(q + 3) + 1;
    sub_file = *(char ***)(q + 10);
    if (!(f2d = find_pattern(code, end, play2d, play2d_m)) || find_pattern(f2d + 1, end, play2d, play2d_m))
        goto fail;
    for (q = code; n3d < 3 && (q = find_pattern(q, end, play3d, play3d_m)) != NULL; q++) {
        if (n3d < 2)
            f3d[n3d] = q;
        n3d++;
    }
    /* the speak helper calls the 5-argument one; the other takes 6 (ret 18h) */
    if (n3d != 2 || (rel_target(p + 8) != f3d[0] && rel_target(p + 8) != f3d[1]))
        goto fail;
    if (rel_target(p + 8) != f3d[0]) {
        q = f3d[0]; f3d[0] = f3d[1]; f3d[1] = q;
    }
    sub_count = *(WORD *)(f3d[0] + 31);
    if (sub_count <= 0 || sub_count != *(WORD *)(f3d[1] + 31) || IsBadReadPtr(sub_hud, 4) || IsBadReadPtr(sub_options, 4) ||
        IsBadReadPtr(sub_desc, sub_count * 4) || IsBadReadPtr(sub_file, sub_count * 4) ||
        IsBadReadPtr(sub_len, sub_count * 4) || IsBadReadPtr(sub_flags, sub_count) || IsBadReadPtr(sub_prio, sub_count * 2))
        goto fail;
    real_play2d = (Play2D_t)detour(f2d, Hook_Play2D);
    real_play3d = (Play3D_t)detour(f3d[0], Hook_Play3D);
    real_play3d_ex = (Play3DEx_t)detour(f3d[1], Hook_Play3DEx);
    if (mouse_log) {
        fprintf(mouse_log, "# subtitles: play %p %p %p, show %p, %d sounds\n", (void *)f2d, (void *)f3d[0], (void *)f3d[1],
                (void *)show_text, sub_count);
        fflush(mouse_log);
    }
    return;
fail:
    if (mouse_log) {
        fprintf(mouse_log, "# subtitles: code not recognized, fix not applied\n");
        fflush(mouse_log);
    }
}

/* ---- menu cursor ---------------------------------------------------------- */

static BOOL game_is_foreground(void)
{
    DWORD pid = 0;
    HWND fg = GetForegroundWindow();

    if (fg)
        GetWindowThreadProcessId(fg, &pid);
    return pid == GetCurrentProcessId();
}

static float current_menu_scale(void)
{
    RECT clip;
    MONITORINFO mi;
    HMONITOR mon;
    float s;

    if (!menu_scale_auto)
        return menu_scale;
    /* The game area the cursor is clipped to is shown stretched to the monitor height */
    if (!GetClipCursor(&clip) || clip.bottom - clip.top <= 0)
        return 1.0f;
    mon = MonitorFromRect(&clip, MONITOR_DEFAULTTOPRIMARY);
    mi.cbSize = sizeof(mi);
    if (!GetMonitorInfoA(mon, &mi))
        return 1.0f;
    s = (float)(clip.bottom - clip.top) / (float)(mi.rcMonitor.bottom - mi.rcMonitor.top);
    return s > 1.0f ? 1.0f : s;
}

static LRESULT CALLBACK menu_mouse_hook(int code, WPARAM msg, LPARAM lparam)
{
    static float acc_x, acc_y;
    static DWORD last_active;
    MSLLHOOKSTRUCT *ev = (MSLLHOOKSTRUCT *)lparam;
    POINT cur;
    float s;
    int mx, my;

    if (code != HC_ACTION || msg != WM_MOUSEMOVE)
        return CallNextHookEx(NULL, code, msg, lparam);
    if (GetTickCount() - (DWORD)last_poll_ms < INGAME_POLL_MS || !game_is_foreground() ||
        (s = current_menu_scale()) >= 0.999f || s <= 0.0f || !GetPhysicalCursorPos(&cur)) {
        acc_x = acc_y = 0.0f;
        return CallNextHookEx(NULL, code, msg, lparam);
    }
    if (GetTickCount() - last_active > 500)
        acc_x = acc_y = 0.0f;
    last_active = GetTickCount();
    acc_x += (float)(ev->pt.x - cur.x) * s;
    acc_y += (float)(ev->pt.y - cur.y) * s;
    mx = (int)acc_x;
    my = (int)acc_y;
    acc_x -= (float)mx;
    acc_y -= (float)my;
    if (mx || my)
        SetPhysicalCursorPos(cur.x + mx, cur.y + my);
    return 1;
}

/* ---- raw mouse ------------------------------------------------------------ */

static LRESULT CALLBACK raw_wndproc(HWND hwnd, UINT msg, WPARAM wparam, LPARAM lparam)
{
    if (msg == WM_INPUT) {
        RAWINPUT ri;
        UINT size = sizeof(ri);

        if (GetRawInputData((HRAWINPUT)lparam, RID_INPUT, &ri, &size, sizeof(RAWINPUTHEADER)) != (UINT)-1 &&
            ri.header.dwType == RIM_TYPEMOUSE) {
            /* absolute events (tablets, remote desktop) carry no counts and are skipped */
            if (ri.data.mouse.usFlags & MOUSE_MOVE_ABSOLUTE) {
                raw_abs_events++;
            } else {
                InterlockedExchangeAdd(&raw_dx, ri.data.mouse.lLastX);
                InterlockedExchangeAdd(&raw_dy, ri.data.mouse.lLastY);
                raw_rel_events++;
            }
        }
    }
    return DefWindowProcA(hwnd, msg, wparam, lparam);
}

static void start_raw_mouse(void)
{
    WNDCLASSA wc = { 0 };
    RAWINPUTDEVICE dev;
    HWND hwnd;

    wc.lpfnWndProc = raw_wndproc;
    wc.hInstance = self_module;
    wc.lpszClassName = "ReqFixRawMouse";
    RegisterClassA(&wc);
    hwnd = CreateWindowExA(0, wc.lpszClassName, "", WS_POPUP, 0, 0, 0, 0, NULL, NULL, self_module, NULL);
    if (!hwnd) { stage(15); return; }
    stage(7);
    dev.usUsagePage = 0x01; /* generic desktop */
    dev.usUsage = 0x02;     /* mouse */
    dev.dwFlags = RIDEV_INPUTSINK;
    dev.hwndTarget = hwnd;
    if (RegisterRawInputDevices(&dev, 1, sizeof(dev))) {
        InterlockedExchange(&raw_active, 1);
    } else {
        /*
         * For "3DFX.exe" Windows applies the GOG compatibility database (IgnoreAltTab),
         * whose shim rejects every RegisterRawInputDevices call with error 87. Go
         * straight to the kernel entry point, which the shim does not intercept.
         */
        typedef BOOL (WINAPI *NtRegister_t)(PCRAWINPUTDEVICE, UINT, UINT);
        HMODULE w32u = LoadLibraryA("win32u.dll");
        NtRegister_t nt = w32u ? (NtRegister_t)GetProcAddress(w32u, "NtUserRegisterRawInputDevices") : NULL;
        if (nt && nt(&dev, 1, sizeof(dev)))
            InterlockedExchange(&raw_active, 1);
    }
    stage(raw_active ? 8 : 9);
    if (mouse_log) {
        RAWINPUTDEVICE devs[8];
        UINT n = 8, i, got;

        fprintf(mouse_log, "# raw input %s (err %lu)\n", raw_active ? "registered" : "FAILED", GetLastError());
        got = GetRegisteredRawInputDevices(devs, &n, sizeof(RAWINPUTDEVICE));
        for (i = 0; got != (UINT)-1 && i < got; i++)
            fprintf(mouse_log, "#   registered: page %x usage %x flags %lx hwnd %p (tid %lu)\n", devs[i].usUsagePage,
                    devs[i].usUsage, devs[i].dwFlags, (void *)devs[i].hwndTarget,
                    GetWindowThreadProcessId(devs[i].hwndTarget, NULL));
        fprintf(mouse_log, "#   my hwnd %p tid %lu\n", (void *)hwnd, GetCurrentThreadId());
        fflush(mouse_log);
    }
}

/* Owns the low-level menu hook and the raw input window; both need a message loop. */
static DWORD WINAPI input_thread(LPVOID unused)
{
    MSG m;
    HHOOK hook = NULL;

    stage(6);
    if (raw_mouse)
        start_raw_mouse();
    if (menu_scale > 0.0f)
        hook = SetWindowsHookExA(WH_MOUSE_LL, menu_mouse_hook, self_module, 0);
    while (GetMessageA(&m, NULL, 0, 0) > 0)
        DispatchMessageA(&m);
    if (hook)
        UnhookWindowsHookEx(hook);
    return 0;
}

/* ---- diagnostics ---------------------------------------------------------- */

static void open_log(void)
{
    char path[MAX_PATH];

    game_dir_file(path, "reqfix_debug.txt");
    if (GetFileAttributesA(path) == INVALID_FILE_ATTRIBUTES)
        return;
    game_dir_file(path, "reqfix_mouse.log");
    mouse_log = fopen(path, "w");
    QueryPerformanceCounter(&qpc_start);
    if (mouse_log) {
        fprintf(mouse_log, "# ms callers(stack scan) lX lY lZ buttons hr\n");
        fflush(mouse_log);
    }
}

/* Return addresses into the game's code section found on the stack: identifies the poll site. */
static int stack_callers(DWORD *frame, DWORD *out, int max)
{
    DWORD size, lo, hi;
    int n = 0, i;

    lo = (DWORD)code_range(&size);
    hi = lo + size;
    for (i = 0; i < 64 && n < max; i++) {
        DWORD v = frame[i];
        if (v > lo && v < hi && ((BYTE *)v)[-5] == 0xE8)
            out[n++] = v;
    }
    return n;
}

static void log_poll(void *self, LONG *st, HRESULT hr)
{
    DWORD callers[4] = { 0 };
    LARGE_INTEGER now;
    int n = stack_callers((DWORD *)&self, callers, 4);

    QueryPerformanceCounter(&now);
    if ((log_lines & 255) == 0)
        fprintf(mouse_log, "# raw active=%ld rel=%ld abs=%ld\n", raw_active, raw_rel_events, raw_abs_events);
    fprintf(mouse_log, "%.3f %08lx %08lx %08lx %ld %ld %ld %08lx %08lx\n",
            (double)(now.QuadPart - qpc_start.QuadPart) * 1000.0 / qpc_freq.QuadPart,
            n > 0 ? callers[0] : 0, n > 1 ? callers[1] : 0, n > 2 ? callers[2] : 0,
            SUCCEEDED(hr) ? st[0] : 0, SUCCEEDED(hr) ? st[1] : 0, SUCCEEDED(hr) ? st[2] : 0,
            SUCCEEDED(hr) ? (DWORD)st[3] : 0, (DWORD)hr);
    if ((++log_lines & 15) == 0)
        fflush(mouse_log);
}

/*
 * Swap delimits the budget even without diagnostics. Optional timing imports
 * are wrapped through the exe's import table, and once per second the time spent in them is
 * logged - to tell a slow renderer from a slow game loop.
 */
typedef void (__stdcall *GrBufferSwap_t)(DWORD interval);
typedef int (__stdcall *GrBufferNumPending_t)(void);
typedef int (__stdcall *GrLfbLock_t)(DWORD type, DWORD buffer, DWORD mode, DWORD origin, DWORD pipeline, void *info);
typedef int (__stdcall *GrLfbUnlock_t)(DWORD type, DWORD buffer);

static GrBufferSwap_t real_swap;
static GrBufferNumPending_t real_pending;
static GrLfbLock_t real_lfb_lock;
static GrLfbUnlock_t real_lfb_unlock;
static LONGLONG ft_swap_end, ft_lock_start, ft_report, ft_last_swap;
static double ft_swap_ms, ft_wait_ms, ft_lfb_ms, ft_max_frame;
static unsigned ft_frames, ft_locks, ft_waiting;

static LONGLONG qpc_now(void)
{
    LARGE_INTEGER t;
    QueryPerformanceCounter(&t);
    return t.QuadPart;
}

static double qpc_ms(LONGLONG d)
{
    return (double)d * 1000.0 / (double)qpc_freq.QuadPart;
}

#include "loop.h"
static void frame_report(LONGLONG now)
{
    if (!ft_report)
        ft_report = now;
    if (qpc_ms(now - ft_report) < 1000.0)
        return;
    fprintf(mouse_log, "# frames %.3f: %u fps, max frame %.1f ms, in swap %.1f ms, waiting for gpu %.1f ms, lfb %u locks %.1f ms\n",
            qpc_ms(now - qpc_start.QuadPart), ft_frames, ft_max_frame, ft_swap_ms, ft_wait_ms, ft_locks, ft_lfb_ms);
    fflush(mouse_log);
    ft_report = now;
    ft_frames = ft_locks = 0;
    ft_swap_ms = ft_wait_ms = ft_lfb_ms = ft_max_frame = 0.0;
}

static void __stdcall Hook_grBufferSwap(DWORD interval)
{
    LONGLONG t0 = mouse_log ? qpc_now() : 0, t1;

    real_swap(interval);
    if (budget_enabled) ZeroMemory(&budget, sizeof(budget));
    if (!mouse_log) return;
    t1 = qpc_now();
    ft_swap_ms += qpc_ms(t1 - t0);
    if (ft_last_swap && qpc_ms(t1 - ft_last_swap) > ft_max_frame)
        ft_max_frame = qpc_ms(t1 - ft_last_swap);
    loop_report(ft_last_swap,t0,t1);
    ft_last_swap = t1;
    ft_swap_end = t1;
    ft_waiting = 1;
    ft_frames++;
    frame_report(t1);
}

static int __stdcall Hook_grBufferNumPending(void)
{
    int n = real_pending();

    if (n == 0 && ft_waiting) { /* the game spins on this right after the swap */
        ft_wait_ms += qpc_ms(qpc_now() - ft_swap_end);
        if (mouse_log) ls.pending_end=qpc_now();
        ft_waiting = 0;
    }
    return n;
}

static int __stdcall Hook_grLfbLock(DWORD type, DWORD buffer, DWORD mode, DWORD origin, DWORD pipeline, void *info)
{
    ft_lock_start = qpc_now();
    ft_locks++;
    return real_lfb_lock(type, buffer, mode, origin, pipeline, info);
}

static int __stdcall Hook_grLfbUnlock(DWORD type, DWORD buffer)
{
    int r = real_lfb_unlock(type, buffer);

    if (ft_lock_start)
        ft_lfb_ms += qpc_ms(qpc_now() - ft_lock_start);
    ft_lock_start = 0;
    return r;
}

static void *hook_import(const char *dll, const char *name, void *hook)
{
    BYTE *base = (BYTE *)GAME_MODULE;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    IMAGE_DATA_DIRECTORY *dir = &nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    IMAGE_IMPORT_DESCRIPTOR *imp;

    if (!dir->VirtualAddress)
        return NULL;
    for (imp = (IMAGE_IMPORT_DESCRIPTOR *)(base + dir->VirtualAddress); imp->Name; imp++) {
        IMAGE_THUNK_DATA *names, *slots;
        if (lstrcmpiA((char *)(base + imp->Name), dll) != 0 || !imp->OriginalFirstThunk)
            continue;
        names = (IMAGE_THUNK_DATA *)(base + imp->OriginalFirstThunk);
        slots = (IMAGE_THUNK_DATA *)(base + imp->FirstThunk);
        for (; names->u1.AddressOfData; names++, slots++) {
            DWORD old;
            void *orig;
            if (IMAGE_SNAP_BY_ORDINAL(names->u1.Ordinal) ||
                lstrcmpA(((IMAGE_IMPORT_BY_NAME *)(base + names->u1.AddressOfData))->Name, name) != 0)
                continue;
            orig = (void *)slots->u1.Function;
            if (!VirtualProtect(&slots->u1.Function, sizeof(void *), PAGE_READWRITE, &old))
                return NULL;
            slots->u1.Function = (DWORD)hook;
            VirtualProtect(&slots->u1.Function, sizeof(void *), old, &old);
            return orig;
        }
    }
    return NULL;
}

static void install_loop(void)
{
    real_swap = (GrBufferSwap_t)hook_import("glide2x.dll", "_grBufferSwap@4", Hook_grBufferSwap);
    if (real_swap)
        loop_peek=(LoopPeekFn)hook_import("user32.dll","PeekMessageA",game_peek);
    budget_enabled = budget_requested && real_swap && loop_peek;
    if (!mouse_log) return;
    fprintf(mouse_log,"# loop diagnostic peek=%d budget=%d\n",loop_peek!=NULL,budget_enabled);
    if (!real_swap) return;
    real_pending = (GrBufferNumPending_t)hook_import("glide2x.dll", "_grBufferNumPending@0", Hook_grBufferNumPending);
    real_lfb_lock = (GrLfbLock_t)hook_import("glide2x.dll", "_grLfbLock@24", Hook_grLfbLock);
    real_lfb_unlock = (GrLfbUnlock_t)hook_import("glide2x.dll", "_grLfbUnlock@8", Hook_grLfbUnlock);
    fprintf(mouse_log, "# frame timing hooks: swap %d pending %d lfb %d/%d\n", real_swap != NULL, real_pending != NULL,
            real_lfb_lock != NULL, real_lfb_unlock != NULL);
    fflush(mouse_log);
}

static void init_engine(const WCHAR *path)
{
    if (!QueryPerformanceFrequency(&qpc_freq) || qpc_freq.QuadPart <= 0) return;
    open_log();
    if (!budget_requested && !mouse_log) return;
    if (path && supported_glide(path))
        install_loop();
    else if (mouse_log)
        fprintf(mouse_log, "# loop disabled: unverified executable\n");
}

/* ---- DirectInput hooks ---------------------------------------------------- */

static HRESULT STDMETHODCALLTYPE Hook_GetDeviceState(void *self, DWORD size, void *data)
{
    LONGLONG begin=(size==16 && mouse_log && loop_owner==GetCurrentThreadId())?qpc_now():0;
    HRESULT hr = real_get_state(self, size, data);
    if (begin) { ls.direct_ticks+=qpc_now()-begin; ++ls.direct_calls; }

    if (size == 16) { /* DIMOUSESTATE: keyboard shares this vtable */
        LONG now = (LONG)GetTickCount();
        LONG prev = InterlockedExchange(&last_poll_ms, now);
        LONG dx = InterlockedExchange(&raw_dx, 0);
        LONG dy = InterlockedExchange(&raw_dy, 0);

        /* motion collected while a menu was open must not jolt the view afterwards */
        if (now - prev > INGAME_POLL_MS)
            dx = dy = 0;
        if (raw_active && SUCCEEDED(hr)) {
            ((LONG *)data)[0] = dx;
            ((LONG *)data)[1] = dy;
        }
        if (game_sens)
            scaled_sens = *game_sens * look_scale;
        if (mouse_log)
            log_poll(self, (LONG *)data, hr);
    }
    return hr;
}

/*
 * Startup focus: the game acquires keyboard and mouse in foreground mode right at startup and
 * quits with "DirectInput could not acquire keyboard" if its window is not in front at that
 * moment (e.g. the player clicked elsewhere while it loaded). Bring the window forward and retry
 * for a few seconds before passing the error on.
 */
static HRESULT STDMETHODCALLTYPE Hook_SetCooperativeLevel(void *self, HWND hwnd, DWORD flags)
{
    if (hwnd)
        coop_window = hwnd;
    return real_set_coop(self, hwnd, flags);
}

static HRESULT STDMETHODCALLTYPE Hook_Acquire(void *self)
{
    HRESULT hr = real_acquire(self);
    DWORD start = GetTickCount();

    while (hr == DIERR_OTHERAPPHASPRIO_ && coop_window && GetTickCount() - start < 3000) {
        MSG m;
        ShowWindow(coop_window, SW_RESTORE);
        SetForegroundWindow(coop_window);
        /* keep the window responsive while waiting, so Windows treats it as alive */
        while (PeekMessageA(&m, coop_window, 0, 0, PM_REMOVE)) {
            TranslateMessage(&m);
            DispatchMessageA(&m);
        }
        Sleep(100);
        hr = real_acquire(self);
    }
    stage(SUCCEEDED(hr)?13:20);
    if (mouse_log && hr != DI_OK) {
        fprintf(mouse_log, "# Acquire -> %08lx after %lu ms\n", (DWORD)hr, GetTickCount() - start);
        fflush(mouse_log);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_CreateDevice(void *self, REFGUID guid, void **device, void *outer)
{
    HRESULT hr = real_create_device(self, guid, device, outer);
    stage(SUCCEEDED(hr)?12:19);

    if (FAILED(hr))
        return hr;
    /* keyboard and mouse share one device vtable: hooking it once covers both */
    if (!real_acquire) {
        real_acquire = (Acquire_t)patch_vtable(*device, VT_ACQUIRE, Hook_Acquire);
        real_set_coop = (SetCooperativeLevel_t)patch_vtable(*device, VT_SETCOOPERATIVELEVEL, Hook_SetCooperativeLevel);
    }
    if (IsEqualGUID(guid, &GUID_SysMouse_) && !real_get_state)
        real_get_state = (GetDeviceState_t)patch_vtable(*device, VT_GETDEVICESTATE, Hook_GetDeviceState);
    return hr;
}

HRESULT WINAPI Proxy_DirectInputCreateA(HINSTANCE hinst, DWORD version, void **out, void *outer)
{
    static LONG once;
    HRESULT hr;

    if (InterlockedExchange(&once, 1) == 0) {
        WCHAR path[MAX_PATH];
        DWORD len = GetModuleFileNameW(NULL, path, MAX_PATH);
        probe_begin();
        if (mode==2) { stage(14); }
        else {
            timeBeginPeriod(1);
            load_settings(); stage(2);
            if (mode==1) raw_mouse=FALSE;
            if (!raw_mouse) stage(17);
            init_engine(len && len < MAX_PATH ? path : NULL); stage(3);
            patch_look_sensitivity(); stage(4);
            if (mode!=3) { patch_subtitles(); stage(5); }
            if (menu_scale > 0.0f || raw_mouse) {
                HANDLE worker=CreateThread(NULL,0,input_thread,NULL,0,NULL);
                if (worker) CloseHandle(worker); else stage(16);
            }
        }
    }
    if (!load_real()) { stage(22); return E_FAIL; }
    stage(10);
    hr = real_create(hinst, version, out, outer);
    stage(SUCCEEDED(hr)?11:18);
    if (mode!=2 && SUCCEEDED(hr) && !real_create_device)
        real_create_device = (CreateDevice_t)patch_vtable(*out, VT_CREATEDEVICE, Hook_CreateDevice);
    return hr;
}

BOOL WINAPI DllMain(HINSTANCE inst, DWORD reason, LPVOID reserved)
{
    if (reason == DLL_PROCESS_ATTACH) {
        self_module = inst;
        DisableThreadLibraryCalls(inst);
    } else if (reason == DLL_PROCESS_DETACH) {
        if (!reserved && observer) RemoveVectoredExceptionHandler(observer);
        if (!reserved && session) UnmapViewOfFile((void *)session);
        if (mouse_log) fclose(mouse_log);
    }
    return TRUE;
}
