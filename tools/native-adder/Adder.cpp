#define UNICODE
#define _UNICODE
#include <windows.h>
#include <cmath>
#include <cwchar>
#include <cwctype>
#include <sstream>
#include <iomanip>
#include <string>

enum Control { First = 101, Second, Add, Result };

bool readNumber(HWND window, int id, double& value) {
    wchar_t text[128]{};
    GetDlgItemText(window, id, text, 128);
    wchar_t* end;
    value = std::wcstod(text, &end);
    if (end == text) return false;
    while (std::iswspace(*end)) ++end;
    return *end == 0 && std::isfinite(value);
}

LRESULT CALLBACK windowProc(HWND window, UINT msg, WPARAM w, LPARAM l) {
    if (msg == WM_CREATE) {
        auto control = [&](const wchar_t* cls, const wchar_t* text, DWORD style,
                           int id, int x, int y, int width) {
            HWND child = CreateWindowEx(id == First || id == Second ? WS_EX_CLIENTEDGE : 0,
                cls, text, WS_CHILD | WS_VISIBLE | style, x, y, width, 27, window,
                reinterpret_cast<HMENU>(static_cast<INT_PTR>(id)), GetModuleHandle(nullptr), nullptr);
            SendMessage(child, WM_SETFONT, reinterpret_cast<WPARAM>(GetStockObject(DEFAULT_GUI_FONT)), TRUE);
            return child;
        };
        control(L"STATIC", L"First number", 0, 0, 16, 16, 130);
        control(L"STATIC", L"Second number", 0, 0, 160, 16, 130);
        for (int id : {First, Second}) {
            HWND field = control(L"EDIT", L"", WS_TABSTOP | ES_AUTOHSCROLL, id, id == First ? 16 : 160, 44, 130);
            SendMessage(field, EM_SETLIMITTEXT, 127, 0);
        }
        control(L"BUTTON", L"+", WS_TABSTOP | BS_PUSHBUTTON, Add, 16, 84, 45);
        control(L"STATIC", L"", 0, Result, 72, 88, 235);
        SetFocus(GetDlgItem(window, First));
        return 0;
    }
    if (msg == WM_COMMAND && LOWORD(w) == Add && HIWORD(w) == BN_CLICKED) {
        double a, b;
        std::wostringstream answer;
        if (!readNumber(window, First, a) || !readNumber(window, Second, b)) answer << L"Enter two numbers.";
        else if (!std::isfinite(a+b)) answer << L"Sum is out of range.";
        else answer << L"= " << std::setprecision(15) << a+b;
        SetDlgItemText(window, Result, answer.str().c_str());
        return 0;
    }
    if (msg == WM_DESTROY) { PostQuitMessage(0); return 0; }
    return DefWindowProc(window, msg, w, l);
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR args, int show) {
    WNDCLASS cls{};
    cls.hInstance = instance;
    cls.lpfnWndProc = windowProc;
    cls.lpszClassName = L"NativeAdder";
    cls.hCursor = LoadCursor(nullptr, IDC_ARROW);
    cls.hbrBackground = GetSysColorBrush(COLOR_WINDOW);
    if (!RegisterClass(&cls)) return 1;
    HWND window = CreateWindow(cls.lpszClassName, L"Adder", WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX,
        CW_USEDEFAULT, CW_USEDEFAULT, 340, 165, nullptr, nullptr, instance, nullptr);
    if (!window) return 1;
    if (!wcscmp(args, L"--self-test")) {
        SetDlgItemText(window, First, L"-2.5");
        SetDlgItemText(window, Second, L"4");
        SendDlgItemMessage(window, Add, BM_CLICK, 0, 0);
        wchar_t result[64]{};
        GetDlgItemText(window, Result, result, 64);
        DestroyWindow(window);
        return wcscmp(result, L"= 1.5") != 0;
    }
    ShowWindow(window, show);
    MSG msg{};
    while (GetMessage(&msg, nullptr, 0, 0) > 0) {
        if (!IsDialogMessage(window, &msg)) { TranslateMessage(&msg); DispatchMessage(&msg); }
    }
    return 0;
}
