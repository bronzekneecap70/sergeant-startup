# Change log

## 1.1.4

- Now built on .NET 10, Microsoft's current long-term version, so it gets Windows security fixes again (support for .NET 8 ended in November 2026).

## 1.1.3

- **Fixed:** Boot Timer: the "Last Starts" list now comes from the Windows System log (Kernel-Boot event 27), which every user
  can read and which has every start. Before, the list had only the starts Windows timed (Diagnostics-Performance
  event 100); on some PCs Windows stopped writing those, so the newest row could be more than a year old.
- **Changed:** starts without a Windows time show "Not timed"; Fast Startup starts show "Fast Startup". A short line tells when
  Windows last timed a start.

## 1.1.2

- **Fixed:** Start Later started apps at "below normal" priority (the Task Scheduler default), so they could run
  slower. They now start at normal priority. Start Later tasks made by 1.1.0 and 1.1.1 are corrected when the program
  starts (only Sergeant Startup's own tasks).
- **Fixed:** after an update, opening the program again could start a second copy instead of showing the open window.

## 1.1.1

- **Fixed:** Boot Timer showed wrong dates and times. Windows often writes a start in its log much later (even days
  later), and 1.1.0 showed that later time. Now it shows the real start time from the log.
- Dates and times use your PC's own clock format (for example 2:29 PM).
- **What's New:** after an update, a pop-up says what changed. Gear menu > **What's New** shows it again.
- Boot Timer starts a new list. If Windows locks its log on your PC, click **Restart in Admin Mode** on the Boot Timer
  page once.

## 1.1.0

- **Boot Timer** (new page): how long your PC takes to start, as Windows itself measured it, before and after your
  last change. It only reads Windows' own start-time log. If Windows locks that log, Admin Mode can read it.
- **Sneak Alert** (gear menu, off until you turn it on): Sergeant Startup waits in the tray and tells you when an app
  adds itself to the start of Windows. To do this, it adds one entry of its own to the start; turning it off removes it.
- **Start Later**: an app you need can start 1 or 2 minutes after sign-in instead of at once. A pop-up shows what
  changes first. **Start at Once** or **Undo** puts it back.
- Opening the program a second time brings back the window that is already open.
- **Fixed:** in some pop-ups, **Cancel** did what the first button does. For example, Cancel on "Go Online?" still went
  Online, and Cancel on "Undo this change?" still made the Undo. Now Cancel always cancels.

## 1.0.0

First public version.

- **Startup Apps:** every app that starts with Windows (registry Run lists, Startup folders and scheduled tasks at
  sign-in), with a mark (Not needed / Your call / Keep), a "slows start" estimate and a short reason. About 100 common
  apps are on the built-in list.
- **On/Off switch** for each app (right = on), with the same setting as Task Manager. Flipping it back is an Undo. Tick several apps to change them at once, or **Turn Off Suggested** for all the red ones.
  A pop-up lists every change first, and an OK pop-up says what changed.
- **My Changes** with **Undo** and **Undo All**. The old setting is saved before each change.
- **Learn the Enemy** downloads the newest app list (only when you click, only Online). **Look It Up** opens a web
  search for an app that is not on the list.
- **NEW tag** for apps that added themselves to the start since your last visit.
- **Admin Mode** for apps that start for every user, only after you click and agree.
- **Check for Updates** (only when you click, only Online). The old version closes after the update.
- Report a Bug and Request a Feature, with the full text shown before you send. Steps without Undo (sending,
  updating) get a last warning first.
- Light and dark themes, tall-window layout, holiday costumes, logs on your PC for 7 days.
