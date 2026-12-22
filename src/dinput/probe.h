/* Single-run, fixed-size session shared with the launcher. No disk I/O in
   callbacks. Only exception codes, instruction locations and stage numbers.
   Never change exception handling or capture registers / memory contents. */
static volatile LONG *session;
static PVOID observer;
static LONG mode, noted[23];

static void stage(LONG n)
{
    if (session && !InterlockedExchange(&noted[n], 1)) {
        LONG index = InterlockedIncrement(session+1)-1;
        if ((DWORD)index < 48) session[16+index]=n;
    }
}

static LONG CALLBACK observe_fault(EXCEPTION_POINTERS *p)
{
    DWORD code=p->ExceptionRecord->ExceptionCode;
    if (code==0xc0000005 || code==0xc000001d || code==0xc0000094 ||
        code==0xc000041d || code==0xc0000409 || code==0xc000008e) {
        LONG i=InterlockedIncrement(session+2)-1;
        if ((DWORD)i<8) {
            LONG count=session[1];
            session[64+3*i]=(LONG)code;
            session[65+3*i]=(LONG)(ULONG_PTR)p->ExceptionRecord->ExceptionAddress;
            session[66+3*i]=(count>=1 && count<=48)?session[15+count]:0;
        }
    }
    return EXCEPTION_CONTINUE_SEARCH;
}

static void probe_begin(void)
{
    WCHAR name[96];
    DWORD n=GetEnvironmentVariableW(L"REQUIEM_HD_R4",name,96);
    HANDLE h;
    if (!n || n>=96 || wcsncmp(name,L"Local\\RequiemHD-",16)!=0) return;
    h=OpenFileMappingW(FILE_MAP_WRITE,FALSE,name);
    if (!h) return;
    session=(volatile LONG *)MapViewOfFile(h,FILE_MAP_WRITE,0,0,4096);
    CloseHandle(h);
    if (!session) return;
    mode=session[0];
    stage(1);
    observer=AddVectoredExceptionHandler(0,observe_fault);
    if (!observer) stage(21);
}
