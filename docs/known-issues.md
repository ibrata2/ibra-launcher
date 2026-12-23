# Known issues

The questions that are asked most, with their answers. Please read this before you open an issue or a discussion, and update the launcher first: most problems below are fixed in a newer release.

If your problem is here, add what you know to the linked thread instead of opening a new one.

## Performance

**How can I compare two runners?**
On **Home → Play time → Measure performance**, import one [PresentMon console](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) CSV for A and another for B. Use one game process per file with `ProcessID`, `SwapChainAddress` and `MsBetweenPresents` columns. The launcher uses the swap chain with the most intervals. It rejects mixed processes and tied chains.

For a timed run, start a game through the launcher, return to Home, select its process and duration, then choose **Record run**. Select your own trusted PresentMon console executable. After confirmation you have five seconds to return to the game. The launcher does not download PresentMon or request administrator rights. If the game cannot be identified or capture permissions are missing, import a CSV instead.

Use the same save, route, camera, settings and warm-up each time. Repeat each run. The launcher does not move the player, load a save or close the game. FPS counts intervals between Present calls. Frame generation, dropped frames and the display can change what you see. The 1% and 0.1% lows use the slowest fraction of intervals and require at least 100 and 1,000 samples. The plots show peak interval times on the same scale, in frame order. The three hitch counts overlap.

The two results and their labels last until the launcher closes or you clear them. **Copy report** and **Export JSON** include numbers only, so add your settings and runner version separately when sharing. ([#518](https://github.com/isaac-btw/AmericasLauncher/discussions/518), [#586](https://github.com/isaac-btw/AmericasLauncher/issues/586))

## Saves

**Where are my in-game phone photos?**
For LarpCity (Community), open **Phone photos** on the runner card. The default folder is `%LOCALAPPDATA%\CNF-Larp-Community\data\7952987A\storage`. If you moved the runner, look under its current folder. For a custom data path, use **Choose folder** and select the title’s `storage` folder.

The extensionless files starting with `GA411_`, `GA412_`, `GA811_` and `GA812_` can occur in pairs. Select a file to try to preview its embedded JPEG. **Export PNG** saves a separate copy of the preview. Keep the original files in place. Other formats and runners may differ. ([#660](https://github.com/isaac-btw/AmericasLauncher/issues/660), [example folder](https://github.com/isaac-btw/AmericasLauncher/discussions/557))

**Larp-AMD shows a save folder, but the game starts over.**
Open **Save** and check the folder for the runner and title you played. After a manual ZIP extraction, you may find a second folder named **saves** inside the first. Close the game and back up both folders separately before changing anything. Compare their contents and timestamps. The launcher leaves both copies in place. An existing folder alone does not confirm that the game can read the files. ([#761](https://github.com/isaac-btw/AmericasLauncher/discussions/761))

**Where are the Vodka saves?**
In `%LOCALAPPDATA%\larp\data`. The **Save** page shows the saves folder of every runner and can open it. ([#628](https://github.com/isaac-btw/AmericasLauncher/discussions/628))

**Can I use my saves with another runner?**
Each runner has its own saves folder. The **Save** page shows them: copy the files from the folder of the old runner into the folder of the new one. A request to do this from the launcher is in [#673](https://github.com/isaac-btw/AmericasLauncher/discussions/673).

**Where can I see local achievements?**
In **CNF**, select **Larpcity (Community)** and open **Achievements**. Pick a game ID and use **Refresh** after playing. Only IDs reported on this PC are counted. An entry at 100% counts as completed. Game names, achievement names and a complete catalog are unavailable.

LarpCity [added local recording](https://github.com/larpcity/larp/commit/2566fff25b80a43ef65647c74d6f5f4935b5652a) after v1.3.1. A compatible build writes **achievements.txt** beside **settings.ini** under **data** and the eight-digit game ID. If a custom launch script sets **LARP_DATA_DIR**, use **Choose data folder** to select that directory for this view. The viewer never edits progress, changes runner paths or syncs with an online account. ([#701](https://github.com/isaac-btw/AmericasLauncher/issues/701))

## Mods

**Mods do not load in Vodka.**
Fixed after v3.0.1 ([#721](https://github.com/isaac-btw/AmericasLauncher/pull/721)). Update the launcher: the **Mods** page then has a Vodka Mods Folder row (`%LOCALAPPDATA%\larp\mods` by default) and World Smith can be installed for Vodka.

## Install and build

**Vodka stops at `LNK1104` or cannot open `msvcrt.lib`.**
The C++ compiler can be present while its libraries are missing from the build environment. The launcher checks the x64 library and header folders if Visual Studio setup leaves them out. If Build still stops, open **Visual Studio Installer → Modify** for the Visual Studio or Build Tools installation you use. Select **Desktop development with C++**, the x64/x86 MSVC tools and a Windows 10 or 11 SDK. Finish installation, reopen the launcher and choose **Build** again. Your downloaded source can stay in place. ([#796](https://github.com/isaac-btw/AmericasLauncher/issues/796))

**Vodka says “Git is unavailable” or shows only Install.**
Update the launcher first. Open **Launch → Larp Based → Vodka**. If you already installed [Git for Windows](https://git-scm.com/downloads/win), select the runner again. The launcher checks the current PATH and the registered and standard Git folders. If your copy is elsewhere, add its `cmd` folder to PATH and reopen the launcher. Choose **Install Source** and wait until the download finishes before choosing **Build**. ([#795](https://github.com/isaac-btw/AmericasLauncher/discussions/795))

**"The game exe must be inside the selected game folder."**

Open **Settings** and choose **Game**. Use **Select Game Folder** to choose the folder containing your unpacked game files. Then use **Select Game Exe** to choose the game's own .exe file in that folder or a subfolder. If you moved the game, check both paths. A runner such as larp.exe and the launcher itself are separate programs. Leave them in their own folders. ([#781](https://github.com/isaac-btw/AmericasLauncher/discussions/781))

**Vodka: "Command failed with exit code 255" during the build.**
Fixed after v3.0.1. Update the launcher and build again. ([#693](https://github.com/isaac-btw/AmericasLauncher/issues/693))

**Vodka: the source cannot be downloaded although Git is installed.**
The launcher needs Git for Windows (winget package `Git.Git`). Another Git package, such as `Microsoft.Git`, is not enough. ([#665](https://github.com/isaac-btw/AmericasLauncher/discussions/665))

**"The SSL connection could not be established" when a runner is downloaded.**
Update the launcher to the newest release. ([#560](https://github.com/isaac-btw/AmericasLauncher/discussions/560))

**Larpcity: "Could not read the community releases", or the list keeps loading.**
Fixed in an update. Update the launcher. ([#546](https://github.com/isaac-btw/AmericasLauncher/discussions/546))

## In game

**Vodka crashes with error -2005270523.**
That number is Windows' "graphics device removed" error (`0x887A0005`): the graphics driver stopped or was reset while the game ran. There is no confirmed fix in the launcher yet. Please post your graphics card and driver version in [#699](https://github.com/isaac-btw/AmericasLauncher/discussions/699) instead of a new thread.

**LarpCity shows the wrong build for my graphics card**

Check the first line of `BUILD.txt` in the LarpCity folder. It tells you which package is installed. On **Launch → Larp Based → Larpcity (Community)**, choose the build for your graphics card. Changing this choice sets the next download. To replace the installed build, choose **Install → Stable Last**. A switch to another platform needs the full package, even when the version number is unchanged.

For [v1.3.1](https://github.com/larpcity/larp/releases/tag/v1.3.1), the NVIDIA package ends in `-windows-FULL.zip`. The AMD and Intel Arc packages end in `-windows-amd-FULL.zip` and `-windows-arc-FULL.zip`. A different build is one thing to check after [a graphics device error](https://github.com/isaac-btw/AmericasLauncher/issues/784). The exit code alone does not identify the cause.

**Ultrawide and other aspect ratios in Vodka.**
Planned. ([#674](https://github.com/isaac-btw/AmericasLauncher/issues/674))

## Still stuck?

Ask in [Q&A](https://github.com/isaac-btw/AmericasLauncher/discussions/categories/q-a) or on [Discord](https://discord.gg/NSMRVUbHmJ). Say which launcher version and runner you use, and paste the text from the launcher's log box.
