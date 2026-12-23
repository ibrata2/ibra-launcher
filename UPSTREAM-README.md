<h3 align="center">☕ <a href="https://buymeacoffee.com/americaslauncher">BUY ME A COFFEE</a></h3>
<p align="center"><b>You can buy me a coffee to support and develop Americas Launcher. Remember, the Launcher is free and will always remain free!</b></p>
<p align="center"><b><a href="docs/bnb-wallet.txt">BNB Smart Chain wallet (BEP-20)</a></b> (Only for AI membership purchases.)</p>

<p align="center">
  <img src="docs/images/banner.svg" alt="Americas Launcher: the modern launcher for Windows" width="100%">
</p>

<p align="center">
  <b><a href="https://github.com/isaac-btw/AmericasLauncher/releases/latest">Download the latest release</a></b> &nbsp;|&nbsp;
  <b><a href="#how-to-use">How to use</a></b> &nbsp;|&nbsp;
  <b><a href="https://github.com/isaac-btw/AmericasLauncher/releases">What's new</a></b>
</p>

<p align="center">
  <a href="https://github.com/isaac-btw/AmericasLauncher/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/isaac-btw/AmericasLauncher?label=release&labelColor=3a3a3a&color=c42b1c"></a>
  <img alt="Platform: Windows 10/11 x64" src="https://img.shields.io/badge/Windows-10%2F11%20x64-0067c0?labelColor=3a3a3a">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-512bd4?labelColor=3a3a3a">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/github/license/isaac-btw/AmericasLauncher?labelColor=3a3a3a&color=c42b1c"></a>
  <a href="https://discord.gg/NSMRVUbHmJ"><img alt="Discord" src="https://img.shields.io/badge/Discord-join%20us-5865f2?logo=discord&logoColor=white&labelColor=3a3a3a"></a>
</p>

<p align="center">
  <a href="docs/known-issues.md">Known issues</a> &nbsp;|&nbsp;
  <a href="https://github.com/isaac-btw/AmericasLauncher/issues/new/choose">Report a bug</a> &nbsp;|&nbsp;
  <a href="#installation">Installation</a> &nbsp;|&nbsp;
  <a href="https://github.com/isaac-btw/AmericasLauncher-linux">Linux launcher</a>
</p>

<p align="center">
  Americas Launcher sets up, updates, builds and launches the runners for the game on your own PC, with live port progress tracking built in.
</p>

> [!IMPORTANT]
> This project is intended **only for games you legally own**, unpacked on your own PC. Americas Launcher does **not** include, download, or distribute games, keys, or console SDK files.

<table align="center">
  <tr>
    <td align="center" width="33%" valign="top">
      <b>Windows</b> (this repository)<br>
      <img alt="Windows: working" src="https://img.shields.io/badge/status-working-2ea44f?labelColor=3a3a3a"><br>
      <a href="https://github.com/isaac-btw/AmericasLauncher">AmericasLauncher</a>
    </td>
    <td align="center" width="33%" valign="top">
      <b>Linux</b><br>
      <img alt="Linux: working" src="https://img.shields.io/badge/status-working-2ea44f?labelColor=3a3a3a"><br>
      <a href="https://github.com/isaac-btw/AmericasLauncher-linux">AmericasLauncher-linux</a>, maintained by <a href="https://github.com/crypticcfrost">crypticcfrost</a>, open for pull requests
    </td>
    <td align="center" width="33%" valign="top">
      <b>macOS</b><br>
      <img alt="macOS: working" src="https://img.shields.io/badge/status-working-2ea44f?labelColor=3a3a3a"><br>
      <a href="https://github.com/JzM1ckey/AmericasLauncher-MacOS">AmericasLauncher-MacOS</a>, maintained by <a href="https://github.com/JzM1ckey">JzM1ckey</a>
    </td>
  </tr>
</table>


<p align="center">
  <b>English</b> | <a href="readme/README.tr.md">Türkçe</a> | <a href="readme/README.ru.md">Русский</a> | <a href="readme/README.zh.md">中文</a> | <a href="readme/README.es.md">Español</a> | <a href="readme/README.it.md">Italiano</a> | <a href="readme/README.pl.md">Polski</a> | <a href="readme/README.pt-BR.md">Português (BR)</a> | <a href="readme/README.hi.md">हिन्दी</a> | <a href="readme/README.uk.md">Українська</a> | <a href="readme/README.fr.md">Français</a> | <a href="readme/README.th.md">ไทย</a> | <a href="readme/README.ar.md">العربية</a>
</p>

<p align="center">
  <a href="#screenshots">Screenshots</a> ·
  <a href="#installation">Installation</a> ·
  <a href="#features">Features</a> ·
  <a href="#how-to-use">How to use</a> ·
  <a href="#reference">Reference</a> ·
  <a href="#building-from-source">Building</a> ·
  <a href="#license">License</a>
</p>

---

## Screenshots

Everything is managed from the sidebar: **Home**, **Release Notes**, **Launch**, **Save**, **Mods**, **Folders**, **Port Status** and **Settings**.

<p align="center">
  <img src="docs/images/home-view.png" alt="Americas Launcher: Home" width="100%">
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/images/cnf-view.png" alt="Americas Launcher: Larp Based Runners"><br><sub><b>Larp Based Runners</b>: each runner with its own steps and log</sub></td>
    <td width="50%"><img src="docs/images/settings-view.png" alt="Americas Launcher: Settings"><br><sub><b>Settings</b>: game folder, updates, Custom Runners and storage</sub></td>
  </tr>
</table>

## Installation

### What you need

| Requirement | Details |
|---|---|
| **A PC** | Windows 10 or 11 (64-bit) with [winget](https://learn.microsoft.com/windows/package-manager/) (App Installer) and a D3D12-capable GPU |
| **Disk and network** | Several GB of free disk space and an internet connection for the first setup |
| **Your own game files** | Unpacked in a folder on your PC |

The launcher fetches the build tools a runner needs (Git, the Visual Studio Build Tools for C++, Rust and, for some runners, PowerShell 7) with winget on the first **Install**. A Windows permission prompt may appear.

**Using a proxy or a private certificate authority?** Runner downloads use public repositories. To avoid sign-in prompts, Git runs without the system and global Git configuration. If your network requires a proxy or a CA bundle, set `HTTPS_PROXY` or `GIT_SSL_CAINFO` for the launcher process before opening it. Git also accepts proxy and CA overrides supplied through `GIT_CONFIG_COUNT`, including settings for a specific HTTPS address. Keep certificate verification enabled.

### Install and start

1. Download `AmericasLauncher-vX.Y.Z-win-x64.zip` from the [Releases](https://github.com/isaac-btw/AmericasLauncher/releases/latest).
2. Unpack it into a folder of your own and run `AmericasLauncher.exe`. The release is self-contained, so no .NET install is needed.
3. Follow [How to use](#how-to-use): pick your Game Folder, choose a runner and press **Install**.

The launcher updates itself: it checks for a new version on startup, and the optional **Auto Update** switch installs it when the launcher opens.

## Features

<table>
  <tr>
    <td width="50%" valign="top"><b>🏠 Home</b><br>Opens on <b>Quick Play</b>, with <b>Recommended Runners for now</b> per graphics card and the <b>Planned / Future Updates</b> list under it. The <b>Release Notes</b> have their own page in the sidebar.</td>
    <td width="50%" valign="top"><b>🚀 Launch</b><br>The runner cards on <b>Launch</b> (<b>FoxHound</b> and <b>ReVIctory</b> among them) and two pages under it: <b>Larp Based Runners</b> and <b>Darner</b>. See <a href="#the-launch-pages">The Launch pages</a>.</td>
  </tr>
  <tr>
    <td valign="top"><b>💾 Save and Mods</b><br>Shows the save and mod folders of each runner. See <a href="#save-and-mods">Save and Mods</a>.</td>
    <td valign="top"><b>📡 Port Status</b><br>Live progress from <a href="https://portwatch-vi.xyz/">Portwatch VI</a>.</td>
  </tr>
  <tr>
    <td valign="top"><b>⚙️ Settings</b><br>Game folder, updates, runner links, Custom Runners, recommended settings, storage and cache. See <a href="#settings">Settings</a>.</td>
    <td valign="top"><b>🧾 Integrated log</b><br>Runner output shows in the log box inside the launcher. No separate console window pops up.</td>
  </tr>
  <tr>
    <td valign="top"><b>🔔 Update notice</b><br>On startup the launcher checks for updates and shows "New Update available" next to the title. An optional <b>Auto Update</b> switch installs new versions as soon as the launcher opens.</td>
    <td valign="top"><b>🌍 Languages</b><br>English, Russian, Ukrainian, Spanish, French, Turkish, Polish, Portuguese (BR), Simplified and Traditional Chinese, Catalan, Galician, Italian, Persian, Arabic and Thai. Pick it in **Settings > General**. Persian and Arabic use a right-to-left layout. Logs and release notes stay in English.</td>
  </tr>
</table>

## How to use

**1. Set up your game.** Open **Settings** in the left sidebar. Pick your **Game Folder** (the folder with your unpacked game files) and your **Game Executable**.

**2. Pick a runner.** Open **Launch** in the sidebar and select a runner card (**FoxHound** and **ReVIctory** are cards there), or open one of the pages under it: **Larp Based Runners** or **Darner**.

**3. Install and play.** Each page has its own **Install** / **Check for updates** and **Play** buttons. Read the log box at the bottom of the page to follow what the launcher is doing. Click **Stop** (or **Stop Game**) to close the game.

**4. Quick Play (optional).** On **Home**, **Quick Play** lets you set one runner up once, then use **Check Update / Update**, **Build** and **Play** from the front page. The gear has **Change Console**, **Change Settings**, **New Setup** and **Delete Setup**.

## Reference

### The Launch pages

| Page | What it does |
|---|---|
| **Larp Based Runners** | Four cards: Larpcity (Community), Larp-AMD, Original CNF and Vodka. See below. |
| **Darner** | Darner (Old Nvidia-VIctory) has its own page with **Install last** (newest `darner.exe` from the [releases](https://git.gtahub.st/TrustNo1/Darner/releases)) and **Install old** (pick an earlier release). **Check for updates** tells you if there is a newer one, and **Play with Framegen** starts the game. Once in the game, press **F1** for the game's own settings menu. |
| **FoxHound** | A card on the **Launch** page. Runs as a separate program. **Install** downloads its zip from the latest release and unpacks it. **Launch Game** starts `Foxhound.exe`, which has its own settings window. **Settings** opens the same settings in the launcher. |
| **ReVIctory** | A card on the **Launch** page, with the same install, update and play steps as the other runners. Its log and input line are under the buttons, and the gear holds its delete options. |

### Larp Based Runners

The page has a card for each runner at the top. Click a card to open its steps and log below it. Click the same card again to hide them. Only one runner is open at a time.

| Runner | What it is |
|---|---|
| **Larpcity (Community)** | A separate runner in `%LOCALAPPDATA%\CNF-Larp-Community`. **Install last** selects the Windows NVIDIA package from [larpcity/larp](https://github.com/larpcity/larp) (either `-windows-nvidia-FULL.zip` or `-windows-FULL.zip`). When that build is already installed, **Install last** downloads the release's small `-UPDATE.zip` over it instead, and falls back to the FULL zip if the update cannot be applied. Use **Install old** to select an older release or its Linux or Windows AMD build; it always downloads a FULL zip. The build box picks which build Install fetches. |
| **Larp-AMD** | A separate runner in `%LOCALAPPDATA%\CNF-Larp-AMD`. It installs the release zip from [iceboerg00/larp-amd](https://github.com/iceboerg00/larp-amd). Update zips are skipped. |
| **Original CNF** | The original CNF build. Its folder is `%LOCALAPPDATA%\CNF-Larp` by default. |
| **Vodka** | Built from source from [skuza/vodka](https://git.gtahub.st/skuza/vodka), releases at [skuza/vodka/releases](https://git.gtahub.st/skuza/vodka/releases). **Install / Update** offers **Install Stable** (the release GitHub marks as Latest) and **Select Version** (any release, pre-releases included; the launcher builds the chosen one). Pick the console and resolution it starts with. Its panel (banner, actions and log) is the same as the Launch pages. |

Each of the three Larp runners has the same steps:

1. **Get the runner:** **Install** (the newest release, or **Install old** to pick an earlier one), **Check for updates** and the **GitHub** button.
2. **Play:** one **Play** button with a **Series S / Series X** switch (Play uses the selected console) and **Stop**. These run `series-s.cmd` or `series-x.cmd` in the runner's folder.
3. **Game Settings:** open this after the first run to edit the title's settings for its next start (details below).

Below the steps is the log box with an input line at the bottom, so you can type into the running game.

Every install of one of these runners runs `configure.cmd` afterwards, and the Game Folder is filled in automatically. Install also keeps your save progress: files in `data` and `mods` that already exist are never overwritten or deleted. Only new files from the zip are added.

Saves are on the **Save** page, in a card for each runner (closed by default). Each card shows its own save folder.

<details>
<summary><b>Game Settings in detail</b></summary>

&nbsp;

For **Larpcity (Community)**, the launcher reads the installed title's `settings.ini` for option names, descriptions and allowed values. New options and choices appear when Larpcity includes them in that file. An update can keep an older file and its comments. Reopening Game Settings rereads the file. Older files without annotations use the built-in CNF catalog. Keyboard and mouse entries come from the installed controls files. Environment variables, command-line flags and F10 preferences without choice annotations need explicit launcher support.

Settings follow the F10 tabs:

- **Memory > Memory budgets:** select a preset or type a custom value, then click **Save**. The Community page edits the package's frame-rate cap and streaming budget in `options.ini`, F10 preferences in `menu_style.ini`, and mouse and keyboard bindings in `controls.ini`. The Memory tab shows which streaming budget is active. A package override takes precedence over the saved F10 budget.
- **Controls:** choose a profile or edit an individual binding. Use **Add key** to record another input for the same action (for example, `UP, T` for D-pad Up). **Replace** records a new binding list starting with one input. Single-input actions have a **Record** button. Esc cancels recording. **Reset** discards that action's unsaved edits and restores its last saved keys. Click **Save** to apply a change and switch to **Custom** while keeping the rest of the layout. You can also type comma-separated alternatives or `none` to clear a binding. The Play buttons select the corresponding saved console when the title folder exists.
- **HDR10:** enable HDR in Windows, then choose **Enable HDR10** in the launcher. The HDR fields show the selected display's Windows peak luminance and SDR white level. **Save** sets an override and **Auto** follows Windows again. Larpcity currently also requires HDR on its first output.
- **Display:** select a game monitor to place the window there on launch. **Runner default** leaves placement to Larpcity. If the selected monitor is disconnected, the launcher uses the runner default until it reconnects.

The Series S and Series X Play buttons pass these preferences to Larpcity at startup.

</details>

### Recommended runners

The Home screen lists the runners recommended for each graphics card:

| Graphics card | Runners |
|---|---|
| **NVIDIA** | Vodka, Larpcity (Community), Original CNF |
| **AMD** | Larpcity (Community), Larp-AMD, ReVIctory |

### Runners list

<details>
<summary><b>All runners and where they come from</b></summary>

&nbsp;

| Runner | Link |
|---|---|
| Darner (Old Nvidia-VIctory) | [git.gtahub.st/TrustNo1/Darner](https://git.gtahub.st/TrustNo1/Darner) |
| FoxHound | [git.gtahub.st/github/readmet3xt-lab--foxhound](https://git.gtahub.st/github/readmet3xt-lab--foxhound) |
| ReVIctory | [github.com/ReTerryDavis/ReVIctory](https://github.com/ReTerryDavis/ReVIctory) |
| CNF (Original) | [git.gtahub.st/recklessfish/CNF-Larp](https://git.gtahub.st/recklessfish/CNF-Larp) |
| Larpcity (Community) | [github.com/larpcity/larp](https://github.com/larpcity/larp) |
| Larp-AMD | [github.com/iceboerg00/larp-amd](https://github.com/iceboerg00/larp-amd) |
| Vodka | [git.gtahub.st/skuza/vodka](https://git.gtahub.st/skuza/vodka) |
| VIctory - SandBar | [github.com/SandBar-developer/VIctory-SandBar](https://github.com/SandBar-developer/VIctory-SandBar) |
| VIctory-bogdy | [github.com/ByBogdy/victory-bogdy](https://github.com/ByBogdy/victory-bogdy) |
| Custom Runner 1, 2, 3 | The GitHub address you enter in Settings > Custom Runners |

</details>

### Save and Mods

- **Save** shows the save folder of each runner. Darner and VIctory-based runners have their own cards, and each Larp runner has its own card. The cards are closed by default. The folder is found automatically; the **Open save folder** button opens it.
- **Mods** shows the mod folders for your runners and the built-in mod installers.
- In **Mods → Browse Portwatch mods**, search [Portwatch](https://portwatch-vi.xyz/mods/) by name or creator, filter by category and choose an installed runner. **Only reported working** shows projects where at least 75% of reports for that runner are positive. Check the number of reports and the creator’s instructions before you install.
- **Review install** downloads a supported file from the creator’s latest stable GitHub release, checks its size and SHA-256, and previews each destination. Choose **Install** to add the files or **Cancel** to leave the runner unchanged. Existing files are preserved. VIctory runners share a mods folder.
- Direct installs support standalone mod DLLs, ASI plugins, Luau scripts and ZIPs with recognized layouts. Some need VISE or ViceHook first. **Open installer** uses the launcher’s existing prompts for built-in mods. For custom setups, use **Creator’s page**. Only install mods from authors you trust. Mods can run code when the game starts.

### Port Status

The **Port Status** tab fetches live data from **[Portwatch VI](https://portwatch-vi.xyz/)** ([`4lwayz/portwatch-vi`](https://github.com/4lwayz/portwatch-vi)). It shows the overall progress, the milestones and the latest tracked updates.

### Settings

Settings has four tabs: **Launcher updates**, **Game**, **Runners & Storage** and **General** (language and the launcher switches).

| Setting | What it does |
|---|---|
| **Check for Updates** | Checks GitHub Releases for a newer launcher version. **Auto Update** installs new versions when the launcher opens. |
| **Game Folder & Game Executable** | Select your game folder and `.exe` file once. The launcher remembers them. |
| **Custom Runners** | Add up to three runners of your own. Paste a GitHub repository URL (without `.git`). The repository must build like a VIctory fork (`cargo build --release`, `target\release\victory.exe`). |
| **Runners** | The GitHub addresses of the runners. Click one to open its page in your browser. |
| **Recommended Settings & Launch Options** | What each runner's project recommends, for the GPU you choose on the Launch page. Your own launch options win over the recommended ones. |
| **Storage & Cache** | Shows the disk space used by installed runners and the shader cache. **Cool Start (Reset)** removes all installed runners, the pipeline cache, the CNF runner folders and the ReVIctory folder, and clears the saved install state. Your Game Folder and Game Executable settings are kept, and so are the saves (`data`) and `mods` folders of every runner. In a runners folder you chose yourself, only the launcher's `sources` folder is removed. |
| **Review Before Build** | Splits Install / Update into two steps: **Update Source** downloads the runner's code without building it, and **Build** builds the downloaded code. This lets you check the code before it is built. |

### Portable launcher data

Close the launcher and create an empty `portable.txt` next to `AmericasLauncher.exe` in a writable folder. The next start uses a separate `LauncherData` folder there for settings, logs, exported saves, downloaded source, the default pipeline cache, and the default Vodka and movable CNF folders. Remove the marker while the launcher is closed to switch back. Neither action copies or deletes your existing data.

This setting covers the launcher and runners that support these folder choices. Fixed locations such as Gimzzy, Darner and ReVIctory, Windows components, and build tools can still use AppData. Custom folders and game paths keep their saved absolute paths. Check them after changing drives.

### Start a runner from a shortcut

The launcher can start a runner directly, for example from a desktop shortcut or a non-Steam game in Steam (for Steam Remote Play). It does the same as the Play button: the Series S/X choice, HDR and monitor placement. A shortcut keeps working after you move the CNF folder.

```
AmericasLauncher.exe --play cnf-community --console x --exit-on-close
```

| Option | What it does |
|---|---|
| `--play <runner>` | `cnf-original`, `cnf-community`, `cnf-amd`, `cnf-gimzzy`, `quickplay` (the runner set up in Quick Play on Home), or a runner id from the Launch list: `vodka`, `sandbar`, `victory-bogdy`, `custom`, `custom2`, `custom3`, `nvidia` (Darner), `foxhound`, `revictory`. |
| `--console s` / `--console x` | Series S or Series X, for CNF and Vodka. It applies to this start only; your saved choice stays as it is. |
| `--exit-on-close` | Closes the launcher when the game exits, so Steam sees the session end. Works with CNF and the runners on the Launch list. |
| `--update` | Vodka and Vodka-RDNA: downloads the newest source on the installed channel (Stable or Experimental), builds it if it changed, then starts the game. A version picked with Select Version is started as it is. |

In Steam: **Add a Game → Add a Non-Steam Game**, pick `AmericasLauncher.exe`, then in its **Properties** put the options in **Launch Options**. When the launcher is started this way, Auto Update waits until the next normal start.

## Building from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/isaac-btw/AmericasLauncher.git
cd AmericasLauncher/src/AmericasLauncher
dotnet run
```

To create a release build:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -o publish
```

## License

[GNU GPL v3](LICENSE) (`GPL-3.0-only`).

## Disclaimer

> [!WARNING]
> Americas Launcher is an independent open-source project and has **no affiliation, association, authorization, endorsement, or connection whatsoever with Grand Theft Auto (GTA), Rockstar Games, or Take-Two Interactive**. It is also not affiliated with the developers of VIctory, ReVIctory or Portwatch VI. Those projects are developed separately under their own licenses. Use of pirated or leaked content is not supported.
