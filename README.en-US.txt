VAL-TrueRes - Primary Monitor Resolution Quick Switch Tool
=====================================

Purpose:
    On any PC, switch the "primary monitor" resolution to a given value in one click,
    no matter how many displays are connected or whether Windows detects them correctly.
    Built in as well: a monitor-disable status lamp and a VALORANT true-stretch tutorial.

Download & install:
    - Regular users: go to the repository's "Releases" page
      (https://github.com/lIIIlIlllI/Val-TrueResTool/releases) and download
      the TrueRes.exe attached to the latest release. Just double-click it to
      run - no installer needed (.NET Framework ships with Windows 10/11).
      The exe is unsigned: if SmartScreen warns, click
      "More info" -> "Run anyway".
    - Build from source: git clone, then run build.ps1 with PowerShell
      (see the "Rebuild" section below).
Window layout (landscape, two columns):
    Left column (top to bottom):
    0. Top: current primary-monitor resolution info
    1. Native row: 1920x1080 / 2560x1440 / 3840x2160 (the three major native resolutions)
    2. Overscan row: 1280x720 / 1024x768
    3. 4:3 row: 1440x1080 / 1920x1440 / 2880x2160
    4. Other row: 1568x1080 / 1680x1050 / 2088x1440 / 2090x1440
    5. Custom row: 3 custom slots (default text "To be added")
       - Type width/height then press "Add custom slot": saved to save_custom_res.json
       - Right-click a custom button to clear that slot
    6. Refresh-rate settings:
       - Default (unchecked): auto-detect the highest refresh rate supported per resolution
       - Check "Manually specify refresh rate": every button uses the value in the box
         (default off, default 60, range 24-1000)
       - The red explanation text sits right below the refresh-rate row
    7. Bottom: the operation log area (fills the remaining space)
    Right column:
    0. Top: font-size buttons "a" (smaller) / "A" (larger) (step 1.5pt, range 10.5-19.5pt;
       the whole UI scales proportionally and is stored in save_settings.json) and the
       language dropdown; below that a "theme mode" row: three buttons inside a bordered
       box (Follow system / Light / Dark), click to switch; the current mode is shown
       bold + highlighted (default: follow system)
    1. Install button "Install & create shortcut":
       - Creates Val-TrueRes under the user's Documents folder and copies the exe plus
         save_custom_res.json into it
       - Creates a Start-menu shortcut (name follows the language, e.g. ".Val Stretch
         Tool"; the leading dot keeps it at the top of the Start menu)
       - Hint text below the button explains what it does and how to open it later
       - On startup the app checks "Documents\Val-TrueRes": only when the folder is
         completely missing do two reminder dialogs appear (titles "Reminder (1/2)" and
         "Reminder (2/2)"; no X button - you must press "Got it"); never shown when the
         folder exists. On first launch they come after the language chooser
    2. Monitor-disable check lamp row (Green = all disabled / Yellow = some still enabled /
       Red = none disabled / Gray = query failed / no monitor found):
       - For Yellow/Red a line of text appears under the lamp explaining how to disable
         monitors in Device Manager (right-click Start -> Device Manager -> Monitors ->
         right-click each monitor -> Disable device)
       - Below the lamp row: an "Auto-check" checkbox (default on: refreshes the lamp on
         startup and when the window regains focus; state stored in save_settings.json)
         and a "Re-check" button (works regardless of the checkbox, forces one refresh)
       - Detection: WMI query of all monitor devices (Win32_PnPEntity, PNPClass='Monitor');
         ConfigManagerErrorCode = 22 means the device is "disabled"
       - Auto-refresh: on startup, when the window regains focus (throttled to once per
         3 seconds; can be turned off via "Auto-check"), and on language switch;
         refresh manually with the "Re-check" button
    3. Bottom: the true-stretch tutorial button: opens a paged text tutorial
       (see next section)
Window size:
    - The border is freely resizable (minimum 1120x700); the log and the bottom-right
      block fill the remaining space
    - Enlarging the font auto-enlarges the window when content overflows

True-stretch tutorial (paged dialog):
    - Button position: bottom of the right column (under the monitor-check lamp)
    - 8 pages: core idea & overview / step 1 disable all monitors / step 2 create a
      custom resolution (CVT-RB timing) / step 2 (cont.) GPU scaling settings /
      steps 3-4 open the game & desktop overscan resolution / steps 5-6 Windowed ->
      Apply, Windowed Fullscreen -> Apply / step 7 switch to final 4:3 / notes & video source
    - Key warnings in the tutorial are shown in red bold text
    - Links inside the tutorial text (the video, the GitHub feedback page) are clickable
      hyperlinks that open in the system's default browser
    - Navigation: Previous / Next buttons plus a page counter; Enter = next
      (last page = close)
    - The tutorial follows the latest VALORANT true 4:3 stretch procedure (8 steps;
      order matters):
      1) disable all monitors in Device Manager (the lamp turns green when done) ->
      2) create a custom resolution (high-res/high-refresh monitors may need the
      timing mode changed to CVT-RB (reduced blanking), because of bandwidth and DSC
      (Display Stream Compression) limits; not every monitor can do 4:3, but it's
      worth trying) -> 3) open the game: Settings -> Video -> General -> 4) switch
      the desktop to an overscan resolution (1280x720 or 1024x768; if one fails,
      try the other) -> 5) in game set "Windowed" + aspect "Fill" + Apply -> 6) then
      set "Windowed Fullscreen" + "Fill" + Apply -> 7) back in the lobby, switch the
      desktop to your desired 4:3 (do NOT press Apply again!) -> Alt+Tab back into
      the game -> done
      Note: "Apply" is pressed exactly twice in total (Windowed and Windowed
      Fullscreen); after every game restart, redo steps 3-7 together with this tool
    - Tutorial video (audio is in Chinese):
      "想拉伸？Valorant 13.01版本後【真4:3】設定教學!!" (channel: x3Nyan)
      https://www.youtube.com/watch?v=5N2VTZ1GOG4

Dark / light theme:
    - Three theme buttons (Follow system / Light / Dark) in one bordered row;
      the current mode is bold + highlighted
    - "Follow system" reads Windows AppsUseLightTheme and follows changes when the
      window regains focus
    - Dark mode: pure-black background with soft light-gray text (not pure white);
      the info line uses sky blue so it stays readable on black
    - The mode is stored in save_settings.json

Language support (4 languages: Traditional Chinese / English / Japanese / Korean):
    - First launch: a language chooser dialog (no X; you must pick one) whose buttons
      show native names; the detected system language is the Enter default; the choice
      is saved to save_settings.json (shown only once)
    - Later launches reuse the saved language
    - The language dropdown at the top right switches instantly and is remembered
    - Per-language UI fonts: zh/en -> Microsoft JhengHei UI, ja -> Meiryo UI,
      ko -> Malgun Gothic
    - Start-menu shortcut name follows the language (e.g. ".Val Stretch Tool"); after
      installing, switching language inside the app renames the old shortcut
    - Translations live in standard .NET resx files (i18n\Lang.<culture>.resx), loaded
      and cached at runtime by I18n.cs; missing keys fall back to English;
      adding a language: 1) add i18n\Lang.<culture>.resx 2) add the code to $cultures
      in build.ps1 3) register display name + UI font in I18n.Cultures

Command-line mode (advanced / debugging):
    TrueRes.exe --info          show the current primary resolution
    TrueRes.exe 1280 720        switch to 1280x720 (auto highest refresh rate)
    TrueRes.exe 1280 720 360    switch to 1280x720 @ 360Hz

How it works:
    - EnumDisplayDevices finds the primary device; only the primary is ever changed
    - All supported display modes are enumerated first:
      * auto mode: pick the highest refresh rate for that resolution
      * manual mode: pick the closest one not above the target (or the highest)
    - If no matching mode exists, the current settings are patched as a base
      (best effort) and the driver's return code is logged

About "native resolution":
    Windows APIs cannot reliably report a monitor's "recommended resolution"
    (some 2K panels advertise 4K in their EDID), so the first row offers the three
    major native resolutions directly.

Rebuild:
    Right-click build.ps1 -> Run with PowerShell
    (Uses the .NET Framework built-in csc.exe; i18n\*.resx files are embedded into the
     exe; produces a single portable TrueRes.exe for Windows 10/11 with no runtime
     install and no resx files needed; also references the system-bundled
     System.Management.dll for the WMI monitor check)

Files:
    TrueRes.exe           main program (built output)
    Program.cs            window UI + main logic + CLI + custom-res store + monitor lamp
                          + true-stretch tutorial dialog
    Display.cs            display P/Invoke (EnumDisplaySettings / ChangeDisplaySettingsEx etc.)
    MonitorCheck.cs       monitor-disable status check (WMI Win32_PnPEntity)
    I18n.cs               i18n module: resx loading (cache + fallback), locale detection,
                          language / font size / theme settings persistence
    i18n\                 translation resources Lang.zh-TW / en-US / ja-JP / ko-KR .resx
                          (standard resx format, editable in the VS resource editor,
                          embedded into the exe at build time)
    Theme.cs              dark/light theme (follow/light/dark + dark palette constants
                          + lamp colors)
    build.ps1             build script
    README.zh-TW.txt      Traditional Chinese README
    README.en-US.txt      this file (English)
    README.ja-JP.txt      Japanese README
    README.ko-KR.txt      Korean README
    save_custom_res.json  custom resolution store (auto-created on first add,
                          next to the exe)
    save_settings.json    language / font size / theme / monitor auto-check settings
                          (auto-created on first launch, next to the exe)

GitHub & feedback:
    - Repository: https://github.com/lIIIlIlllI/Val-TrueResTool
    - If you find any translation or content errors in the app or the tutorial,
      please leave a comment on the GitHub page