// Harmless stand-in for a planted library: when a program loads it, it writes the program's path to the file S50_PROBE.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <wchar.h>
BOOL WINAPI DllMain(HINSTANCE inst, DWORD why, LPVOID r)
{
    (void)inst; (void)r;
    if (why == DLL_PROCESS_ATTACH)
    {
        wchar_t file[MAX_PATH], me[MAX_PATH]; DWORD n;
        if (GetEnvironmentVariableW(L"S50_PROBE", file, MAX_PATH) && GetModuleFileNameW(NULL, me, MAX_PATH))
        {
            HANDLE h = CreateFileW(file, FILE_APPEND_DATA, FILE_SHARE_READ, NULL, OPEN_ALWAYS, 0, NULL);
            if (h != INVALID_HANDLE_VALUE) { WriteFile(h, me, (DWORD)(wcslen(me) * 2), &n, NULL); CloseHandle(h); }
        }
    }
    return TRUE;
}