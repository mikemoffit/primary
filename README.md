# DeX Display

Use your Mac (Intel or Apple silicon) as a **desktop screen for a Galaxy phone**, wirelessly. A desktop window opens on the Mac, your phone's apps open in it as separate resizable windows, and the Mac's keyboard and trackpad control them. Your phone's own screen stays free to use.

<img src="docs/icon.png" width="96" alt="">

No cable or extra hardware is needed: everything runs over Wi-Fi, so it works even if the phone's USB port is damaged.

## How it works

[scrcpy](https://github.com/Genymobile/scrcpy) is a free, open-source tool. It shows a screen from the phone in a window on the Mac, and sends the Mac's keyboard and mouse back. DeX Display picks the best kind of desktop for your phone:

- **Taskbar desktop (One UI below 8, such as One UI 4.1):** these phones can't show DeX without a real monitor. Instead, the app turns on Android's *Simulate secondary displays* developer setting, which the phone treats like an external monitor, and turns on Android's desktop mode. The free, open-source [Taskbar](https://github.com/farmerbb/Taskbar) app then puts a desktop on that display, with a **taskbar, a Start menu and resizable app windows**. This approach comes from Taskbar's own developer.
- **Samsung DeX (One UI 8 and later):** real DeX runs in the window, with nothing to install on the phone.
- **App windows, no taskbar:** apps open as windows from a list on the Mac, with nothing installed on the phone. Choose it in Settings › Mode.

The connection stays on your local Wi-Fi.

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

Open **DeX Display** and choose **Start desktop**.

**The first time (Taskbar desktop),** the app walks you through setup and does most of it over Wi-Fi:
1. It opens Taskbar's Play Store page on the phone. Tap **Install**, then **Continue** on the Mac.
2. It turns on Android's desktop mode and asks to **restart the phone** once. After the restart, unlock the phone, turn **Wireless debugging** back on, and open DeX Display again.
3. It opens Taskbar on the phone. Tap **Desktop mode**, turn it on, and follow Taskbar's steps. Then press **Continue** on the Mac.

**After that,** Start desktop opens the desktop right away. Use the taskbar's Start button to open apps; they open as windows you can move and resize. Close the desktop window on the Mac to stop.

While the desktop runs, a small copy of it may float on the phone's own screen; that's how Android draws a simulated display. The **Turn phone screen off** setting hides it.

From Terminal: `dex-display start`, `dex-display stop`, `dex-display pair`, `dex-display settings`, `dex-display doctor`.

With no charging cable, the phone would normally go to sleep after its screen timeout and freeze the desktop. While the desktop runs, the app sets the timeout to 30 minutes, and puts it back when you stop.

### Settings

Resolution, text and icon size (DPI), frame rate, picture quality, full screen, phone screen off, sound on the Mac, keyboard mode, and the kind of desktop (Mode).

### Tips

- **Text too big or too small?** Settings › Text and icon size. Lower numbers give more room. 160 suits most MacBook screens.
- **Laggy picture?** Lower the picture quality (bit rate) or switch to 30 fps. Being close to the Wi-Fi router helps.
- **Useful scrcpy shortcuts** (⌘ is the scrcpy key): ⌘F full screen, ⌘C / ⌘V copy and paste between the Mac and the phone, ⌘H home, ⌘B back.
- **Odd-looking desktop, or a second home screen (App windows mode)?** Turn off Settings › Show the phone's home screen on the desktop.
- **Something wrong?** Run `dex-display doctor`, and check the log at `~/Library/Application Support/DeX Display/last-run.log`.

## Troubleshooting

| Problem | Fix |
|---|---|
| "No phone found" | Check that Wireless debugging is on and the phone and Mac are on the same Wi-Fi. Then press Retry |
| Pairing fails | The code changes every time the pairing screen opens. Use the newest code, and the port shown under it |
| Apps open full-size, not in windows | Restart the phone once after the first run, so Android applies the window settings |
| Desktop shows without a taskbar | Open Taskbar on the phone, check that **Desktop mode** is on, then close the desktop window and start it again |
| "The phone didn't create the desktop display" | Unlock the phone and check that Developer options are still on, then try again |
| An app won't open on the desktop | Some apps only run on the phone's main screen. Try opening it again, or use it on the phone |
| macOS says the app can't be opened | Right-click the app › Open, or rerun `./scripts/install.sh`, which clears the quarantine flag |

## Project layout

```
DeX Display.app/                 the app itself (Info.plist, icon, main script)
DeX Display.app/Contents/MacOS/dex-display   all of the app's logic (bash + AppleScript dialogs)
scripts/install.sh               optional Terminal install; --dist builds a zip
scripts/make-icon.py             regenerates the icon (needs Pillow)
```

The app isn't affiliated with Samsung. "Samsung DeX" is Samsung's trademark, used here only to describe what the app connects to.
