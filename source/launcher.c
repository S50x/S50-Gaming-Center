// S50 Gaming Center.exe - starts app\S50.exe (the program itself) with a clean environment.
//
// .NET Framework loads a "profiler" library into every program when the environment says so (COR_PROFILER). Any normal
// program can set that for the user, and it is loaded before the first line of C# runs, elevated or not. This small
// program has no .NET in it, so it can remove those settings first. Shortcuts, tasks and the Setup only start this one.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <wchar.h>

static wchar_t dir[32768], exe[32768 + 32], cmd[32768 + 64], sys[MAX_PATH], win[MAX_PATH], buf[MAX_PATH * 4];

static const wchar_t *const remove_these[] = { L"COR_", L"CORECLR_", L"COMPLUS_", L"DOTNET_", L"APPDOMAIN_MANAGER_", L"WEBVIEW2_", L"DEVPATH", L"__COMPAT_LAYER" };

static int fail(void)
{
    MessageBoxW(NULL, L"S50 could not start. Install it again.\n\x0645\x0627 \x0642\x062F\x0631 S50 \x064A\x0634\x062A\x063A\x0644. \x062B\x0628\x0651\x062A\x0647 \x0645\x0631\x0629 \x062B\x0627\x0646\x064A\x0629.", L"S50 Gaming Center", MB_ICONERROR);
    return 1;
}

static void clean(void)
{
    wchar_t *all = GetEnvironmentStringsW(), *p, *eq;      // a copy, so removing while reading is fine
    wchar_t name[512];
    size_t i, n;
    if (all)
    {
        for (p = all; *p; p += wcslen(p) + 1)
        {
            if (*p == L'=' || !(eq = wcschr(p, L'='))) continue;
            n = (size_t)(eq - p);
            for (i = 0; i < sizeof remove_these / sizeof *remove_these; i++)
                if (!_wcsnicmp(p, remove_these[i], wcslen(remove_these[i])) && n < 512)
                {
                    wmemcpy(name, p, n); name[n] = 0;
                    SetEnvironmentVariableW(name, NULL);
                }
        }
        FreeEnvironmentStringsW(all);
    }
    // .NET looks for the same switch in the user's registry (HKCU\Software\Microsoft\.NETFramework), which any program can
    // write too. The environment is asked first, so "off" here can not be overruled there.
    SetEnvironmentVariableW(L"COR_ENABLE_PROFILING", L"0");
    // The same for the names of .NET's own compiler library: always the real one.
    SetEnvironmentVariableW(L"COMPLUS_JitName", L"clrjit.dll");
    SetEnvironmentVariableW(L"COMPLUS_AltJitName", L"clrjit.dll");
    // where Windows is comes from Windows, not from the environment
    SetEnvironmentVariableW(L"SystemRoot", win);
    SetEnvironmentVariableW(L"windir", win);
    swprintf_s(buf, MAX_PATH * 4, L"%s\\cmd.exe", sys); SetEnvironmentVariableW(L"ComSpec", buf);
    swprintf_s(buf, MAX_PATH * 4, L"%s;%s;%s\\Wbem", sys, win, sys); SetEnvironmentVariableW(L"PATH", buf);
}

// what follows the program name on the command line
static const wchar_t *arguments(void)
{
    const wchar_t *p = GetCommandLineW();
    BOOL quoted = FALSE;
    while (*p && (quoted || (*p != L' ' && *p != L'\t'))) { if (*p == L'"') quoted = !quoted; p++; }
    while (*p == L' ' || *p == L'\t') p++;
    return p;
}

int WINAPI wWinMain(HINSTANCE inst, HINSTANCE prev, PWSTR line, int show)
{
    STARTUPINFOW si; PROCESS_INFORMATION pi;
    const wchar_t *args = arguments();
    wchar_t *slash;
    DWORD n = GetModuleFileNameW(NULL, dir, 32768);
    (void)inst; (void)prev; (void)line; (void)show;
    if (!n || n >= 32768 || !(slash = wcsrchr(dir, L'\\'))) return fail();
    *slash = 0;
    if (!GetSystemDirectoryW(sys, MAX_PATH) || !GetSystemWindowsDirectoryW(win, MAX_PATH)) return fail();
    if (wcslen(args) > 8000) return fail();
    clean();
    swprintf_s(exe, 32768 + 32, L"%s\\app\\S50.exe", dir);
    if (swprintf_s(cmd, 32768 + 64, L"\"%s\" %s", exe, args) < 0) return fail();
    ZeroMemory(&si, sizeof si); si.cb = sizeof si;
    if (!CreateProcessW(exe, cmd, NULL, NULL, FALSE, 0, NULL, dir, &si, &pi)) return fail();
    AllowSetForegroundWindow(pi.dwProcessId);
    CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
    return 0;
}