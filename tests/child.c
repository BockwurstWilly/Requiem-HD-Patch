#include <windows.h>
typedef HRESULT (WINAPI *CreateInput)(HINSTANCE,DWORD,void **,void *);
int main(void){
    void *obj=NULL;
    HMODULE h=LoadLibraryW(L".\\dinput.dll");
    CreateInput create=h?(CreateInput)GetProcAddress(h,"DirectInputCreateA"):NULL;
    if(!create)return 10;
    if(FAILED(create(GetModuleHandleW(NULL),0x0700,&obj,NULL)))return 11;
    Sleep(650);
    __try{ RaiseException(0xc0000094,0,0,NULL); }
    __except(EXCEPTION_EXECUTE_HANDLER){ }
    Sleep(200);
    return 0;
}
