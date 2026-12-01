<p align="center"><img src="docs/icon.png" width="128" alt="Sergeant Startup icon"></p>

# Sergeant Startup

A free, portable Windows program that shows the apps that start with Windows and turns off the ones you pick.
Sgt. Bootstrap, your pixel drill sergeant, marks each app (**Turn off**, **Your call** or **Keep**) and gives a rough boot cost.
You give the orders.

**Status:** test version (0.1.0 beta). Not released yet.

## What it does

- Lists the apps that start with Windows for your account and for all users (registry Run lists and Startup folders).
- Suggests which ones can go, from a built-in list of common apps (game launchers, chat apps, updaters, drivers and more).
- Turns an app off or on with one click, with the same switch as Task Manager's "Startup apps" page.
  Nothing is deleted: the app still opens when you click it.
- **My Changes** keeps every change with **Undo**. The old setting is saved before each change.

## Safety and privacy

- Never asks for admin rights. Apps that start for all users are shown, but this version does not change them.
- Asks before every change and lists what changes.
- Offline by default. Online, it connects only when you click Send in Report a Bug or Request a Feature,
  and it sends only the text you see.
- Logs stay on your PC for 7 days, without your user name or PC name.

## Build

Windows, .NET 8 SDK and Python 3:

```
pip install pillow fonttools
python assets/make_art.py
python assets/fetch_fonts.py
dotnet run --project tests/SergeantStartup.Core.Tests -c Release
dotnet publish src/SergeantStartup.App -c Release -o out
```

`out/SergeantStartup.exe --screenshots shots` saves layout screenshots with example apps (no changes to the PC).
`tools/test-run.bat` does the same next to the .exe.

## Credits

Fonts: Black Ops One, Saira and Press Start 2P (SIL Open Font License 1.1).
