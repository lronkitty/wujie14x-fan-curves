#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shlobj.h>
#include <wchar.h>

#define PATH_CAP 1024

static BOOL add_variable(wchar_t **cursor, const wchar_t *end, const wchar_t *name, const wchar_t *value)
{
    size_t length = wcslen(name) + wcslen(value) + 2;
    if ((size_t)(end - *cursor) <= length) return FALSE;
    if (swprintf(*cursor, length, L"%ls=%ls", name, value) < 0) return FALSE;
    *cursor += length;
    **cursor = L'\0';
    return TRUE;
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE previous, PWSTR command, int show)
{
    (void)instance;
    (void)previous;
    (void)show;
    wchar_t directory[PATH_CAP], system[PATH_CAP], windows[PATH_CAP];
    wchar_t local[MAX_PATH], roaming[MAX_PATH], profile[MAX_PATH];
    wchar_t temporary[PATH_CAP], target[PATH_CAP], arguments[PATH_CAP * 2];
    DWORD length = GetModuleFileNameW(NULL, directory, PATH_CAP);
    if (!length || length >= PATH_CAP) return 1;
    wchar_t *separator = wcsrchr(directory, L'\\');
    if (!separator) return 1;
    *separator = L'\0';

    const wchar_t *file = L"Mechrevo14x.CurveGui.exe";
    const wchar_t *flags = L"--autostart --scheduled-login";
    BOOL simulate = wcscmp(command, L"--simulate") == 0;
    if (simulate) {
        flags = L"--simulate --autostart --scheduled-login";
    } else if (wcscmp(command, L"login-enable") == 0 || wcscmp(command, L"login-remove-all") == 0) {
        file = L"backend\\Mechrevo14x.CurveControl.exe";
        flags = command;
    } else if (*command != L'\0') {
        return 2;
    }

    if (!GetSystemDirectoryW(system, PATH_CAP) || !GetSystemWindowsDirectoryW(windows, PATH_CAP) ||
        FAILED(SHGetFolderPathW(NULL, CSIDL_LOCAL_APPDATA, NULL, SHGFP_TYPE_CURRENT, local)) ||
        FAILED(SHGetFolderPathW(NULL, CSIDL_APPDATA, NULL, SHGFP_TYPE_CURRENT, roaming)) ||
        FAILED(SHGetFolderPathW(NULL, CSIDL_PROFILE, NULL, SHGFP_TYPE_CURRENT, profile)) ||
        swprintf(temporary, PATH_CAP, L"%ls\\state", directory) < 0 ||
        swprintf(target, PATH_CAP, L"%ls\\%ls", directory, file) < 0 ||
        swprintf(arguments, PATH_CAP * 2, L"\"%ls\" %ls", target, flags) < 0) return 1;

    // Do not pass the interactive user's runtime, plugin, or executable search overrides into an elevated process.
    wchar_t environment[PATH_CAP * 9] = {0};
    wchar_t *cursor = environment;
    const wchar_t *end = environment + PATH_CAP * 9;
    if (!add_variable(&cursor, end, L"APPDATA", roaming) ||
        !add_variable(&cursor, end, L"LOCALAPPDATA", local) ||
        !add_variable(&cursor, end, L"PATH", system) ||
        (simulate && !add_variable(&cursor, end, L"QT_QPA_PLATFORM", L"offscreen")) ||
        !add_variable(&cursor, end, L"SystemRoot", windows) ||
        !add_variable(&cursor, end, L"TEMP", temporary) ||
        !add_variable(&cursor, end, L"TMP", temporary) ||
        !add_variable(&cursor, end, L"USERPROFILE", profile) ||
        !add_variable(&cursor, end, L"WINDIR", windows)) return 1;

    STARTUPINFOW startup = { .cb = sizeof(startup) };
    PROCESS_INFORMATION process = {0};
    if (!CreateProcessW(target, arguments, NULL, NULL, FALSE,
                       CREATE_UNICODE_ENVIRONMENT | CREATE_NO_WINDOW, environment, directory, &startup, &process)) return 1;
    CloseHandle(process.hThread);
    DWORD status = 1;
    if (WaitForSingleObject(process.hProcess, INFINITE) == WAIT_OBJECT_0) GetExitCodeProcess(process.hProcess, &status);
    CloseHandle(process.hProcess);
    return (int)status;
}
