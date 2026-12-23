// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
}

var profile = Directory.CreateTempSubdirectory("git-detection-");
try
{
    var install = Path.Combine(profile.FullName, "Programs", "Git");
    var cmd = Path.Combine(install, "cmd");
    var bin = Path.Combine(install, "bin");
    var custom = Path.Combine(profile.FullName, "Portable Git テスト");
    var git = Path.Combine(cmd, "git.exe");
    var portable = Path.Combine(custom, "git.exe");
    Directory.CreateDirectory(cmd);
    Directory.CreateDirectory(bin);
    Directory.CreateDirectory(custom);
    Check(GitInstallation.IsGit("git") && GitInstallation.IsGit("Git.EXE") &&
        !GitInstallation.IsGit(portable) && !GitInstallation.IsGit("git-helper"), "only bare Git commands");
    Check(GitInstallation.Find(null, [install]) == null, "no executable");
    File.WriteAllText(git, "inert");
    File.WriteAllText(Path.Combine(bin, "git.exe"), "inert");
    Check(GitInstallation.Find(null, [install]) == git, "prefer Git for Windows cmd");
    File.WriteAllText(portable, "inert");
    Check(GitInstallation.Find($"\"{custom}\";{cmd}", [install]) == portable, "preserve PATH order and spaces");
    Check(GitInstallation.Find(";.;bin; ", ["", ".", install]) == git, "ignore relative folders");
    File.Delete(git);
    Check(GitInstallation.Find(cmd, [install]) == Path.Combine(bin, "git.exe"), "recover after a removed command");
    File.Delete(Path.Combine(bin, "git.exe"));
    Check(GitInstallation.Find(cmd, [install]) == null, "removed installation no longer reported");
}
finally { profile.Delete(recursive: true); }
