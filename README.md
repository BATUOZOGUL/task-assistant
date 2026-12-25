# Görev Asistanı (Task Assistant)

A reminder app for Windows that does not let go. It lives in the system tray, and a task only disappears when you say that it is done. The interface is in Turkish.

Ordinary reminders are easy to click away and forget. Here, closing the window only postpones the reminder.

![The main window with one overdue task and three for today](docs/main-window.png)

## What it does

- **Reminders that return:** done, or later by at most one hour. Anything longer means choosing a new date.
- **Nothing is missed while the computer is off:** at start-up, after sleep and after unlocking, the app looks for reminders that passed in the meantime.
- **Long tasks:** start reminding days or weeks ahead and repeat every few hours or days until it is done.
- **Repeating tasks:** daily, on weekdays, weekly, monthly, yearly or every few days.
- **Month calendar, search, categories and priorities.**

The manual is in [docs/kullanim.md](docs/kullanim.md) (Turkish).

## Run it

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/GorevAsistani
```

`tools/publish.ps1` builds one executable file that runs without installing .NET.

```powershell
dotnet test
```

## How it is built

C# and WPF, without other packages.

| File | Contents |
| --- | --- |
| `Models.cs` | Tasks, repetition and settings |
| `Reminders.cs` | When a reminder appears, and everything that can happen to a task |
| `Store.cs` | Reading and saving |
| `App.xaml.cs` | Tray icon, single instance, waking up from sleep |
| `*Window.xaml` | The main window, the editor and the reminder |

Choices worth knowing about:

- **Data is hard to lose.** A save goes to a temporary file first, the previous version is kept, and there is a copy for each day. Deleted tasks go to a bin that is never emptied.
- **A second copy cannot overwrite the data.** Saving is blocked until the data has been read. An earlier version lost tasks this way: a second copy started, noticed the first one and saved its empty list while closing.
- **Everything stays on the computer,** in `%APPDATA%\GorevAsistani`.
