/*
 * Checks that the dinput proxy's subtitle fix recognizes a game exe: maps the exe, runs
 * patch_subtitles() against it and prints what it found (rebased to the exe's preferred base).
 * Usage: subtitle_sig_test.exe <path to 3DFX.exe or D3D.exe>   (exit 0 = recognized and detoured)
 */
#include <windows.h>
static HMODULE test_module;
#define GAME_MODULE test_module
#include "../dinput/reqfix_dinput.c"

static DWORD va(const void *p)
{
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)((BYTE *)test_module + ((IMAGE_DOS_HEADER *)test_module)->e_lfanew);
    return (DWORD)((BYTE *)p - (BYTE *)test_module) + nt->OptionalHeader.ImageBase;
}

int main(int argc, char **argv)
{
    if (argc < 2 || !(test_module = LoadLibraryExA(argv[1], NULL, DONT_RESOLVE_DLL_REFERENCES))) {
        printf("cannot map %s\n", argc > 1 ? argv[1] : "?");
        return 2;
    }
    mouse_log = stdout;
    patch_subtitles();
    if (!real_play2d || !real_play3d || !real_play3d_ex)
        return 1;
    /* data pointers are absolute addresses of the preferred base: print them as they are */
    printf("show %08lx hud %p opt %p desc %p file %p len %p flags %p prio %p count %d\n", va(show_text), (void *)sub_hud,
           (void *)sub_options, (void *)sub_desc, (void *)sub_file, (void *)sub_len, (void *)sub_flags, (void *)sub_prio,
           sub_count);
    return 0;
}
