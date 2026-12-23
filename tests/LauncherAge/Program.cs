// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

void Check(string? current, string? latest, bool expected)
{
    if (LauncherAge.IsVeryOld(current, latest) != expected)
        throw new Exception($"{current} -> {latest}: expected {expected}");
}

Check("3.0.0", "v3.3.0", true);     // the reported case
Check("2.9.1", "v3.3.0", true);     // a major version behind
Check("3.1.0", "v3.3.0", true);
Check("3.2.2", "v3.3.0", false);    // one release behind
Check("3.3.0", "v3.3.4", false);    // patches behind
Check("3.3.0", "v3.3.0", false);
Check("3.4.0", "v3.3.0", false);    // newer than the release (a development build)
Check("3.0.0", null, false);
Check("3.0.0", "nightly", false);
Console.WriteLine("LauncherAge: all checks passed");
