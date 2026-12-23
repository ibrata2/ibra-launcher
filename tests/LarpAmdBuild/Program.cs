// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var temp = Directory.CreateTempSubdirectory("launcher-larp-amd-");
try
{
    var folder = temp.FullName;
    var file = Path.Combine(folder, "BUILD.txt");
    void Check(bool valid, string label)
    {
        if (!valid) throw new Exception(label);
    }

    Check(LarpAmdBuild.TagIn(folder) == null && LarpAmdBuild.InstalledTag(folder, "amd-4.7.3") == "amd-4.7.3", "No BUILD.txt");

    foreach (var (line, expected) in new (string, string?)[]
    {
        // The first line of the amd-4.7.4 release, as it ships.
        ("larp.exe built from github.com/iceboerg00/larp-amd, tag amd-4.7.4, commit b6f8949 (Windows x64, Rust 1.98.1, MSVC). What changed since 4.7.3: see the release notes of amd-4.7.4.", "amd-4.7.4"),
        ("larp.exe built from git.gtahub.st/github/iceboerg00--larp-amd, tag amd-4.7.", "amd-4.7"),
        ("larp.exe built from github.com/iceboerg00/larp-amd, tag v2026.12.06-amd-4.5.1, commit abc", "v2026.12.06-amd-4.5.1"),
        ("larp.exe built from github.com/iceboerg00/larp-amd, tag main", null),
        ("larp.exe built from github.com/iceboerg00/larp-amd", null),
        ("LarpCity v1.3.1 - Windows AMD (UPDATE)", null),
        ("my own branch, tag amd-9.9", null),
        ("unknown\nlarp.exe built from github.com/iceboerg00/larp-amd, tag amd-4.7.4", null),
        ("", null)
    })
    {
        File.WriteAllText(file, line);
        Check(LarpAmdBuild.TagIn(folder) == expected, "Tag of: " + line);
    }

    File.WriteAllText(file, "larp.exe built from github.com/iceboerg00/larp-amd, tag amd-4.7.4, commit b6f8949");
    Check(LarpAmdBuild.InstalledTag(folder, "amd-4.7.3") == "amd-4.7.4", "Updated by hand (#1060)");
    Check(LarpAmdBuild.InstalledTag(folder, "v2026.12.06-amd-4.5.1") == "amd-4.7.4", "Updated by hand from an old tag");
    Check(LarpAmdBuild.InstalledTag(folder, "manual") == "amd-4.7.4", "A folder added by hand");
    Check(LarpAmdBuild.InstalledTag(folder, "amd-4.7.5") == "amd-4.7.5", "A release with an old BUILD.txt");
    Check(LarpAmdBuild.InstalledTag(folder, "") == "", "Nothing saved");

    foreach (var (candidate, current, expected) in new (string, string, bool?)[]
    {
        ("amd-4.7.4", "amd-4.7.3", true),
        ("amd-4.7.3", "amd-4.7.4", false),
        ("amd-4.7.4", "amd-4.7.4", false),
        ("amd-4.10", "amd-4.9.9", true),
        ("amd-4.7.1", "amd-4.7", true),
        ("amd-4.7", "v2026.12.06-amd-4.5.1", true),
        ("v2026.12.05-amd-4.2", "v2026.12.05-amd-4.1", true),
        ("v2026.12.06-amd-4.3", "v2026.12.06-amd-4.3-test1", true),
        ("v2026.12.06-amd-4.3-test1", "v2026.12.06-amd-4.3", false),
        ("amd-4.7.4", "manual", null),
        ("v1.2.4", "v1.2.3", null),
        ("amd-4.7.4", "v2026.12.05-amd-rdna2-test", null)
    })
        Check(LarpAmdBuild.IsNewer(candidate, current) == expected, $"{candidate} against {current}");

    File.WriteAllText(file, "github.com/iceboerg00/larp-amd, tag amd-4.7.4" + new string(' ', 65536));
    Check(LarpAmdBuild.TagIn(folder) == null, "Oversized file");
    Console.WriteLine("Larp-AMD installed build and version order passed.");
}
finally
{
    temp.Delete(recursive: true);
}
