# Cer3erusKeeper

> **The desktop organizer for the creatively lazy.** Clear the clutter now; bring it back when you need it.

Cer3erusKeeper is a small Windows desktop drawer for files and shortcuts. Review desktop items, move selected items into dated folders, then restore them by day and file or shortcut type.

## Origin Story 🌱

The desktop had become a wall of files: images, JSON, Markdown, shortcuts, and folders all competing for space. Tidying it manually meant deciding where every item belonged and remembering where to find it later.

Why call it a tool for the creatively lazy? Remembering where every item went is another chore. Cer3erusKeeper turns tidying into a reversible workflow: it previews the desktop first, moves only the items you confirm, and keeps their original paths in a manifest so they can be returned later. The goal is simple: make room without treating “clean up” as “delete.”

## Features ⚡

- Review personal desktop items before moving anything; shared desktop items are optional.
- Archive by date, category, and file extension, keeping formats such as PNG and WEBP separate.
- Classify common shortcuts locally as browsers, media players, AI tools, AI image tools, image or video editors, PC maintenance, developer tools, security and privacy tools, games, or emulators.
- Recognize game launchers such as Steam and Wargaming Game Center, AI tools such as Ollama, Hermes, Freebuff, and Open WebUI, and Docker Desktop as a developer tool.
- Start in English, switch to Thai, and choose a light or dark theme; the supplied animated splash screen appears before the main window.
- Restore everything from a day or select one file or shortcut type.
- Avoid automatically overwriting an item that already exists at its original location.
- Choose English or Thai, light or dark appearance, and a custom archive folder.
- Open the main app, desktop review, or archive view from the desktop-background right-click menu.
- View optional TUSD support information in Settings.

Shortcut classification uses the shortcut name, target, arguments, or URL and an offline list of recognizable product names. Unrecognized or broken shortcuts are kept under **Other shortcuts**; the classifier does not use a cloud service.

## How to Use 🖱️

1. Download `Cer3erusKeeper-Setup.exe` from Releases and run it. Choose an install folder and whether to add the desktop right-click commands.
2. Right-click an empty area of the desktop and choose **Cer3erusKeeper** → **Review desktop**. On Windows 11, the classic menu may be under **Show more options**.
3. Review the scan, select the items to move, and confirm. Items are moved—not copied—and nothing is archived before confirmation.
4. To bring items back, choose **Open archive**, select a saved day and file or shortcut type, then confirm. Existing destination items are not replaced.
5. In **Settings**, change the language, theme, or archive location. By default, archives are stored in the `Backups` folder beside the installed app.

## Technical Details & Problem Solving 🔧

- The app is a Windows Presentation Foundation (WPF) desktop application built for .NET 10.
- Archive runs are stored by date, with file groups and extensions in separate folders. Shortcuts use their detected semantic group while retaining their actual file extension in the manifest.
- Each run includes a JSON manifest with original paths and operation status. This supports recovery after partial operations and keeps restore paths tied to the selected archive.
- Moves use the Windows Shell file-operation API so items can move between drives. Destination collisions are checked before the move and are never silently replaced.
- Shortcut inspection reads local Windows shortcut metadata and URL shortcut contents. It does not inspect file contents or query an online catalogue; product-name heuristics can miss renamed or unfamiliar applications.
- The installer writes per-user registry entries only. Its uninstaller removes files recorded by the installer and preserves `Backups` and `settings.json`.
- Trade-off: extension and shortcut-name rules are predictable and offline, but they cannot identify every file’s meaning or every newly released application.

## Requirements & Setup 📋

- Windows x64 desktop.
- The published installer bundles the .NET 10 Windows Desktop runtime; no separate runtime installation is intended for end users.
- The installer defaults to `%LOCALAPPDATA%\Programs\Cer3erusKeeper` and does not require administrator rights for its per-user context-menu registration.
- To build a release from source, install the .NET 10 SDK and run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build-Release.ps1` from the project folder on Windows. The script uses the built-in IExpress packager; release files are written to `artifacts\release`.
- The app needs write access to its settings and archive folders. Pick a writable folder in Settings if the installation location is read-only.

## File Structure 📁

```text
Cer3erusKeeper/
├── .gitignore
├── LICENSE
├── PRODUCT.md
├── README.md
├── THIRD-PARTY-NOTICES.md
├── อ่านฉัน.md
├── Cer3erusTECH.ico
├── Cer3erusTECH_rainbow_spin_slow.gif
├── Cer3erusTECH_dark_rainbow_spin_slow.gif
├── resources/
│   └── support-qr.png
├── src/
│   └── Cer3erusKeeper/
│       ├── App.xaml
│       ├── App.xaml.cs
│       ├── Cer3erusKeeper.csproj
│       ├── DesktopArchiveService.cs
│       ├── Localization.cs
│       ├── MainWindow.xaml
│       ├── MainWindow.xaml.cs
│       ├── Models.cs
│       ├── ShortcutClassifier.cs
│       ├── SplashWindow.xaml
│       ├── SplashWindow.xaml.cs
│       └── Themes/
│           ├── Dark.xaml
│           └── Light.xaml
├── installer/
│   ├── Setup.ps1
│   └── Uninstall.ps1
└── scripts/
    └── Build-Release.ps1
```

## Author & Credits 👤

- Maintainer: CER3ERUS TECH
- Contact: [cer3eruspav@gmail.com](mailto:cer3eruspav@gmail.com)
- The included icon, splash animations, and support QR are supplied project assets.
- The bundled .NET runtime retains Microsoft's separate license and third-party notices; see the release package.

## License

Personal, educational, and other non-commercial use, modification, and redistribution are permitted under the included custom license. Commercial use—including commercial use of the program's core methods or design principles—requires prior written permission. This is a source-available license, not an OSI-approved open-source license.

## Optional Support 💛

If Cer3erusKeeper saves you time, optional support is appreciated but never expected.

**TUSD (TrueUSD) · TRON network**

```text
TQSPCZAYQGe5pabMMToDpS2yQMWvXuQW
```

![Optional support QR code](./resources/support-qr.png)

> Send TUSD using the TRON network only.
