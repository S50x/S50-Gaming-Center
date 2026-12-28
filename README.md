# S50 Gaming Center

A gaming control center for this PC (Ryzen 7 9800X3D · RTX 4070 Ti SUPER · MSI PRO X870-P), based on the idea of
[RX16 Control Center](https://github.com/S50x/RX16-Control-Center). Glass (acrylic) window, side menu,
NZXT-style dashboard, Arabic / English with RTL, floating overlay (Ctrl+Shift+O), tray icon.

## Run
`S50 Gaming Center.exe` (`--tray` starts it hidden in the tray). Settings: `%ProgramData%\S50GamingCenter\config.json`.

## Build
`powershell -ExecutionPolicy Bypass -File source\build.ps1` — uses the C# compiler that ships with Windows
(.NET Framework 4.8), draws the S50 icon and makes `app\S50.exe`, the program itself. `S50 Gaming Center.exe` is a small
launcher in C and needs Microsoft C++; without it start `app\S50.exe` directly. `pwsh -File source\test.ps1` runs the tests.

## Where the readings come from
| Reading | Source |
|---|---|
| GPU temp, load, clocks, power, fan, VRAM, per-app GPU % | NVIDIA NVML (driver), no admin |
| CPU load, effective clock | Windows (GetSystemTimes, Processor Information counters) |
| RAM, disks, network, ping (1.1.1.1), top processes | Windows APIs |
| FPS, 1 % low, GPU busy per frame | `app\presentmon\PresentMon.exe` 2.6.1 (Intel, MIT), Windows event tracing, no injection |
| Drive health, temperature, life, data written | Windows Storage (WMI) + the NVMe health log, read only |
| Game sizes | Steam `appmanifest` and Epic `.item` files |
| Newest NVIDIA driver | NVIDIA's driver search, once a day (can be turned off) |
| CPU temp/power (AMD and Intel), board fans | `app\lib\LibreHardwareMonitorLib.dll` 0.9.6 (MPL-2.0) + PawnIO driver; needs admin. Log: `%ProgramData%\S50GamingCenter\log.txt` |
| NZXT fans | USB, no driver. Smart Device V1 / V2, Grid+ V3, RGB & Fan Controller, Control Hub, Kraken X2 / X3 / Z3 / 2023 / Elite. Only shown, not controlled, while NZXT CAM is open |

## Layout
| Path | |
|---|---|
| `source\S50.cs` | entry point, tray, hotkey, config, overlay tiles, messages from the UI |
| `source\Window.cs` | glass WebView2 window |
| `source\Sensors.cs` | all hardware readings |
| `source\Overlay.cs` | floating overlay (from RX16) |
| `source\Fans.cs` | fan engine (profiles, curves, safety floors, emergency 100 %), auto silent mode |
| `source\Nzxt.cs` | NZXT fan hubs and Kraken coolers |
| `source\Gaming.cs` | game detection, FPS reader, bottleneck detector, gaming mode (undone via `restore.json` after a crash) |
| `source\Tasks.cs` | scheduled tasks: `S50GamingCenter\Launch` (elevated, no UAC) and `\Startup` |
| `source\History.cs` | session reports, energy per day, dust detector |
| `source\Health.cs` | alerts, and the one-second loop behind energy, dust and alerts |
| `source\Updater.cs` | checks the GitHub releases and runs the new Setup when asked |
| `source\launcher.c` | `S50 Gaming Center.exe`: starts `app\S50.exe` with a clean environment |
| `source\test.ps1` | security tests, also run by GitHub before every release |
| `source\release.ps1` | builds the app and its Setup (`source\setup.iss`, Inno Setup 6) |
| `source\Popup.cs` | the app's own corner notification (Windows toasts are off on this PC) |
| `source\System.cs` | drives + health, installed game sizes, my games (list, covers, start), power plans, NVIDIA driver check |
| `source\Xbox.cs` | games of the Xbox app and the Microsoft Store |
| `source\Leftovers.cs` | what uninstalled games left behind; the user's choice goes to the Recycle Bin |
| `app\ui\index.html` | the interface: dashboard, gaming, fans, settings |
| `app\ui\pages.js` | power, storage, sessions, dust, alerts, updates |

## Phases
1. Sensors, glass UI, AR/EN, S50 logo, overlay — **done**
2. Fans (LHM, NCT6687D + NVIDIA), auto silent mode, elevated start via Task Scheduler — **done**
3. FPS (PresentMon), game detection, gaming mode, bottleneck detector — **done**
4. Session reports, dust detector, alerts, NVIDIA driver check, power + storage pages — **done**

## Updating without a UAC prompt
```powershell
powershell -ExecutionPolicy Bypass -File source\build.ps1; & '.\app\S50.exe'
```

## What is saved (`%ProgramData%\S50GamingCenter`)
- `sessions\*.json`: one report per game of 2 minutes or more. The 1 % low there is the 99th percentile over the whole session; the live one is the mean of the slowest 1 % of the last minute.
- `energy.json`: watt-hours per day, CPU package + graphics card only (not the whole PC).
- `cooling.json`: dust detector. Under a steady load for 3 minutes it stores `(chip - board temperature) / watts * sqrt(fan)`; the first 5 days are the reference, the last 3 are compared with it. 5 degrees = weaker, 8 = clean it.
- `covers\`: game pictures from the picture servers of Steam and Epic, each asked for once.
- `installed.json`: the games S50 saw installed, to know which ones were removed.
- `alerts.json`: the last 50 alerts, also used so the same one doesn't repeat.

## Publishing an update
1. Raise `App.Version` in `source\S50.cs` by one (0.0.1, 0.0.2, ...) and commit it as `S50 Gaming Center <version>`.
   The text below that title becomes the notes shown in the app.
2. Push it to `main`. GitHub builds, runs the tests, makes the tag `v<version>` and publishes the release
   (`.github\workflows\release.yml`). A push without a new version releases nothing.
   If that failed: Actions > release > Run workflow on `main`. Pushing the tag yourself works too.

S50 looks at the project in `app\update.json` once a day and tells when a newer version is out. **Update now** downloads the
new Setup from that project's release, compares its SHA-256 with the one GitHub gives, and runs it. The Setup closes S50,
installs the new version and opens it again.

## Installing
Download `S50.Gaming.Center.Setup.<version>.exe` from the newest release and run it. Remove it from Windows Settings > Apps.
Settings and sessions are in `%ProgramData%\S50GamingCenter` and stay after an update or removal.

## Security
S50 runs as administrator, so nothing a normal program can change may steer it (`source\Safe.cs`):
- its data is in `%ProgramData%\S50GamingCenter`, writable by administrators only (without admin rights: `%APPDATA%`)
- the no-prompt start task only exists for the copy the Setup puts in Program Files
- the page may only load S50's own files, and only that page can give commands
- an update comes only from this project's releases, must match the SHA-256 GitHub gives, and is downloaded into the program folder.
  There is no second key: whoever can publish here can update every S50, so keep two-factor sign-in on for the GitHub account
- the launcher keeps settings of the user from loading other libraries into the elevated program (.NET profilers)

## Notes
- Lighting is left to MSI Center (Mystic Light); S50 doesn't touch RGB (removed in 0.4.0).
- If the app is force-killed, fans keep their last speed (never below the floors) until the app runs again or the PC restarts.
