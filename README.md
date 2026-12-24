<div align="center">

<img src="docs/icon.png" width="140" alt="Sergeant Startup icon: Sgt. Bootstrap, a pixel-art drill sergeant in a campaign hat">

# Sergeant Startup

**Makes your PC start faster by finding the apps that start with Windows for no good reason.**
*Listen up, apps! Nobody starts!*

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)
![No install](https://img.shields.io/badge/install-none%20needed-2ea44f)
![Sends nothing](https://img.shields.io/badge/your%20data-stays%20on%20your%20PC-8FA63E)
![Free](https://img.shields.io/badge/price-free-B8B07A)

</div>

<p align="center"><a href="https://github.com/bronzekneecap70/PixelPosse"><b>🔥 Part of the Pixel Posse</b></a>: eight free Windows helpers with pixel-art mascots. Get them all in one download.</p>

> [!WARNING]
> **This is a very early version.** Not all features have been fully tested, so please use it at your own risk and be
> careful. Undo buttons are there, but do not count on them: check each change before you make it.

---

## 🪖 What is this?

Many apps add themselves to the start of Windows: game launchers, chat apps, updaters, music apps. Each one makes
the start a bit slower, and most of them open just as well when you click them.

Sergeant Startup shows every app that starts with Windows and marks it:

| Mark | What it means |
|---|---|
| 🔴 **Not needed** | It does not need to start with Windows. It still opens when you click it. |
| 🟡 **Your call** | Some people need it at start, some do not (cloud sync, mouse and keyboard software). |
| 🟢 **Keep** | Leave it on (security, drivers). |

Each app also gets a rough **Slows start** rating (high, medium or low). It is an estimate from a list of about 100 common
apps, not a measurement. **Learn the Enemy** downloads the newest version of that list (it sends nothing).

Your guide is **Sgt. Bootstrap**, a pixel-art drill sergeant who yells at apps so you do not have to.

> **You give the orders.** Sergeant Startup changes only what you click, asks you first, and keeps **Undo** for every change.

<p align="center"><img src="docs/screenshot-apps.png" width="760" alt="The Startup Apps page with Sgt. Bootstrap"></p>

---

## 🗺️ What you get

**Startup Apps.** Every app that starts with Windows: the registry Run lists, the Startup folders and the scheduled
tasks that start at sign-in. Each one has its mark, how much it slows the start, and a short reason. **Show Details** adds
the command and where it starts from. Tick several apps to change them in one go, or click **Turn Off Suggested**
for all the red ones (you see the list first).

**NEW tag.** An app that added itself to the start since your last visit gets a **NEW** tag, so a sneaky new
recruit stands out.

**Start Later.** For an app you need but not right away, click **Start Later**: it starts 1 or 2 minutes after you
sign in, so Windows is ready sooner. **Start at Once** puts it back.

**Boot Timer.** How long your PC takes to start, as Windows itself measured it, before and after your last change.
Windows locks this log on many PCs; then **Admin Mode** reads it once (read only), and the times stay saved.

**Sneak Alert.** Turn it on in the gear menu and Sergeant Startup keeps watch from the tray. When an app adds itself to
the start of Windows, a Windows notice tells you. (To keep watch after a restart, it adds one startup entry of its own;
turning Sneak Alert off removes it.)

<p align="center"><img src="docs/screenshot-boot.png" width="760" alt="The Boot Timer page: start time before and after your changes"></p>

**My Changes.** Every change, newest first, with **Undo** and **Undo All**.

<p align="center"><img src="docs/screenshot-changes.png" width="760" alt="The My Changes page with Undo buttons"></p>

---

## 🛡️ How it changes things (and what it never does)

- **Same switch as Task Manager.** Flipping an app's switch to Off flips the same "StartupApproved" switch that Task Manager's
  *Startup apps* page uses, so both always agree.
- **Nothing is deleted.** No registry value, shortcut or file is removed. The app still opens when you click it.
- **Old value first.** Before each change, the old setting goes into the change list on your PC. **Undo** puts back
  exactly that value.
- **Scheduled tasks** are turned off the same way as **Disable** in Task Scheduler. The task is never deleted or edited.
- **Start Later** turns the app's own start off (the same switch) and makes one Task Scheduler task named
  "Sergeant Startup - Start Later - ..." that starts it after the delay, with normal rights. Undo deletes only that task.
- **Never touches** services, drivers, Windows settings, the BIOS or other programs' settings.
- An app that is open now keeps running until you close it or restart the PC.

### Admin rights

Sergeant Startup starts **without** admin rights. It can change every app that starts for your own account.

Apps that start for **every user** of the PC (and some scheduled tasks) are locked by Windows. When you click one,
Sergeant Startup explains **Admin Mode** first. If you agree, Windows asks you, and the program starts again with
admin rights. It still changes only what you click. Close the program to leave Admin Mode.

---

## 🌗 Light, dark and tall windows

- Click the **gear** (top left, next to Online) to choose **Same as Windows**, **Dark** ("Night watch") or
  **Light** ("Parade ground"). Sergeant Startup only reads the Windows setting. It never changes it.
- In a tall window (a vertical monitor) the menu moves to the top and the list uses the full width.
- The yelling letters shake. If that bothers you, turn off **Shaking Text** in the gear menu.

## 🎃 Holiday costumes

Near Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving,
Sgt. Bootstrap wears a costume and has holiday sayings, from 7 days before to 1 day after. Only your PC clock is
used. Turn it off in the gear menu.

---

## 🔒 Privacy

Short version: **what happens on your PC stays on your PC.**

- ❌ No account, no ads, no tracking.
- ❌ It never sends your app list, your user name or your PC name.
- ✅ **You control the network with one button.** The button at the top left shows **Online** or **Offline**.
  Every new download starts **Offline**. Offline, Sergeant Startup makes no connections at all.
- ✅ Online, it connects only for these, and only when you click:

| Feature | What is sent |
|---|---|
| Check for Updates | Nothing. It reads the newest version from this GitHub page. With **Update Now**, it downloads the new SergeantStartup.exe and checks its SHA-256 before use. |
| Learn the Enemy | Nothing. It downloads the newest list of known apps from this GitHub page. |
| Report a Bug | Only what you type, plus the program version, the Windows version and (if you select the box) the last lines of the log. You see the full text before you click **Send**. |
| Request a Feature | Only what you type, plus the program version, the Windows version and the page you were on. You see the full text before you click **Send**. |

**Look It Up** (on an app that Sergeant Startup does not know) opens a web search in your browser. Only that one
app's name goes to the search page, and only when you click.

**Boot Timer** and **Sneak Alert** only read what is on your PC. They send nothing.

**Logs:** one small log file per day, deleted after 7 days. No user name, no PC name, no app list. It stays on your
PC. Click the **gear**, then **Open Logs Folder**, to read it.

---

## 🚀 Get started

1. Open the [**Releases**](../../releases/latest) page and download **`SergeantStartup.exe`**.
2. Double-click it. You do not need to install anything.

**What's new?** See the [change log](CHANGELOG.md). To update, click the **gear**, then **Check for Updates**. The
old version closes by itself after the update.

**Requirements:** Windows 10 or 11 (64-bit).

### First start: Chrome and Windows warnings

Sergeant Startup is a small free program. It does not have a paid certificate, so Chrome and Windows do not know it
yet. They show a warning the first time. The warning does not mean that the file is dangerous.

**Chrome says "SergeantStartup.exe isn't commonly downloaded"**

1. Open the downloads list (**Ctrl+J**) or click the download icon at the top right.
2. Click **⋮** (three dots) next to `SergeantStartup.exe`.
3. Click **Keep**. If Chrome asks again, click **Keep anyway**.

**Windows says "Windows protected your PC"**

1. Click **More info**.
2. Click **Run anyway**.

Windows asks only the first time for each version.

> Only do this for a copy that you got from the Releases page. Never run a copy from another website.

---

## 🛠️ Build it yourself

You need Windows, the .NET 10 SDK and Python 3.

```
pip install pillow fonttools
python assets/make_art.py
python assets/fetch_fonts.py
dotnet run --project tests/SergeantStartup.Core.Tests -c Release
dotnet publish src/SergeantStartup.App -c Release -o out
```

`make_art.py` draws the pixel art and the icon. `fetch_fonts.py` downloads the fonts and checks their checksums.
`out/SergeantStartup.exe --screenshots shots` saves layout screenshots with example apps and changes nothing.

---

## ⚠️ Good to know

The marks and ratings are advice from a list of common apps, not a measurement of your PC. When an app is not on the
list, it says **Not on my list**: click **Look It Up** and read about it before you turn it off. All product names are trademarks of their
owners. Sergeant Startup has no connection to any of these companies.

**Credits:** fonts [Black Ops One](https://fonts.google.com/specimen/Black+Ops+One),
[Saira](https://fonts.google.com/specimen/Saira) and [Press Start 2P](https://fonts.google.com/specimen/Press+Start+2P),
SIL Open Font License 1.1 (the license texts are built into the program).

## 💬 A note from the creator

This program is part of the Pixel Posse, a side project I built to make game settings and everyday PC problems easier to figure out.

A heads-up: I don't have the time to learn all of this on my own, so AI helped write the code. If that's not for you, this is your warning.

This is my first time making something like this, so please be careful. Read what the program tells you before you click, and don't push any changes you're unsure about.

If something could be easier, please send a **Request a Feature**. Your idea might help you and a lot of other people too. If something goes wrong, please send a **Report a Bug** so I can track it down and fix it. You'll find both in the gear menu.

Thanks for giving the posse a try!

<div align="center">

<img src="docs/sergeant-full.png" width="86" alt="Sgt. Bootstrap">

*Did I say you could start, private?!*

</div>
