#Requires AutoHotkey v2.0
#SingleInstance Force

; Win+E reuses the topmost Files window, including minimized windows.
#e::{
    FocusOrOpenFiles()
    KeyWait "e"  ; Ignore key repeat while Files starts.
}

FocusOrOpenFiles() {
    for hwnd in WinGetList("ahk_exe Files.exe") {
        try {
            ; Ignore tool windows and owned popups, such as a file operation dialog.
            if (WinGetExStyle(hwnd) & 0x80) || DllCall("GetWindow", "Ptr", hwnd, "UInt", 4, "Ptr")
                continue
            if WinGetMinMax(hwnd) = -1
                WinRestore hwnd
            WinActivate hwnd
            return
        } catch TargetError {
            ; The window closed during enumeration. Try the next one.
            continue
        }
    }

    ; The execution alias is absent if Files is not installed or enabled.
    alias := EnvGet("LOCALAPPDATA") "\Microsoft\WindowsApps\files-stable.exe"
    if FileExist(alias) {
        try {
            Run '"' alias '"'
        } catch {
            Run A_WinDir "\explorer.exe"
            return
        }
        WinWait "ahk_exe Files.exe", , 4
        return
    }

    Run A_WinDir "\explorer.exe"
}

; Mask the native Start action while preserving Windows key combinations.
*~LWin::Send "{Blind}{vkE8}"
*~RWin::Send "{Blind}{vkE8}"

; Choose the target only on a solo release. Checking the actual Command
; Palette UI process (not PowerToys itself) also covers a missing startup.
*~LWin Up::OpenOnSoloTap("LWin")
*~RWin Up::OpenOnSoloTap("RWin")

OpenOnSoloTap(key) {
    if (A_PriorKey != key)
        return

    ; Activate the registered protocol directly. A synthetic Space can
    ; reach a fullscreen player when the global shortcut is unavailable.
    if ProcessExist("Microsoft.CmdPal.UI.exe") {
        try {
            Run "x-cmdpal://"
            return
        }
    }
    Send "^{Esc}"
}
