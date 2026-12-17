# DeX Display

Use your Mac (Intel or Apple silicon) as a **desktop screen for a Galaxy phone**, wirelessly. A desktop window opens on the Mac, your phone's apps open in it as separate resizable windows, and the Mac's keyboard and trackpad control them. Your phone's own screen stays free to use.

<img src="docs/icon.png" width="96" alt="">

No cable or extra hardware is needed: everything runs over Wi-Fi, so it works even if the phone's USB port is damaged.

## How it works

[scrcpy](https://github.com/Genymobile/scrcpy) is a free, open-source tool. It creates a second, desktop-sized screen on the phone and streams it to a window on the Mac. DeX Display adds the rest:

- **Desktop mode (any phone with Android 10+, such as One UI 4.1):** the app turns on Android's built-in resizable app windows. A launcher on the Mac then opens any phone app on the desktop as a window. It looks and works like DeX, but it isn't Samsung's DeX.
- **DeX mode (One UI 8 and later):** Samsung DeX itself runs in the window.

The app picks the mode by itself, based on your One UI version. You can change it in Settings.

Nothing is installed on the phone. The connection stays on your local Wi-Fi.

## Requirements

- A Galaxy phone with Android 10 or later, on the **same Wi-Fi network** as the Mac.
- A Mac (Intel or Apple silicon) running macOS 10.13 or later.

Nothing else is needed. On first run, the app downloads [scrcpy](https://github.com/Genymobile/scrcpy) (about 14 MB, which includes adb) from scrcpy's official releases. It checks the download's checksum, then keeps it in `~/Library/Application Support/DeX Display`. No Homebrew or Terminal is needed.

## Install

1. On the Mac, download the repository as a ZIP. On GitHub, use **Code › Download ZIP** on this branch, or open `https://github.com/mikemoffit/primary/archive/refs/heads/<branch>.zip`. The ZIP unzips into your Downloads folder.
2. In the unzipped folder, drag **DeX Display.app** into **Applications**.
3. The first time, open the app with a right-click (or Control-click) › **Open**, then **Open** again. On macOS 15 Sequoia and later, double-click it once, then go to System Settings › Privacy & Security, click **Open Anyway** next to "DeX Display", and confirm. After that, it opens normally.

macOS may ask to let DeX Display control "System Events" or show notifications. Allow both, because the app's menus use them.

If you prefer Terminal, `./scripts/install.sh` does the same install and adds a `dex-display` command.

## Set up the phone (once, no cable)

1. **Settings › About phone › Software information**: tap **Build number** 7 times to turn on Developer options.
2. **Settings › Developer options**: turn on **Wireless debugging**, and allow it on your Wi-Fi network.
3. Open DeX Display and choose **Pair with the phone over Wi-Fi**. On the phone, tap **Pair device with pairing code**. Then type the code, IP address and port it shows into the app.

The app finds the phone on the network by itself after that. Wireless debugging turns itself off when the phone restarts or leaves Wi-Fi. To turn it back on quickly, add the **Wireless debugging** tile under Developer options › Quick settings developer tiles.

## Use it

1. Open **DeX Display** and choose **Start desktop**.
2. Pick the first app. The desktop window opens with that app in it.
3. The app list stays open: pick another app to open it as a window on the desktop. Your recent apps are at the top with a ★.
4. To close the list, press Cancel. The desktop keeps running, and opening DeX Display again brings the list back.
5. To stop, close the desktop window or choose **■ Stop desktop**. Open apps go back to the phone's screen.

From Terminal: `dex-display start`, `dex-display open` (app list), `dex-display open com.android.chrome`, `dex-display stop`, `dex-display pair`, `dex-display settings`, `dex-display doctor`.

The first time, the app turns on Developer options › **Enable freeform windows**, **Force activities to be resizable** and **Force desktop mode**. If apps open full-size instead of in windows, restart the phone once.

With no charging cable, a phone would normally go to sleep after its screen timeout and freeze the desktop. While the desktop runs, the app sets the timeout to 30 minutes, and puts it back when you stop.

### Settings

Resolution, text and icon size (DPI), frame rate, picture quality, full screen, phone screen off, sound on the Mac, keyboard mode, desktop or DeX mode, and whether the phone's home screen shows on the desktop.

### Tips

- **Text too big or too small?** Settings › Text and icon size. Lower numbers give more room. 160 suits most MacBook screens.
- **Laggy picture?** Lower the picture quality (bit rate) or switch to 30 fps. Being close to the Wi-Fi router helps.
- **Useful scrcpy shortcuts** (⌘ is the scrcpy key): ⌘F full screen, ⌘C / ⌘V copy and paste between the Mac and the phone, ⌘H home, ⌘B back.
- **Odd-looking desktop, or a second home screen?** Turn off Settings › Show the phone's home screen on the desktop.
- **Something wrong?** Run `dex-display doctor`, and check the log at `~/Library/Application Support/DeX Display/last-run.log`.

## Troubleshooting

| Problem | Fix |
|---|---|
| "No phone found" | Check that Wireless debugging is on and the phone and Mac are on the same Wi-Fi. Then press Retry |
| Pairing fails | The code changes every time the pairing screen opens. Use the newest code, and the port shown under it |
| Apps open full-size, not in windows | Restart the phone once after the first run, so Android applies the window settings |
| An app won't open on the desktop | Some apps only run on the phone's main screen. Try it again from the app list, or use it on the phone |
| macOS says the app can't be opened | Right-click the app › Open, or rerun `./scripts/install.sh`, which clears the quarantine flag |

## Project layout

```
DeX Display.app/                 the app itself (Info.plist, icon, main script)
DeX Display.app/Contents/MacOS/dex-display   all of the app's logic (bash + AppleScript dialogs)
scripts/install.sh               optional Terminal install; --dist builds a zip
scripts/make-icon.py             regenerates the icon (needs Pillow)
```

The app isn't affiliated with Samsung. "Samsung DeX" is Samsung's trademark, used here only to describe what the app connects to.
