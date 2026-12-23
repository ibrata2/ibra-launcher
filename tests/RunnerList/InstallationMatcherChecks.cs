// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Models;
using AmericasLauncher.Services;

internal static class InstallationMatcherChecks
{
    public static void Run(string root, IEnumerable<RunnerProfile> profiles)
    {
        var matcher = new InstallationMatcher(new RunnerRegistry(profiles));
        var repositories = new Dictionary<string, string>
        {
            ["vodka"] = "https://github.com/skuza-oss/vodka",
            ["vodka-rdna"] = "https://github.com/VGLALALA/vodka-rdna",
            ["sandbar"] = "https://github.com/SandBar-developer/VIctory-SandBar.git",
            ["victory-bogdy"] = "https://github.com/ByBogdy/victory-bogdy.git",
        };

        string Put(params string[] parts)
        {
            var file = Path.Combine(parts.Prepend(root).ToArray());
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "inert");
            return file;
        }

        void Check(bool condition, string what)
        {
            if (!condition) throw new Exception("Failed: " + what);
        }

        string Dir(params string[] parts) => Path.Combine(parts.Prepend(root).ToArray());

        FoundInstall? Find(string id, string folder, IReadOnlyDictionary<string, string> urls) =>
            (matcher.SelectFolder(id, folder, urls) as FolderSelection.Match)?.Install;

        var empty = Directory.CreateDirectory(Dir("empty")).FullName;
        foreach (var id in new[] { "darner", "revictory", "foxhound" })
            Check(matcher.SelectFolder(id, empty, repositories) is FolderSelection.Destination, $"{id} should allow an empty destination");
        foreach (var id in new[] { "sandbar", "victory-bogdy", "minixs", "cnf-community" })
            Check(!matcher.CanUseDestination(id, empty), $"{id} accepted an empty destination");

        var wrong = Put("wrong", "random.exe");
        Check(!matcher.CanUseDestination("revictory", Dir("wrong")), "a populated folder was treated as empty");
        foreach (var id in new[] { "sandbar", "revictory", "minixs", "cnf-community", "darner" })
        {
            Check(!matcher.CanAdopt(new FoundInstall(id, empty, "")), $"{id} accepted a missing executable");
            Check(!matcher.CanAdopt(new FoundInstall(id, Dir("wrong"), wrong)), $"{id} accepted an unrelated executable");
        }

        // A plain Vodka release folder, and one built from source.
        Put("games", "Vodka release", "vodka.exe");
        Put("games", "vodka-src", "target", "release", "vodka.exe");
        var release = Find("vodka", Dir("games", "Vodka release"), repositories);
        Check(release?.Folder == Dir("games", "Vodka release"), "a release folder");
        var source = Find("vodka", Dir("games", "vodka-src"), repositories);
        Check(source?.Folder == Dir("games", "vodka-src") && source.Exe.EndsWith("vodka.exe"), "a built checkout");
        Check(Find("vodka", Dir("games", "vodka-src", "target", "release"), repositories)?.Folder
              == Dir("games", "vodka-src"), "picking target\\release means the checkout");
        Check(Find("vodka", Dir("games"), repositories) != null, "picking the parent folder");
        Check(Find("darner", Dir("games", "vodka-src"), repositories) == null, "another runner's folder");
        // Prebuilt Vodka-RDNA uses the same executable name as Vodka.
        var rdnaPick = Find("vodka-rdna", Dir("games", "Vodka release"), repositories);
        Check(rdnaPick?.RunnerId == "vodka-rdna" && rdnaPick.Folder == Dir("games", "Vodka release"),
            "picking a prebuilt vodka.exe folder for vodka-rdna binds to vodka-rdna");

        var prebuilt = matcher.Finder.Identify(Dir("games", "Vodka release"), repositories).Single();
        Check(prebuilt.RunnerId == null && matcher.Resolve(prebuilt).RunnerId == "vodka" &&
            matcher.Resolve(prebuilt, "vodka-rdna").RunnerId == "vodka-rdna", "incorrect default or explicit Vodka selection");
        Put("rdna", "target", "release", "vodka.exe");
        File.WriteAllText(Put("rdna", ".git", "config"),
            "[remote \"upstream\"]\nurl = " + repositories["vodka"] + "\n[remote \"origin\"]\nurl = " + repositories["vodka-rdna"]);
        var rdna = matcher.Finder.Identify(Dir("rdna"), repositories).Single();
        Check(rdna.RunnerId == "vodka-rdna" && matcher.Resolve(rdna, "vodka").RunnerId == "vodka-rdna",
            "the selected card overrode a known Git origin");
        Check(matcher.SelectFolder("vodka", Dir("rdna"), repositories) is FolderSelection.Incompatible,
            "a known RDNA checkout matched the Vodka card");

        // victory.exe: the checkout's origin tells which runner; without one the player chooses.
        Put("loose", "victory.exe");
        var loose = matcher.Finder.Identify(Dir("loose"), repositories).Single();
        var withoutSandbar = new InstallationMatcher(new RunnerRegistry([]));
        Check(withoutSandbar.Choices(loose) is ["revictory"], "a removed SandBar profile was offered");
        Check(matcher.Choices(loose) is ["revictory", "sandbar"], "choices for a standalone victory.exe");
        Check(Find("revictory", Dir("loose"), repositories)?.Exe == loose.Exe, "ReVIctory uses a standalone exe");
        Check(Find("sandbar", Dir("loose"), repositories)?.Exe == loose.Exe, "SandBar uses a standalone exe");
        Check(Find("victory-bogdy", Dir("loose"), repositories) == null, "Bogdy cannot use a standalone exe");

        var builtExe = Put("built", "target", "release", "victory.exe");
        var unidentifiedBuild = matcher.Finder.Identify(Dir("built"), repositories).Single();
        Check(!withoutSandbar.CanAdopt(unidentifiedBuild), "no compatible profile remains");
        Check(matcher.Choices(unidentifiedBuild) is ["sandbar"], "choices for an unidentified source build");
        Check(matcher.SelectFolder("revictory", Dir("built"), repositories) is FolderSelection.Incompatible,
            "an incompatible checkout became a ReVIctory destination");
        Check(Find("sandbar", Dir("built"), repositories)?.Exe == builtExe, "SandBar uses a source build");
        Check(Find("victory-bogdy", Dir("built"), repositories) == null, "Bogdy cannot use a source build");

        // Older Bogdy checkouts still have a recognizable Git origin. A match bypasses the runner picker.
        Put("bogdy", "target", "release", "victory.exe");
        File.WriteAllText(Put("bogdy", ".git", "config"), "url = " + repositories["victory-bogdy"]);
        var bogdy = matcher.Finder.Identify(Dir("bogdy"), repositories).Single();
        Check(!matcher.CanAdopt(bogdy), "a known Bogdy build should not be offered for import");
        Put("package", "victory-amd.exe");
        Check(!matcher.CanAdopt(matcher.Finder.Identify(Dir("package"), repositories).Single()), "Bogdy package offered for import");
        Check(Find("victory-bogdy", Dir("bogdy"), repositories) == null, "Git origin bypassed the import restriction");

        Check(Find("sandbar", Dir("bogdy"), repositories) == null, "a known Bogdy build fell back to SandBar");
        Check(!withoutSandbar.CanAdopt(loose with { RunnerId = "sandbar" }), "a missing profile could still be linked");

        Check(Find("custom", Dir("loose"), repositories) != null, "a custom slot takes what was picked");
        Check(Find("CUSTOM3", Dir("loose"), repositories) != null, "slot lookup ignores case");
        Check(Find("custom42", Dir("loose"), repositories) == null, "a hand-added profile took a slot's exe");

        // A custom runner whose program is named like its repository (#1033), as its release and as a checkout.
        var tequila = new Dictionary<string, string>(repositories) { ["custom2"] = "https://github.com/recompdev/tequila.git/" };
        foreach (var name in new[] { "tequila.exe", "tequila-launcher.exe", "SDL3.dll" }) Put("own", "Tequila", name);
        var own = Find("custom2", Dir("own", "Tequila"), tequila);
        Check(own?.Folder == Dir("own", "Tequila") && own.Exe == Dir("own", "Tequila", "tequila.exe"), "tequila.exe, not its launcher");
        Check(Find("custom2", Dir("own"), tequila)?.Exe == own!.Exe, "the parent of a custom runner's folder");
        Check(Find("custom", Dir("own", "Tequila"), tequila) == null, "another custom slot does not take it by itself");
        Put("own-src", "target", "release", "tequila.exe");
        Check(Find("custom2", Dir("own-src"), tequila)?.Folder == Dir("own-src"), "custom checkout");
        Put("other", "mine.exe");
        Check(matcher.SelectFolder("custom", Dir("other"), tequila) is FolderSelection.ChooseProgram,
            "an unexpected name requires confirmation");

        var larp = Put("cnf", "bin", "larp.exe");
        Check(!matcher.CanAdopt(new FoundInstall("cnf-amd", Dir("cnf"), larp)), "CNF without a console script");
        Put("cnf", "series-x.cmd");
        Check(Find("cnf-amd", Dir("cnf", "bin"), repositories)?.Folder == Dir("cnf"),
            "choosing bin did not select the CNF root");
        Check(Find("cnf-gimzzy", Dir("cnf"), repositories) == null, "Gimzzy accepted a configurable folder");
        var cnf = matcher.Finder.Identify(Dir("cnf"), repositories).Single();
        Check(matcher.Choices(cnf).Order().SequenceEqual(new[] { "cnf-amd", "cnf-community", "cnf-original" }),
            "only CNF variants with configurable folders can adopt an unknown Larp build");
        File.WriteAllText(Put("cnf", "BUILD.txt"), "LarpCity v1.2.4 - Windows NVIDIA");
        Check(Find("cnf-community", Dir("cnf"), repositories)?.Exe == larp &&
            matcher.SelectFolder("cnf-original", Dir("cnf"), repositories) is FolderSelection.Incompatible,
            "a known community build could be renamed and configured as Original CNF");

        foreach (var (id, name) in new[] { ("darner", "darner.exe"), ("revictory", "victory.exe"),
                     ("foxhound", "Foxhound.exe"), ("minixs", "MiniXS.exe") })
        {
            var exe = Put(id, name);
            Check(Find(id, Dir(id), repositories)?.Exe == exe, $"{id} rejected its own installation");
            Check(!matcher.CanUseDestination(id, Dir(id)), $"{id} treated a populated folder as empty");
        }
    }
}
