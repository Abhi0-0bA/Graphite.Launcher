#Requires AutoHotkey v2.0
#SingleInstance Force
; Publisher: Abhiraj Singh
; Standalone defaults preserve the original preset. Graphite supplies typed
; arguments, never generated source code or commands based on notification text.
winTarget := A_Args.Length >= 1 ? A_Args[1] : "Palette"
fileTarget := A_Args.Length >= 2 ? A_Args[2] : "Files"
customPath := A_Args.Length >= 3 ? A_Args[3] : ""
if A_Args.Length >= 4 {
    owner := DllCall("OpenProcess", "UInt", 0x100000, "Int", 0, "UInt", Integer(A_Args[4]), "Ptr")
    if !owner
        ExitApp
    SetTimer CheckOwner, 2000
}

CheckOwner() {
    global owner
    if DllCall("WaitForSingleObject", "Ptr", owner, "UInt", 0) != 0x102
        ExitApp
}

#HotIf fileTarget != "Explorer"
#e::{
    FocusOrOpenManager()
    KeyWait "e"
}
#HotIf

FocusOrOpenManager() {
    global fileTarget, customPath
    path := fileTarget = "Files" ? EnvGet("LOCALAPPDATA") "\Microsoft\WindowsApps\files-stable.exe" : customPath
    target := fileTarget = "Files" ? "Files.exe" : path
    if target != "" {
        for hwnd in WinGetList("ahk_exe " target) {
            try {
                if (WinGetExStyle(hwnd) & 0x80) || DllCall("GetWindow", "Ptr", hwnd, "UInt", 4, "Ptr")
                    continue
                if WinGetMinMax(hwnd) = -1
                    WinRestore hwnd
                WinActivate hwnd
                return
            } catch TargetError {
                continue
            }
        }
        if FileExist(path) && RegExMatch(path, "i)\.exe$") {
            try {
                Run '"' path '"'
                return
            }
        }
    }
    Run A_WinDir "\explorer.exe"
}

; Leave Win combinations untouched. Use the registered URI instead of
; injecting a Space into whatever application happens to have focus.
#HotIf winTarget = "Palette"
*~LWin::Send "{Blind}{vkE8}"
*~RWin::Send "{Blind}{vkE8}"
*~LWin Up::OpenOnSoloTap("LWin")
*~RWin Up::OpenOnSoloTap("RWin")
#HotIf

OpenOnSoloTap(key) {
    static lastRequest := 0
    if A_PriorKey != key
        return
    if ProcessExist("Microsoft.CmdPal.UI.exe") {
        if FocusVisiblePalette()
            return

        ; URI activation can be asynchronous. Avoid another shell launch
        ; while the first request is still showing the palette.
        elapsed := A_TickCount - lastRequest
        if lastRequest && elapsed >= 0 && elapsed < 1000
            return
        try {
            Run "x-cmdpal://"
            lastRequest := A_TickCount
            return
        }
    }
    Send "^{Esc}"
}

FocusVisiblePalette() {
    for hwnd in WinGetList("ahk_exe Microsoft.CmdPal.UI.exe") {
        try {
            ; The Dock and settings windows share this process. Match the
            ; main palette only; a hidden palette may be DWM-cloaked while
            ; still reporting WS_VISIBLE, so never activate a cloaked HWND.
            if WinGetTitle(hwnd) != "Command Palette"
                continue
            if !DllCall("IsWindowVisible", "Ptr", hwnd, "Int") || WinGetMinMax(hwnd) = -1
                continue
            cloaked := 0
            if DllCall("dwmapi\DwmGetWindowAttribute", "Ptr", hwnd, "UInt", 14, "UInt*", &cloaked, "UInt", 4, "Int") != 0 || cloaked
                continue
            if !WinActive(hwnd)
                WinActivate hwnd
            return true
        } catch TargetError {
            continue
        }
    }
    return false
}
