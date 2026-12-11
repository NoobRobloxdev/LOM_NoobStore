# LOM_Noob Store

A standalone app-store style installer for Windows with a Windows 8.1 Start-screen tile view. Every app in the catalog is chosen (or pinned to the last suitable version) to run on **Windows 8 / 8.1 / 10 / 11**.

![LOM_Noob Store Screenshot](docs/screenshot.png)

---

## Features

- **Two views**: Metro-style Tiles and detailed List view
- **73 apps** pre-configured (53 bundled offline, 20 downloaded from vendor URLs)
- **8 games**: SuperTuxKart, Warzone 2100, Widelands, Endless Sky, Teeworlds, AssaultCube, Xonotic, Hedgewars
- **Optional local account** with salted SHA-256 (120k rounds) password hashing
- **Server account sync** - upload profile + salted hash to server, restore on another PC (plaintext password never leaves client)
- **Uninstall** via Windows uninstall registry with quiet uninstaller support
- **Cancel** downloads, installers, and uninstallers
- **Per-app silent install**, admin/UAC, confirmations, speed limits, concurrent downloads
- **Themes**: Light/Dark, 7 accent colors, Comfortable/Compact density, Tile size (S/M/L)
- **Behavior settings**: auto-refresh, remember category, warn on exit, minimize to tray, update check
- **Windows 8/8.1 Start Screen tile** support via installer

---

## Download

### Installers (from [Releases](https://github.com/LOM-Noob/lom_store/releases))

| Installer | Size | Description |
|-----------|------|-------------|
| `LOM_NoobStore_Setup_v2.7.0.exe` | ~1.5 GB | **Full offline** — all 53 bundled apps included |
| `LOM_NoobStore_Network_Setup_v2.7.0.exe` | ~3 MB | **Network** — downloads apps on demand from server |

Both installers:
- Run on **Windows 8, 8.1, 10, 11** (.NET 4.5.1 built-in)
- Create **Start Menu tile** on Windows 8/8.1
- Install to `C:\Program Files\LOM_Noob Store\`

---

## Quick Start

1. **Download** an installer from Releases
2. **Run** the installer
3. **Launch** "LOM_Noob Store" from Start Menu (or Start Screen on Win 8/8.1)
4. **Click any app** → **Install**

### Optional: Connect to a Server

If someone hosts a LOM_Noob Store server (for shared catalog + account sync):

1. Settings (gear icon) → **Catalog**
   - Mode: **Server**
   - Server URL: `http://SERVER_IP:8089` (or your domain)
2. Settings → **Account**
   - Enable account sync ✓
   - Sync token: (from server admin)
   - Create/restore account across machines

---

## Catalog (73 Apps)

**Bundled (53, work offline):**
- Browsers: Firefox ESR 115, Supermium 126
- Media: VLC 3.0, MPC-HC, HandBrake, foobar2000
- Utilities: 7-Zip, WinRAR, PeaZip, Everything, CopyQ, CPU-Z, HWMonitor, CrystalDiskMark, Rufus, BleachBit, Mem Reduct, Process Explorer, Autoruns
- Dev: Notepad++, Notepad3, Git, WinMerge, NASM, TDM-GCC, Python 3.8, Node.js 16, Temurin JDK 8, CMake, VS Code 1.79, Geany, Vim
- Security: KeePassXC, simplewall, PuTTY, SumatraPDF
- Games: Minecraft Launcher, Prism Launcher, Mindustry, OpenTTD, OpenRA, SuperTux, Minetest

**Remote (20, downloaded from vendor):**
- Browsers: Opera 95, Vivaldi 6.1, Brave 1.47
- Internet: Thunderbird 115 ESR, TeamViewer 15, WinSCP 6.3
- Graphics: GIMP 2.10, Blender 3.3 LTS, Krita 5.2, IrfanView 4.6
- Docs: LibreOffice 7.6
- Security: Wireshark 3.6
- Games: SuperTuxKart 1.4, Warzone 2100 4.3.5, Widelands 1.2.1, Endless Sky 0.10.10, Teeworlds 0.7.5, AssaultCube 1.3.0.2, Xonotic 0.8.6, Hedgewars 1.0.0

*Versions pinned to last Windows 8/8.1 compatible releases.*

---

## Settings

Open **Settings** (gear icon) or click your **account chip**:

| Section | What you can configure |
|---------|------------------------|
| **Account** | Create/sign in, profile picture, change password, delete account, **server sync** |
| **Catalog** | Local vs Server mode, server URL, timeout, fallback to local |
| **Downloads** | Folder, keep installers, open folder on complete, concurrent downloads, speed limit, verify checksums |
| **Installation** | Silent install, UAC/admin, confirmations, quiet uninstall, auto-close preview |
| **Appearance** | Light/Dark, 7 accents, Comfortable/Compact, Tiles/List, Tile size (S/M/L), show versions, animations |
| **Behavior** | Default category, auto-refresh, remember category, warn on exit, check updates, minimize to tray, compatible-only filter, cache server catalog |
| **About & Data** | Version, paths, open settings folder, security notes |

Settings saved to `%APPDATA%\LOM_NoobStore\settings.ini`

---

## Account Security

- **Local only by default** — stored in `%APPDATA%\LOM_NoobStore\account.ini`
- **Password**: 16-byte random salt + PBKDF2-HMAC-SHA256 (120,000 iterations)
- **Plaintext password never written to disk**
- **Server sync** (optional): uploads profile + salted hash only; verifies password locally on restore
- **HTTPS recommended** for any public server

---

## Uninstall Apps

1. Select installed app → **Uninstall** (in list or preview)
2. Uses Windows uninstall registry → runs app's quiet uninstaller
3. **Cancel** button available during uninstall
4. Portable apps (zip/jar) removed from store list only

---

## Screenshots

| Tiles View | List View | Settings |
|------------|-----------|----------|
| ![Tiles](docs/tiles.png) | ![List](docs/list.png) | ![Settings](docs/settings.png) |

---

## System Requirements

| OS | Runtime |
|----|---------|
| Windows 8 / 8.1 | .NET Framework 4.5.1 (built-in) |
| Windows 10 1607+ / 11 | .NET Framework 4.5.1 or .NET 8 Desktop Runtime |

---

## License

**MIT License** — see [LICENSE.txt](LICENSE.txt)

Third-party apps are owned by their respective vendors and downloaded from official sources.

---

## Links

- **Releases**: [GitHub Releases](https://github.com/LOM-Noob/lom_store/releases)
- **Issues**: [GitHub Issues](https://github.com/LOM-Noob/lom_store/issues)
- **Server (self-host)**: See `lom_admin_server.py` in repo (separate, proprietary)
