#Requires AutoHotkey v2.0
#SingleInstance Force
; Publisher: Abhiraj Singh
; Standalone defaults use Windows Explorer. Graphite supplies typed
; arguments, never generated source code or commands based on notification text.
winTarget := A_Args.Length >= 1 ? A_Args[1] : "Palette"
fileTarget := A_Args.Length >= 2 ? A_Args[2] : "Explorer"
customPath := A_Args.Length >= 3 ? A_Args[3] : ""
managerPresses := 0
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

; Handle Explorer explicitly even if the previous manager broke native Win+E.
$#e::{
    global managerPresses
    managerPresses += 1
    try {
        FocusOrOpenManager()
    } finally {
        KeyWait "e"
    }
}

FocusOrOpenManager() {
    global fileTarget, customPath
    path := fileTarget = "Files" ? EnvGet("LOCALAPPDATA") "\Microsoft\WindowsApps\files-stable.exe"
        : fileTarget = "Custom" ? customPath : ""
    target := fileTarget = "Files" ? "Files.exe" : path
    if path != "" && FileExist(path) && RegExMatch(path, "i)\.exe$") {
        for hwnd in WinGetList("ahk_exe " target) {
            try {
                if (WinGetExStyle(hwnd) & 0x80) || DllCall("GetWindow", "Ptr", hwnd, "UInt", 4, "Ptr")
                    continue
                FocusWindow(hwnd)
                return
            } catch TargetError {
                continue
            }
        }
        try {
            Run '"' path '"'
            return
        }
    }
    FocusOrOpenExplorer()
}

FocusOrOpenExplorer() {
    ; Explorer also owns the desktop and taskbar. Only consider folder windows,
    ; in front-to-back order, including minimized windows on this desktop.
    for hwnd in WinGetList("ahk_exe explorer.exe") {
        try {
            cls := WinGetClass(hwnd)
            if cls != "CabinetWClass" && cls != "ExploreWClass"
                continue
            cloaked := 0
            if DllCall("dwmapi\DwmGetWindowAttribute", "Ptr", hwnd, "UInt", 14, "UInt*", &cloaked, "UInt", 4, "Int") = 0 && cloaked
                continue
            FocusWindow(hwnd)
            return
        } catch TargetError {
            continue
        }
    }
    Run '"' A_WinDir '\explorer.exe"'
    ; Keep this hotkey busy while Explorer creates its first window.
    WinWait "ahk_class CabinetWClass ahk_exe explorer.exe", , 2
}

; Leave Win combinations untouched. Use the registered URI instead of
; injecting a Space into whatever application happens to have focus.
#MaxThreadsPerHotkey 1
#HotIf winTarget = "Palette"
*~LWin::WaitForWinTap("LWin")
*~RWin::WaitForWinTap("RWin")
#HotIf

WaitForWinTap(key) {
    global managerPresses
    before := managerPresses
    ; Pass keys through, collect no text, and stop on the first other key-down.
    ; A_PriorKey alone loses the chord when the other key is released first.
    chord := InputHook("V L0 I1")
    chord.KeyOpt("{All}", "E")
    chord.KeyOpt("{vkE8}", "-E")
    chord.Start()
    try {
        Send "{Blind}{vkE8}"
        modified := GetKeyState("Ctrl", "P") || GetKeyState("Alt", "P")
            || GetKeyState("Shift", "P") || GetKeyState(key = "LWin" ? "RWin" : "LWin", "P")
        quick := KeyWait(key, "T0.4")
        solo := quick && !modified && chord.InProgress && before = managerPresses
    } finally {
        chord.Stop()
    }
    if !quick
        KeyWait key
    else if solo && A_PriorKey = key
        OpenOnSoloTap()
}

FocusWindow(hwnd) {
    if WinActive(hwnd)
        return
    if WinGetMinMax(hwnd) = -1
        WinRestore hwnd
    if !WinActive(hwnd)
        WinActivate hwnd
}

OpenOnSoloTap() {
    static lastRequest := 0
    if FocusVisiblePalette() {
        lastRequest := 0
        return
    }

    ; Only use the URI when no palette window can be focused.
    elapsed := A_TickCount - lastRequest
    if lastRequest && elapsed >= 0 && elapsed < 1000
        return
    try {
        Run "x-cmdpal://"
        lastRequest := A_TickCount
        return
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
            if !DllCall("IsWindowVisible", "Ptr", hwnd, "Int")
                continue
            cloaked := 0
            if DllCall("dwmapi\DwmGetWindowAttribute", "Ptr", hwnd, "UInt", 14, "UInt*", &cloaked, "UInt", 4, "Int") != 0 || cloaked
                continue
            FocusWindow(hwnd)
            return true
        } catch TargetError {
            continue
        }
    }
    return false
}
