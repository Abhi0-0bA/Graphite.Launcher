#Requires AutoHotkey v2.0
#SingleInstance Force

; Win + E opens Files instead of Windows Explorer.
#e::Run EnvGet("LOCALAPPDATA") "\Microsoft\WindowsApps\files-stable.exe"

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
