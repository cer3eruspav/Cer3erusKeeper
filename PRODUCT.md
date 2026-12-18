# Product

<!-- impeccable:product-schema 1 -->

## Platform

Windows desktop (.NET WPF)

## Users

Independent developers who want to clear a cluttered desktop without deleting files or manually sorting them back later.

## Product Purpose

Cer3erusKeeper moves desktop items into dated, categorized archive runs and lets users restore them by date or file category. Success means a clear desktop with a straightforward way to retrieve the original items.

## Positioning

A desktop drawer: items are moved, not copied, into an archive and can be returned when needed.

## Operating Context

The app runs on Windows. Users can review desktop items in a graphical interface or start an archive or restore flow from the desktop-background context menu.

## Capabilities and Constraints

- English is the first-launch language; Thai and English can be selected in the app.
- Light and dark themes are available.
- The default archive folder is `Backups` under the application install directory.
- Archive and restore operations must avoid overwriting existing items and must report failures.
- Windows desktop icons such as This PC and Recycle Bin are shell items, not ordinary desktop files; file enumeration must leave them alone.
- The installer adds per-user desktop-background context-menu commands and its uninstaller must preserve archived user data.
- The public license allows non-commercial use, modification, and redistribution; commercial use requires prior written permission.
- Shortcut classification is local and heuristic-based, using shortcut names, targets, arguments, or URL contents. Unknown shortcuts remain in a general group.
- Common shortcut classes include browsers, media players, AI tools, AI image tools, image and video editors, PC maintenance, developer tools, security and privacy, games, and emulators.
- The installer adds per-user desktop-background context-menu commands without requiring administrator rights.

## Brand Commitments

- Product name: Cer3erusKeeper.
- Use the supplied `Cer3erusTECH.ico` application icon.
- Use the supplied light and dark Cer3erusTECH animated GIFs on the startup splash screen.

## Evidence on Hand

- The project contains `Clean-Desktop.ps1` and `Clean-Desktop.bat`, which document the initial archive behavior and extension categories.
- The project contains matching light and dark animated splash GIFs and a CER3ERUS TECH icon.
- No existing application UI, automated test suite, release license, or handoff file was present when work began.

## Product Principles

- Move rather than duplicate or delete user files.
- Preview items before archiving and explain what will happen.
- Keep date and category retrieval understandable.
- Preserve user archives when updating or uninstalling the app.
- Make language and theme settings easy to change.
