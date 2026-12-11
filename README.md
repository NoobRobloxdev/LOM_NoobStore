# LOM_Noob Store

A standalone app-store style installer for Windows with a Windows 8.1 Start-screen tile view. Every app in the catalog is chosen (or pinned to the last suitable version) to run on **Windows 8 / 8.1 / 10 / 11**.

![LOM_Noob Store Screenshot](docs/screenshot.png)

---

## Features

### Windows Client (WPF, .NET 4.5.1 / .NET 8)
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

### Server (Python 3, stdlib only)
- **Single file**: `lom_admin_server.py` (~37 KB)
- **Static file serving** - metadata.json, icons, installers
- **Account sync API**: `GET/PUT /accounts/<sha256(email)>.json`
- **Admin Web UI** at `/admin`:
  - Login page with session cookies (HttpOnly, SameSite=Lax)
  - Dashboard: server info, port scanner (8000-9000), catalog apps, accounts
  - Account management: reset password, delete account
  - Logout button
- **Tokens**: Separate admin token (`LOM_ADMIN_TOKEN`) and sync token (`LOM_ACCOUNT_TOKEN`)
- **Runs on Raspberry Pi 3B+**, any Linux, Windows, macOS

---

## Quick Start

### Windows Client

1. **Download installer** from [Releases](https://github.com/LOM-Noob/lom_store/releases)
   - `LOM_NoobStore_Setup_v2.7.0.exe` — Full offline (1.5 GB, all apps bundled)
   - `LOM_NoobStore_Network_Setup_v2.7.0.exe` — Network (3 MB, downloads on demand)

2. **Run installer** — creates Start Menu tile on Windows 8/8.1

3. **Optional: Connect to server**
   - Settings → Catalog → Mode: **Server**
   - Server URL: `http://YOUR_SERVER_IP:8089`
   - Settings → Account → Enable sync → Sync token: `your-sync-token`

### Server (Raspberry Pi / Linux)

```bash
# 1. Clone or copy server folder
git clone https://github.com/LOM-Noob/lom_store.git
cd lom_store/lom_server_deploy

# 2. Run directly
python3 lom_admin_server.py --port 8089 --bind 0.0.0.0 \
  --admin-token changeme123 --sync-token syncsecret456

# 3. Or install as systemd service (auto-start on boot)
sudo tee /etc/systemd/system/lom-server.service > /dev/null << 'EOF'
[Unit]
Description=LOM_Noob Store Admin Server
After=network.target

[Service]
Type=simple
User=pi
WorkingDirectory=/home/pi/lom_server_deploy
ExecStart=/usr/bin/python3 /home/pi/lom_server_deploy/lom_admin_server.py --port 8089 --bind 0.0.0.0 --admin-token changeme123 --sync-token syncsecret456
Restart=always
RestartSec=5

[Install]
WantedBy=multi-user.target
EOF

sudo systemctl daemon-reload
sudo systemctl enable lom-server
sudo systemctl start lom-server
```

### Access Points

| URL | Purpose |
|-----|---------|
| `http://SERVER:8089/admin` | Admin Web UI (login with admin token) |
| `http://SERVER:8089/accounts/` | Account Sync API (Windows client) |
| `http://SERVER:8089/metadata.json` | App catalog |
| `http://SERVER:8089/icons/` | App icons |
| `http://SERVER:8089/apps/` | Bundled installers (if hosted) |

---

## Project Structure

```
lom_store/
├── LOM_NoobStore/              # WPF Client (.NET 4.5.1 / .NET 8)
│   ├── MainWindow.xaml(.cs)    # Main UI, install/uninstall/download logic
│   ├── SettingsWindow.xaml(.cs)# All settings panels
│   ├── AccountStore.cs         # Local account (salted SHA-256)
│   ├── AccountSyncService.cs   # Server sync (upload/download)
│   ├── AppSettings.cs          # Settings persistence
│   ├── ThemeManager.cs         # Light/Dark, accents, density
│   ├── CatalogParser.cs        # metadata.json parser
│   └── JsonLite.cs             # Dependency-free JSON
├── lom_admin_server.py         # Admin + Sync Server (Python 3)
├── metadata.json               # 73-app catalog
├── icons/                      # 83 PNG icons + tile logos
├── apps/                       # Bundled installers (offline build)
├── LOM_NoobStore_Installer.iss # Inno Setup script (full)
├── LOM_NoobStore_Network_Installer.iss # Inno Setup (network)
├── LICENSE.txt                 # MIT (client) / Proprietary (server)
├── README.txt                  # Legacy docs
└── deploy scripts              # Pi deployment helpers
```

---

## Building the Client

```bash
# Requires: .NET SDK 8.0 + .NET Framework 4.5.1 targeting pack
cd LOM_NoobStore
dotnet build LOM_NoobStore.csproj -c Release
# Output: bin/Release/net451/LOM_NoobStore.exe (Win 8/8.1 compatible)
#         bin/Release/net8.0-windows/LOM_NoobStore.dll (Modern)
```

### Build Installers (Windows only, requires Inno Setup 6+)

```bash
# Full offline installer (~1.5 GB)
iscc LOM_NoobStore_Installer.iss

# Network installer (~3 MB)
iscc LOM_NoobStore_Network_Installer.iss

# Output: installer_output/LOM_NoobStore_Setup_v2.7.0.exe
```

---

## Account Sync Details

**Security model:**
- Client generates: random 16-byte salt + PBKDF2-HMAC-SHA256 (120,000 iterations)
- Only `password_salt` + `password_hash` sent to server
- **Plaintext password never transmitted or stored**
- Server validates email matches account ID (SHA-256 of lowercase email)
- Overwrite requires `previous_password_hash` matching stored hash
- Optional `X-Store-Token` header for shared secret

**Flow:**
```
Create Account (with sync enabled)
    → Save locally (salt + hash)
    → POST /accounts/<id>.json (profile + salt + hash)
    → Server stores JSON

Restore on Another PC
    → Enter email + password
    → GET /accounts/<id>.json
    → Verify password locally against downloaded hash
    → Save locally, sign in
```

---

## Catalog (73 Apps)

**Bundled (53, offline):**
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

## Configuration

### Client Settings (`%APPDATA%\LOM_NoobStore\settings.ini`)

| Section | Key Options |
|---------|-------------|
| **Catalog** | `mode=Local\|Server`, `server_base_url`, `server_timeout_seconds`, `fallback_to_local` |
| **Account Sync** | `account_sync_enabled`, `account_sync_url`, `account_sync_token`, `account_auto_upload`, `account_require_https` |
| **Downloads** | `download_folder`, `keep_installer`, `open_folder_after_download`, `max_concurrent_downloads`, `max_download_speed_kbps`, `verify_checksums` |
| **Install** | `silent_install`, `require_admin`, `confirm_before_install`, `confirm_before_uninstall`, `silent_uninstall`, `auto_close_preview` |
| **Appearance** | `theme`, `accent`, `density`, `view_mode`, `tile_size`, `show_version_on_tiles`, `animate_transitions` |
| **Behavior** | `default_category`, `auto_refresh_minutes`, `remember_last_category`, `warn_before_exit`, `check_for_updates`, `minimize_to_tray`, `show_only_compatible`, `cache_server_catalog` |

### Server Environment Variables

| Variable | Purpose |
|----------|---------|
| `LOM_ADMIN_TOKEN` | Admin Web UI token (or `--admin-token`) |
| `LOM_ACCOUNT_TOKEN` | Account sync API token (or `--sync-token`) |

---

## License

**Client (LOM_NoobStore.exe)**: MIT License — see [LICENSE.txt](LICENSE.txt)

**Server (lom_admin_server.py)**: Proprietary — NOT open source. Included for self-hosting only. Redistribution, modification, or public hosting requires explicit permission.

**Third-party apps**: Owned by respective vendors. Downloaded from official sources.

---

## Credits

- Built for offline-friendly app installation on Windows 8/8.1+
- Icons from respective app vendors
- Inspired by Windows 8 Start Screen design language

---

## Links

- **Releases**: [GitHub Releases](https://github.com/LOM-Noob/lom_store/releases)
- **Issues**: [GitHub Issues](https://github.com/LOM-Noob/lom_store/issues)
- **Server-only download**: `pi_server_only.zip` / `pi_admin_server_only.zip`
