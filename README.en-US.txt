================================================================================
VAL-TrueRes - Main Monitor Resolution Quick Switch Tool
================================================================================

[Purpose]
  Switch the primary monitor's resolution to a specified value with one click
  on any computer, regardless of the number of connected monitors or whether
  Windows correctly detects the monitor specifications.
  Also includes a monitor-disable status indicator and a VALORANT true-stretch guide.

[Download and Installation]
  - General users:
      Visit the Releases page and download the TrueRes.exe included with the
      latest release. Double-click it to run; no installation is required
      (.NET Framework is built into Windows 10/11).
      https://github.com/lIIIlIlllI/Val-TrueResTool/releases
      Note: The program is unsigned. If SmartScreen appears, click
      "More info" -> "Run anyway".
  - Build from source:
      After git clone, right-click build.ps1 -> Run with PowerShell
      (see "Recompiling" below).

[Window Layout (Horizontal, Two Columns)]
  ■ Left column (top to bottom)
    0. Top: Current primary monitor resolution information
    1. Native row: 1920x1080 / 2560x1440 / 3840x2160 (three common native resolutions)
    2. Lower-resolution row: 1280x720 / 1024x768
    3. 4:3 row: 1440x1080 / 1920x1440 / 2880x2160
    4. Other row: 1568x1080 / 1680x1050 / 2088x1440 / 2090x1440
    5. Custom row: 3 custom slots (display "Not added" by default)
       - Enter the width and height, then click "Add Custom Resolution";
         the values are immediately saved to save_custom_res.json.
       - Right-click a custom-resolution button to clear that slot.
    6. Refresh rate settings:
       - Default (unchecked): Automatically detect the highest refresh rate
         supported by the primary monitor at each resolution.
       - Check "Manually specify refresh rate": all resolution buttons use
         the refresh rate entered in the box on the right
         (off by default; default value 60; range 24~1000).
       - A red usage note appears directly below the refresh rate settings.
       - Refresh-rate hint dialog: when the refresh rate actually applied this time is
         lower than the historically detected maximum (or no matching mode is found),
         a hint dialog appears and auto-closes after 1 second ([OK] closes it early);
         the content is also written to the log file for later review.
       - If the target refresh rate is missing from the enumerated mode list (e.g. a
         refresh rate of a custom resolution added in the NVIDIA Control Panel), the
         tool first validates driver support via CDS_TEST and applies it by override
         when accepted (the log shows "driver supports ... applied via override");
         in auto mode it also probes a common ladder above the enumerated maximum
         (200/240/300/360/400/480/600 Hz)
       - The checked state and the entered refresh rate are saved in save_settings.json and restored on the next launch (the checkbox is never auto-unchecked)
    7. Bottom: Operation log (automatically fills the remaining space)

  ■ Right column (top to bottom)
    0. Top:
       - Font-size buttons "a" (smaller) / "A" (larger)
         (1pt increments, range 6~40pt, default 12pt; all text - buttons, frames,
         spacing and line spacing - scales proportionally together; settings are
         saved in save_settings.json).
       - Language drop-down menu.
       - A separate "Theme mode" row below, with three buttons inside a
         rectangular frame: "Follow system / Light / Dark".
         Click to switch immediately. The active mode is shown in bold with
         a highlighted background (default: Follow system).
    1. "Install & Create Shortcut" button:
       - Creates Val-TrueRes in the user's Documents folder and copies the
         program itself and save_custom_res.json into it.
       - Creates a Start Menu shortcut for the current language:
         Traditional Chinese ".Val拉伸工具", English ".Val Stretch Tool",
         Japanese ".Val引き伸ばしツール", Korean ".Val스트레칭 도구".
         The leading period places it near the top of the Start Menu.
       - Help text below the button explains that settings are retained and
         how to launch the program later.
       - Install-directory self-migration: when a copy is launched from another
         directory and Documents\Val-TrueRes already holds an installed copy, the
         installed copy is launched and this process exits; if the installed copy
         is older, the newer file is copied over first.
       - At startup, checks the "Documents\Val-TrueRes" folder:
         only if the folder does not exist at all, two reminder dialogs appear
         consecutively (titles: "Reminder (1/2)" and "Reminder (2/2)").
         The dialogs have no X button; click "Got it" to continue.
         No reminders appear if the folder exists, even if TrueRes.exe is absent.
         On first launch, the reminders appear after the language-selection dialog.
    2. Monitor-disable status indicator row:
       - Green = all monitors disabled / Yellow = some monitors still enabled /
         Red = no monitors disabled / Gray = query failed or no monitors detected.
       - When the indicator is yellow or red, an instruction line appears below:
         right-click [Start] -> [Device Manager] -> [Monitors] ->
         right-click each monitor -> [Disable device].
       - Below the indicator are an "Automatic check" checkbox
         (enabled by default; refreshes the indicator at startup and when the
         window receives focus; saved in save_settings.json) and a
         "Check again" button (forces a new check at any time, regardless
         of the checkbox state).
       - Detection method: WMI query of monitor devices
         (Win32_PnPEntity, PNPClass='Monitor').
         ConfigManagerErrorCode=22 means the device is disabled in Device Manager.
       - Automatic refresh: at startup, when the window receives focus
         (at most once every 3 seconds; can be disabled using "Automatic check"),
         and when the language changes. Manual refresh: click "Check again".
    3. Bottom: "VALORANT True Stretch Guide" button.
       Click to open the paginated text guide (see below).

[Window Size]
  - The window can be resized by dragging its borders (minimum size: 1120x700).
    The log area and lower-right section automatically fill the remaining space.
  - If enlarging the font with "A" causes content to exceed the window,
    the window automatically expands in width and height.

[True Stretch Guide (Paginated Dialog)]
  - Button location: bottom of the right column, below the monitor status indicator.
  - The dialog contains 8 pages:
      Core concepts and workflow overview /
      Step 1: Disable all monitors /
      Step 2: Create a custom resolution (CVT-RB timing) /
      Step 2 supplement: GPU scaling settings /
      Steps 3-4: Launch the game -> change the desktop to a lower resolution /
      Steps 5-6: Windowed -> Apply; Windowed Fullscreen -> Apply /
      Step 7: Switch back to the 4:3 resolution /
      Notes and video source.
  - Important warnings in the guide are displayed in bold red text.
  - Links in the guide (tutorial video and GitHub feedback page) are clickable
    and open in the system's default browser.
  - Navigation: "Previous" and "Next" buttons with a page number.
    Enter = next page (on the last page, Enter closes the dialog).
  - The guide follows the current VALORANT true 4:3 stretch procedure
    (7 steps; do not change the order):
      1. Disable all monitors in Device Manager (the indicator turning green
         confirms that the requirement is met).
      2. Create a custom resolution. High-resolution, high-refresh-rate
         monitors may require changing the timing mode to CVT-RB because of
         bandwidth and DSC limitations. Not every monitor supports 4:3, but
         it is worth trying.
      3. Launch the game: Settings -> Video -> General.
      4. Change the desktop to a lower resolution (1280x720 or 1024x768;
         if one does not work, try the other).
      5. Set the game to "Windowed" + aspect ratio "Fill" -> Apply.
      6. Then set it to "Windowed Fullscreen" + "Fill" -> Apply.
      7. Return to the lobby, change the desktop to the desired 4:3 resolution
         (do not click Apply again!) -> Alt+Tab back to the game -> Done.
      Note: Click [Apply] only twice in total: once for Windowed and once for
      Windowed Fullscreen. Repeat steps 3-7 with this tool every time the
      game is restarted.
  - Tutorial video (spoken language: Chinese):
      "想拉伸？Valorant 13.01版本後【真4:3】設定教學!!" (Channel: x3Nyan)
      https://www.youtube.com/watch?v=5N2VTZ1GOG4

[Light and Dark Themes]
  - Three buttons (Follow system / Light / Dark) on a separate row inside
    a rectangular frame. Click to switch immediately; the active button is
    bold and highlighted.
  - Default: "Follow system". Reads the Windows AppsUseLightTheme setting.
    When Windows switches between light and dark mode, the app follows the
    system theme when its window receives focus.
  - Dark mode applies throughout the interface, including forms, buttons,
    the log area, and context menus. The background is black and text is
    soft light gray (not pure white). The primary-monitor information row
    uses sky blue to keep it readable against the black background.
  - The selected mode is saved in save_settings.json and restored next time.

[Language Support (Traditional Chinese / English / Japanese / Korean)]
  - First launch: a language-selection dialog appears first (no X button;
    one language must be selected). Buttons show the native language names:
    "繁體中文" / "English (US)" / "日本語" / "한국어".
    The detected system locale determines the default selection for Enter.
    The choice is saved to save_settings.json; this dialog appears only once.
  - Later launches: the saved language in save_settings.json is reused;
    the selection dialog does not appear again.
  - A language drop-down in the upper-right corner allows switching at any
    time; changes apply immediately and are saved.
  - Localized UI fonts:
    Chinese/English -> Microsoft JhengHei;
    Japanese -> Meiryo UI; Korean -> Malgun Gothic.
    The font changes automatically with the selected language.
  - Start Menu shortcut names follow the selected language:
      Traditional Chinese ".Val拉伸工具" / English ".Val Stretch Tool" /
      Japanese ".Val引き伸ばしツール" / Korean ".Val스트레칭 도구".
      If the language is changed after installation, the program automatically
      renames the existing Start Menu shortcut.
  - Translation resources use the standard .NET resx format
    (i18n\Lang.<culture>.resx). I18n.cs loads and caches them at runtime;
    missing keys fall back to English.
    To add a language:
      1. Add i18n\Lang.<culture>.resx.
      2. Add the culture code to $cultures in build.ps1.
      3. Register the display name and UI font in I18n.Cultures.

[Command-Line Mode (Advanced / Debugging)]
  TrueRes.exe --info          Display the current primary monitor resolution
  TrueRes.exe 1280 720        Switch to 1280x720 (automatically detect highest refresh rate)
  TrueRes.exe 1280 720 360    Switch to 1280x720 @ 360Hz
  TrueRes.exe --selftest-layout  Layout self-check (prints PASS/FAIL per control position)
  (The TRUE_RES_INSTALL_DIR environment variable overrides the install directory; for testing.)

[Operation Logic]
  - Uses EnumDisplayDevices to find the primary display device.
    Only the primary monitor is changed; other monitors are not affected.
  - Enumerates all display modes supported by the primary monitor:
      * Automatic mode: choose the highest refresh rate for the resolution.
      * Manual mode: choose the closest refresh rate that does not exceed
        the entered value (if all available rates exceed it, choose the highest).
  - If Windows cannot detect an exact matching mode, the program still makes
    a best-effort attempt based on the current settings and records the
    display driver's return result in the log.

[About "Native Resolution"]
  Windows public APIs cannot reliably retrieve a monitor's "recommended
  resolution". Some 2K monitors advertise 4K in their EDID, so blindly
  selecting the highest mode may choose the wrong resolution.
  Therefore, the first row provides three common native-resolution buttons.

[Log File (For Bug Reports)]
  - The program writes every software message (success and failure, with level and
    timestamp) to a log file next to the exe. A new file is created on every launch,
    named TrueRes_yyyyMMdd_HHmmss.log.
  - Only the five most recent log files are kept; the oldest ones are deleted first.
  - If the exe directory is not writable, the log falls back to the system temp directory.
  - On an unhandled exception the program shows a dialog with the exception message and
    also writes it to the log.
  - When reporting a problem, please attach the matching log file or copy the relevant lines.
  - Update check: at startup the latest Release tag is queried via the GitHub API.
    A new version shows a dialog with a download link (skippable); when already latest
    no dialog appears; a failed query is skipped silently and the reason is logged.

[Recompiling]
  Right-click build.ps1 -> Run with PowerShell.
  (Uses the .NET Framework built-in csc.exe. The i18n\*.resx files are embedded
  into the executable during compilation, producing a single TrueRes.exe.
  Copy it to any Windows 10/11 computer and run it directly; no framework
  installation or resx files are required. The system's built-in
  System.Management.dll is also referenced for WMI monitor detection.)

[Files]
  TrueRes.exe           Main program (generated after compilation)
  Program.cs            Window interface + main logic + command-line mode
                        + custom resolution storage + monitor indicator
                        + true-stretch guide dialog
  Display.cs            Display P/Invoke (EnumDisplaySettings /
                        ChangeDisplaySettingsEx, etc.)
  MonitorCheck.cs       Monitor-disable status check (WMI Win32_PnPEntity)
  I18n.cs               i18n module: resx loading (cache + fallback),
                        locale detection, language/font-size/theme settings
  i18n\                 Four language resources: Lang.zh-TW / en-US /
                        ja-JP / ko-KR .resx (standard resx format; editable
                        with Visual Studio resource tools; embedded at build)
  Theme.cs              Light/dark themes (follow system/light/dark,
                        dark-theme color constants and indicator colors)
  build.ps1             Build script
  README.zh-TW.txt      Traditional Chinese version
  README.en-US.txt      English version
  README.ja-JP.txt      Japanese version
  README.ko-KR.txt      Korean version
  save_custom_res.json  Custom-resolution save file (created automatically
                        when the first custom resolution is added; stored
                        in the same directory as the exe)
  save_settings.json    Settings for language, font size, theme, automatic monitor
                        checks, and manual refresh-rate state (created on first launch; stored in
                        the same directory as the exe)
  save_detected_hz.json Record of the highest refresh rate historically detected per
                        resolution (created on first launch; used by the refresh-rate
                        hint; stored in the same directory as the exe)
  TrueRes_yyyyMMdd_HHmmss.log  Run log file (new per launch; five newest kept; stored next to the exe)

[Disclaimer and Usage Warnings]
  - Unofficial third-party tool: VAL-TrueRes is an independently developed
    third-party desktop utility. It is not affiliated with, sponsored by,
    endorsed by, or authorized by Riot Games, VALORANT, Microsoft, or any
    graphics-card or monitor manufacturer.
  - During-match restrictions: Never change the resolution or operate this
    tool during a match, while matchmaking is in progress, on a loading
    screen, or during anti-cheat scanning. Finish changing and verifying
    the resolution before entering the matchmaking queue, or wait until
    you have finished using the tool and left the match before queuing again.
  - Account and hardware risks: The author is not responsible for account
    warnings, bans, rating losses, black screens, out-of-range signals,
    driver resets, or any other damage resulting from use of this tool,
    custom timings, or the stretch procedure. The software is provided
    "AS IS", without any warranty.

[Copyright and Attribution]
  - All rights reserved:
    Copyright (c) 2026 x3Nyan (GitHub: lIIIlIlllI)
    This repository does not grant an open-source or modification license.
    Without prior written permission from the copyright holder, modifying,
    adapting, reverse-engineering, redistributing, or commercially using
    this software in any form is strictly prohibited.
    (Note: This repository currently does not include a separate LICENSE file;
    this notice governs the use of its contents.)
  - Third-party trademarks and materials:
    Trademarks and copyrights for "VALORANT", "Windows", ".NET Framework",
    hardware models, and tutorial videos belong to their respective owners
    and are mentioned for reference only.

[GitHub and Feedback]
  - Repository: https://github.com/lIIIlIlllI/Val-TrueResTool
  - If you find translation errors or inaccuracies in the software or guide,
    please report them on the GitHub page.
================================================================================
