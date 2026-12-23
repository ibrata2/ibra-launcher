// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

// Supply just the file signatures under test. Discovery needs no cards or launcher settings.
var finder = new InstallFinder([
    ("vodka", "vodka.exe"), ("vodka-rdna", "vodka.exe"), ("darner", "darner.exe"),
    ("sandbar", "victory.exe"), ("revictory", "victory.exe"), ("victory-bogdy", "victory-amd.exe")
]);

var repositories = new Dictionary<string, string>
{
    ["vodka"] = "https://github.com/skuza-oss/vodka",
    ["vodka-rdna"] = "https://github.com/VGLALALA/vodka-rdna",
    ["sandbar"] = "https://github.com/SandBar-developer/VIctory-SandBar.git",
    ["victory-bogdy"] = "https://github.com/ByBogdy/victory-bogdy.git",
};

var root = Directory.CreateTempSubdirectory("launcher-installs-");
try
{
    string Put(params string[] parts)
    {
        var file = Path.Combine(parts.Prepend(root.FullName).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "inert");
        return file;
    }

    void Check(bool condition, string what)
    {
        if (!condition) throw new Exception("Failed: " + what);
    }

    string Dir(params string[] parts) => Path.Combine(parts.Prepend(root.FullName).ToArray());

    // A plain Vodka release folder, and one built from source.
    Put("games", "Vodka release", "vodka.exe");
    Put("games", "vodka-src", "target", "release", "vodka.exe");
    Check(finder.Identify(Dir("games", "Vodka release"), repositories) is [{ RunnerId: null }], "a Vodka release");
    Check(finder.Identify(Dir("games", "vodka-src"), repositories) is [{ RunnerId: null }], "a Vodka checkout");
    // The Git origin distinguishes a Vodka-RDNA checkout from Vodka.
    Put("rdna-src", "target", "release", "vodka.exe");
    File.WriteAllText(Put("rdna-src", ".git", "config"), "url = https://github.com/VGLALALA/vodka-rdna.git");
    var rdnaId = finder.Identify(Dir("rdna-src"), repositories);
    Check(rdnaId is [{ RunnerId: "vodka-rdna" }], "a Vodka-RDNA checkout is identified as vodka-rdna");

    // victory.exe: the checkout's origin tells which runner; without one the player chooses.
    Put("sb", "target", "release", "victory.exe");
    File.WriteAllText(Put("sb", ".git", "config"), "url = https://github.com/SandBar-developer/VIctory-SandBar.git");
    var sandbar = finder.Identify(Dir("sb"), repositories);
    Check(sandbar is [{ RunnerId: "sandbar" }], "a SandBar checkout");
    Put("loose", "victory.exe");
    var loose = finder.Identify(Dir("loose"), repositories);
    Check(loose is [{ RunnerId: null }], "a lone victory.exe is listed once");
    // Discovery reports both old source builds and current packages even though Bogdy cannot adopt either.
    Put("bogdy", "target", "release", "victory.exe");
    File.WriteAllText(Put("bogdy", ".git", "config"), "url = " + repositories["victory-bogdy"]);
    Check(finder.Identify(Dir("bogdy"), repositories) is [{ RunnerId: "victory-bogdy" }], "old Bogdy checkout");
    var packageExe = Put("package", "victory-amd.exe");
    Check(finder.Identify(Dir("package"), repositories) is [{ RunnerId: "victory-bogdy" } package]
        && package.Exe == packageExe, "a Bogdy package");

    // A custom runner whose program is named like its repository (#1033), as its release and as a checkout.
    var tequila = new Dictionary<string, string>(repositories) { ["custom2"] = "https://github.com/recompdev/tequila.git/" };
    foreach (var name in new[] { "tequila.exe", "tequila-launcher.exe", "SDL3.dll" }) Put("own", "Tequila", name);
    Check(finder.Identify(Dir("own", "Tequila"), tequila) is [{ RunnerId: "custom2" }], "dropping the folder finds it");
    Put("own-src", "target", "release", "tequila.exe");
    Check(finder.Identify(Dir("own-src"), tequila) is [{ RunnerId: "custom2" }], "a custom checkout");
    foreach (var url in new[] { "", "https://github.com/someone/vodka", "https://example.com/a/b?c", "/" })
        Check(finder.Identify(Dir("games", "Vodka release"), new Dictionary<string, string> { ["custom"] = url })
            is [{ RunnerId: null }], "a custom address does not take another runner's name: " + url);

    // Any other name is the player's choice.
    string[] Programs(params string[] parts) => InstallFinder.Programs(Dir(parts)).Select(f => Path.GetFileName(f)!).Order().ToArray();
    Check(Programs("own", "Tequila") is ["tequila.exe"], "the only program, without the launcher");
    foreach (var name in new[] { "mine.exe", "setup.exe", "unins000.exe", "game_scarlett_master.exe", "readme.txt" }) Put("other", name);
    Check(Programs("other") is ["mine.exe"], "an unexpected name is offered, not taken");
    Put("other", "second.exe");
    Check(Programs("other") is ["mine.exe", "second.exe"], "several programs");
    Check(Programs("missing").Length == 0 && Programs("cnf-empty").Length == 0, "nothing to offer");

    // CNF variants come from what the build says, never from a folder that merely mentions amd.
    foreach (var (folder, build) in new[]
             {
                 ("CNF-Larp", ""),
                 ("city", "LarpCity v1.2.4 - Windows NVIDIA"),
                 ("amd", "larp.exe built from github.com/iceboerg00/larp-amd, tag amd-4.6.1"),
                 ("my-amd-build", "my own branch - bin\\larp.exe SHA-256 abc"),
             })
    {
        Put("cnf", folder, "bin", "larp.exe");
        Put("cnf", folder, "series-x.cmd");
        if (build != "") File.WriteAllText(Dir("cnf", folder, "BUILD.txt"), build);
    }
    foreach (var (folder, id) in new[]
             {
                 ("CNF-Larp", "cnf-original"), ("city", "cnf-community"),
                 ("amd", "cnf-amd"), ("my-amd-build", null),
             })
        Check(finder.Identify(Dir("cnf", folder), repositories) is [var one] && one.RunnerId == id, folder);
    Check(InstallFinder.Describe(Dir("cnf", "my-amd-build")) == "my own branch", "the build names itself");

    // The search finds them all, skips what it should and stops at the depth limit.
    Put("Windows", "vodka.exe");
    Put("a", "b", "c", "d", "e", "f", "darner.exe");
    var found = new List<FoundInstall>();
    finder.Search(new[] { root.FullName }, repositories, found.Add, null, CancellationToken.None);
    Check(found.Count(f => f.RunnerId == null && Path.GetFileName(f.Exe) == "vodka.exe") == 2, "both Vodka copies, not the one under Windows");
    Check(found.Count(f => f.RunnerId == "victory-bogdy") == 2, "search recognizes both Bogdy layouts");
    Check(found.All(f => f.RunnerId != "darner"), "below the depth limit");
    // A folder listed as a root of its own is searched from there, and only once.
    found.Clear();
    finder.Search(new[] { Dir("a", "b", "c"), root.FullName }, repositories, found.Add, null, CancellationToken.None);
    Check(found.Count(f => f.RunnerId == "darner") == 1 && found.Count(f => f.RunnerId == null && Path.GetFileName(f.Exe) == "vodka.exe") == 2, "a root below a root");
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    found.Clear();
    finder.Search(new[] { root.FullName }, repositories, found.Add, null, cancelled.Token);
    Check(found.Count == 0, "a cancelled search");

    Console.WriteLine("Install finder checks passed.");
}
finally
{
    root.Delete(recursive: true);
}
