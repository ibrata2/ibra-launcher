// SPDX-License-Identifier: GPL-2.0-only
using System.ComponentModel;
using AmericasLauncher.Services;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

// No real installations, PATH changes or network calls.
const int failed = unchecked((int)0x8A150006);
const string exe = @"C:\Test Cargo\bin\rustup.exe";
var log = new List<string>();
var refreshes = 0;
var probes = 0;
var direct = false;
Task<bool> Run(int? foundAfter, int exit = 0, int probeExit = 0, Exception? error = null)
{
    log.Clear();
    refreshes = probes = 0;
    direct = false;
    return RustupInstallation.EnsureAsync(
        () => refreshes == foundAfter ? exe : null,
        () => { Check(foundAfter != 0, "Reinstalled existing manager"); return Task.FromResult(exit); },
        () =>
        {
            Check(refreshes == 1 && foundAfter != 1 && !direct, "Unexpected fallback");
            direct = true;
            return Task.CompletedTask;
        },
        () => refreshes++,
        path =>
        {
            Check(path == exe, "Probed the wrong executable");
            probes++;
            return error == null ? Task.FromResult(probeExit) : Task.FromException<int>(error);
        }, log.Add);
}

bool Success() => log.Any(s => s.StartsWith("[ok]"));
Check(await Run(0) && refreshes == 0 && probes == 1, "Existing manager should work without a default toolchain");
Check(await Run(1) && refreshes == 1 && probes == 1 && Success(), "Normal install");
Check(await Run(1, failed) && refreshes == 1 && probes == 1, "Usable manager after WinGet failure");
Check(log[0].Contains("0x8A150006") && log[^1].Contains("available"), "Lost WinGet error or claimed installation");
Check(!await Run(1, failed, 1) && !Success(), "Broken manager after WinGet failure");
Check(!await Run(1, probeExit: 1) && !Success(), "Installer success alone is insufficient");
Check(await Run(2, failed) && direct && refreshes == 2 && probes == 1, "Recover stale package entry");
Check(!await Run(null) && probes == 0 && !Success(), "Missing after both attempts");
Check(!await Run(0, error: new Win32Exception(193)) && !Success(), "Unstartable executable");
try
{
    await Run(0, error: new OperationCanceledException());
    throw new InvalidOperationException("Swallowed cancellation");
}
catch (OperationCanceledException) { Check(!Success(), "Claimed success on cancellation"); }

var root = Directory.CreateTempSubdirectory("RustupCheck-");
try
{
    var bin = root.CreateSubdirectory("Cargo bin").FullName;
    var other = Path.Combine(root.FullName, "rustup.exe");
    var preferred = Path.Combine(bin, "rustup.exe");
    File.WriteAllBytes(other, []);
    Check(RustupInstallation.Find(bin, $".;\"{root.FullName}\"") == other, "Quoted PATH entry");
    File.WriteAllBytes(preferred, []);
    Check(RustupInstallation.Find(bin, root.FullName) == preferred, "Cargo bin must take precedence");
}
finally { root.Delete(true); }

Check(RustupInstallation.WithOnPath(@"C:\Windows", @"C:\Cargo\bin") == @"C:\Cargo\bin;C:\Windows", "Missing Cargo bin");
Check(RustupInstallation.WithOnPath("C:\\Windows;\"c:\\cargo\\BIN\\\"", @"C:\Cargo\bin") == "C:\\Windows;\"c:\\cargo\\BIN\\\"",
    "Listed Cargo bin added again");

Console.WriteLine("Rustup installation checks passed.");
