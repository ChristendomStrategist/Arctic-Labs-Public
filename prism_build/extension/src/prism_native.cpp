// prism_native.cpp — speech through Tolk, the screen-reader abstraction library.
//
// WHY TOLK: the goal is "work with ALL screen readers." Tolk auto-detects the
// running reader (NVDA, JAWS, System Access, ZoomText, SuperNova, Window-Eyes)
// and speaks through ITS client, fully out-of-process. Nothing synthesizes audio
// inside the game, so there is no in-process audio endpoint to fight Godot's own
// output — which is exactly what made prism.dll crackle (it CoInitialize'd SAPI
// while probing backends, and that audio contended with Godot's WASAPI).
//
// We call Tolk_TrySAPI(false) so Tolk itself never loads SAPI/COM. If no reader is
// running, init() returns false and the GDScript side falls back to Godot's own
// DisplayServer TTS (which never crackled). All calls run on the game main thread.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>

#include <string>

#include "prism_native.h"

namespace {

// Tolk C ABI (wide strings). x64 has a single calling convention, so plain
// function-pointer types match Tolk's __cdecl exports.
typedef void (*pfn_void)();
typedef bool (*pfn_bool_void)();
typedef void (*pfn_void_bool)(bool);
typedef const wchar_t *(*pfn_detect)();
typedef bool (*pfn_output)(const wchar_t *, bool);
typedef void (*pfn_silence)();

struct State {
    HMODULE dll = nullptr;
    pfn_void load = nullptr;
    pfn_void unload = nullptr;
    pfn_void_bool trySAPI = nullptr;
    pfn_detect detect = nullptr;
    pfn_output output = nullptr;
    pfn_silence silence = nullptr;
    bool ready = false;
    std::string name; // active reader name (utf-8), for backend_name()
    // same-text guard (drops an identical re-announce within a short window)
    std::wstring last_text;
    unsigned long long last_tick = 0;
};
State g;

// Load Tolk.dll: by name first (search path), then from the folder this module
// (prism_gdextension.dll) lives in — i.e. next to the game exe.
HMODULE load_tolk_dll() {
    HMODULE h = LoadLibraryA("Tolk.dll");
    if (h) return h;
    HMODULE self = nullptr;
    if (GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS |
                               GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           reinterpret_cast<LPCSTR>(&load_tolk_dll), &self)) {
        char path[MAX_PATH];
        DWORD n = GetModuleFileNameA(self, path, MAX_PATH);
        if (n > 0 && n < MAX_PATH) {
            std::string p(path);
            size_t slash = p.find_last_of("\\/");
            if (slash != std::string::npos) {
                std::string full = p.substr(0, slash + 1) + "Tolk.dll";
                h = LoadLibraryA(full.c_str());
            }
        }
    }
    return h;
}

std::wstring to_utf16(const char *utf8) {
    if (!utf8) return std::wstring();
    int len = MultiByteToWideChar(CP_UTF8, 0, utf8, -1, nullptr, 0);
    if (len <= 1) return std::wstring();
    std::wstring w(static_cast<size_t>(len - 1), L'\0'); // len counts the null terminator
    MultiByteToWideChar(CP_UTF8, 0, utf8, -1, &w[0], len);
    return w;
}

std::string narrow(const wchar_t *w) {
    if (!w) return std::string();
    int len = WideCharToMultiByte(CP_UTF8, 0, w, -1, nullptr, 0, nullptr, nullptr);
    if (len <= 1) return std::string();
    std::string s(static_cast<size_t>(len - 1), '\0');
    WideCharToMultiByte(CP_UTF8, 0, w, -1, &s[0], len, nullptr, nullptr);
    return s;
}

} // namespace

namespace prismnat {

bool init() {
    if (g.ready) return true;
    g.dll = load_tolk_dll();
    if (!g.dll) return false;

    g.load = reinterpret_cast<pfn_void>(GetProcAddress(g.dll, "Tolk_Load"));
    g.unload = reinterpret_cast<pfn_void>(GetProcAddress(g.dll, "Tolk_Unload"));
    g.trySAPI = reinterpret_cast<pfn_void_bool>(GetProcAddress(g.dll, "Tolk_TrySAPI"));
    g.detect = reinterpret_cast<pfn_detect>(GetProcAddress(g.dll, "Tolk_DetectScreenReader"));
    g.output = reinterpret_cast<pfn_output>(GetProcAddress(g.dll, "Tolk_Output"));
    g.silence = reinterpret_cast<pfn_silence>(GetProcAddress(g.dll, "Tolk_Silence"));

    if (!g.load || !g.detect || !g.output) return false;

    // Keep Tolk off SAPI: its SAPI backend is the one that opens an in-process
    // audio path. Set this BEFORE Tolk_Load so SAPI is never loaded at all.
    if (g.trySAPI) g.trySAPI(false);
    g.load();

    const wchar_t *nm = g.detect();
    if (!nm) {
        // No actual screen reader running -> let GDScript use DisplayServer TTS.
        if (g.unload) g.unload();
        return false;
    }
    g.name = narrow(nm);
    g.ready = true;
    return true;
}

const char *backend_name() {
    if (!g.ready) return "none";
    return g.name.empty() ? "screen reader" : g.name.c_str();
}

void speak(const char *utf8_text, bool interrupt) {
    if (!g.ready || !g.output || !utf8_text) return;
    std::wstring w = to_utf16(utf8_text);
    if (w.empty()) return;
    // Drop an identical re-announce within ~120ms (a few screens re-fire the
    // focused item). Different text always goes through.
    unsigned long long now = GetTickCount64();
    if (g.last_text == w && (now - g.last_tick) < 120) {
        g.last_tick = now;
        return;
    }
    g.last_text = w;
    g.last_tick = now;
    // Tolk_Output sends both speech and braille (no-ops whichever the reader
    // lacks). interrupt=true cancels current speech first.
    g.output(w.c_str(), interrupt);
}

void stop() {
    if (g.ready && g.silence) g.silence();
}

bool is_speaking() {
    // Not used by the mod; Tolk_IsSpeaking exists but we don't need it.
    return false;
}

void set_rate(float) {
    // Speech rate is controlled inside the screen reader itself.
}

void shutdown() {
    if (g.ready && g.unload) g.unload();
    g.ready = false;
    // Leave Tolk.dll loaded for the process lifetime.
}

} // namespace prismnat
