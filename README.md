# DeX Display

Use your Mac (Intel or Apple silicon) as a **Samsung DeX** screen for a Galaxy phone. DeX opens in a resizable window or in full screen, and your Mac's keyboard, trackpad and speakers work with it.

<img src="docs/icon.png" width="96" alt="">

## How it works

Samsung ended the official "DeX for PC" app, and it never supported current Macs. From **One UI 8**, DeX runs on Android's built-in desktop mode, and that mode can show on a *virtual* display. [scrcpy](https://github.com/Genymobile/scrcpy) is a free, open-source tool. It creates that virtual display on the phone and streams it to the Mac. DeX Display wraps scrcpy in a double-click app with menus, setup help, Wi-Fi pairing and saved settings.

Nothing is installed on the phone, and your data stays on the cable or local network between your phone and Mac.

## Requirements

- A Samsung Galaxy phone with **One UI 8 or later** (Settings › About phone › Software information). On older versions, DeX only works on a real monitor.
- A Mac running macOS 10.15 or later.
- [Homebrew](https://brew.sh). The app uses it to install `scrcpy` (3.0 or later; use the newest version) and `adb`.

## Install

In Terminal on the Mac:

```bash
git clone <this repo> dex-display
cd dex-display
./scripts/install.sh
```

This puts **DeX Display.app** in Applications and adds a `dex-display` command. If `scrcpy` or `adb` is missing, it offers to install them.

## Set up the phone (once)

1. **Settings › About phone › Software information**: tap **Build number** 7 times.
2. **Settings › Developer options**: turn on **USB debugging**.
3. Connect the phone to the Mac with a USB cable, unlock it, and tap **Allow**. Tick "Always allow from this computer".

## Use it

Open **DeX Display** and choose **Start DeX**. The DeX desktop opens in a window. Close the window to stop. Any open apps go back to the phone's screen.

| Menu item | What it does |
|---|---|
| Start DeX | Opens DeX on the Mac |
| Switch phone to Wi-Fi | Moves the connection to Wi-Fi so you can unplug the cable. The app reconnects to the same address next time |
| Pair over Wi-Fi | Connects with no cable at all, using Android's Wireless debugging pairing code |
| Settings | Resolution, text size (DPI), frame rate, quality, full screen, phone-screen-off, audio, keyboard mode |

From Terminal: `dex-display start`, `dex-display wifi`, `dex-display pair`, `dex-display settings`, `dex-display doctor`.

### Tips

- **Text too big or too small?** Settings › Text and icon size. Lower numbers give more room. 160 suits most MacBook screens.
- **Sharp image on a Retina screen:** set the resolution to 2560x1600 and the DPI to 240.
- **Useful scrcpy shortcuts** (⌘ is the scrcpy key): ⌘F full screen, ⌘G resize to 1:1, ⌘C / ⌘V copy and paste between the Mac and the phone. Inside DeX, use Ctrl for the usual Android shortcuts.
- **"Physical keyboard mode (UHID)"** makes DeX treat the Mac keyboard as a real hardware keyboard, which suits DeX's keyboard shortcuts. The first time, the phone may ask you to pick a keyboard layout.
- **Something wrong?** Run `dex-display doctor`, and check the log at `~/Library/Application Support/DeX Display/last-run.log`.

## Troubleshooting

| Problem | Fix |
|---|---|
| Black window, or the normal phone launcher instead of DeX | The phone needs One UI 8+. Update under Settings › Software update. Also update scrcpy (`brew upgrade scrcpy`) |
| Tapping app icons does nothing (Android 17) | Fixed in scrcpy 5.1. Run `brew upgrade scrcpy` |
| "unauthorized" | Unlock the phone and accept the USB debugging prompt. If it doesn't appear, go to Developer options › Revoke USB debugging authorizations and plug in again |
| Wi-Fi stopped working after a phone restart | Plug in the cable and choose "Switch phone to Wi-Fi" again, or use "Pair over Wi-Fi" |
| macOS says the app can't be opened | Right-click the app › Open, or rerun `./scripts/install.sh`, which clears the quarantine flag |

## Project layout

```
app/Contents/              the .app bundle (Info.plist, icon, main script)
app/Contents/MacOS/dex-display   all of the app's logic (bash + AppleScript dialogs)
scripts/install.sh         build into dist/ and install to /Applications
scripts/make-icon.py       regenerates the icon (needs Pillow)
```

The app isn't affiliated with Samsung. "Samsung DeX" is Samsung's trademark, used here only to describe what the app connects to.
