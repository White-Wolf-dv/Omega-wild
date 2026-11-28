<div align="center">
  <img src="Assets/omega-wild.png" alt="Omega Wild Logo" width="128" />
  <h1>⚡ Omega Wild</h1>
  <p><b>A fast, lightweight Live GitHub README Studio for Windows built on .NET 11</b></p>
   <p><b>UI designed by Gemini</b></p>

  <p>
    <img src="https://img.shields.io/badge/.NET-11.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 11" />
    <img src="https://img.shields.io/badge/Platform-Windows_x64-0078D6?style=for-the-badge&logo=windows&logoColor=white" alt="Windows x64" />
    <img src="https://img.shields.io/badge/Group-Technoto-A371F7?style=for-the-badge">
  </p>
  </div>
  

## 🎯 Overview

**Omega Wild** is a minimalist desktop Markdown IDE tailored specifically for crafting rich GitHub `README.md` files. It combines a responsive **AvalonEdit** code editor with a flicker-free **WebView2** live preview styled to match GitHub Dark mode — complete with VS Code-style tag suggestions, auto-closing HTML tags, and live theme customization.

<!-- Uncomment the block below after adding Assets/screenshot.png
<div align="center">
  <img src="Assets/screenshot.png" alt="Omega Wild Screenshot" width="900" />
</div>
-->

## ✨ Key Features

- **VS Code-Style IntelliSense**: Trigger smart tag and snippet suggestions by typing `<`, `[`, `!`, `#`, triple backticks (```` ``` ````), or pressing `Ctrl + Space`.
- **Auto-Closing HTML & Pair Matching**: Automatically closes HTML tags the moment you type `>` and pairs `(`, `"`, and `{` while keeping your cursor centered.
- **Dark Markdown & HTML Syntax Highlighting**: Custom `.xshd` syntax theme designed for high contrast and readability on dark backgrounds.
- **Flicker-Free GitHub Live Preview**: Real-time `Markdig` + `WebView2` rendering with full support for inline HTML, tables, task checklists, `<kbd>`, `<details>`, Shields.io badges, and GitHub Callout Alerts (`[!NOTE]`, `[!TIP]`, `[!IMPORTANT]`, `[!WARNING]`, `[!CAUTION]`).
- **Customizable Dark UI**: Switch between **4 dark base themes** (`GitHub`, `Obsidian`, `Dracula`, `Slate`) and **7 accent presets** or any custom **HEX color** — applied live across both the UI and preview, and automatically saved to `%AppData%\OmegaWild\settings.json`.
- **Workflow Essentials**: Synchronized editor/preview scrolling (`Sync Scroll`), `RTL` preview toggle, quick insert buttons (`+ Badge`, `+ Table`, `+ Details`), one-click Markdown copy, and standalone HTML export.

<br>
<div align="center">
  <img src="https://github.com/White-Wolf-dv/White-Wolf-dv/blob/main/Gif/44.gif" width="550" />
</div>


## ⌨️ Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| <kbd>Ctrl</kbd> + <kbd>Space</kbd> | Open full IntelliSense tag & snippet menu |
| <kbd>Ctrl</kbd> + <kbd>N</kbd> | Create a new document |
| <kbd>Ctrl</kbd> + <kbd>O</kbd> | Open an existing `.md` file |
| <kbd>Ctrl</kbd> + <kbd>S</kbd> | Save current file |
| <kbd>Ctrl</kbd> + <kbd>B</kbd> | Wrap selection in **bold** (`**text**`) |
| <kbd>Ctrl</kbd> + <kbd>I</kbd> | Wrap selection in *italic* (`*text*`) |
| <kbd>Ctrl</kbd> + <kbd>K</kbd> | Insert Markdown link (`[text](url)`) |

## 📥 Installation

### Option 1: Windows Installer (Recommended)
1. Go to the [**Releases**](https://github.com/White-Wolf-dv/OmegaWild/releases) page.
2. Download `OmegaWild-Setup-1.0.0-x64.exe`.
3. Run the installer and launch **Omega Wild** from the Start Menu or Desktop.

> [!NOTE]
> Requires **Windows 10 / 11 (64-bit)** and Microsoft Edge WebView2 Runtime (pre-installed on modern Windows).

### Option 2: Build from Source
Ensure the **.NET 11 SDK** is installed on your machine, then run:

```powershell
dotnet restore
dotnet run
```

To publish a standalone 64-bit Windows build:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

## 🛠️ Tech Stack

- **Framework**: .NET 11 (`net11.0-windows`, WPF)
- **Editor**: [AvalonEdit](https://github.com/icsharpcode/AvalonEdit)
- **Markdown Engine**: [Markdig](https://github.com/xoofx/markdig)
- **Live Preview**: Microsoft Edge WebView2
- **Installer**: Inno Setup

<br>
<div align="center">
  <img src="https://github.com/White-Wolf-dv/White-Wolf-dv/blob/main/Gif/33.gif" width="550" />
</div>

## 📄 License

This project is licensed under the **PolyForm Noncommercial License 1.0.0**, with additional attribution requirements.

- Free for personal and non-commercial use.
- Modification and redistribution are permitted for non-commercial purposes.
- Commercial use, sale, or monetization is prohibited without prior written permission from the original author.
- Proper credit to the original author must be preserved in any project using this software or any part of it.

**Original Author:** [White-Wolf-dv]

**Original Repository:** https://github.com/White-Wolf-dv/Omega-wild

See the [LICENSE](./LICENSE) file for the complete license terms and additional attribution requirements.

© 2026 [White-Wolf-dv]. All rights reserved.
