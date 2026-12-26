// SPDX-License-Identifier: GPL-2.0-only
namespace AmericasLauncher.Models;

// A save source identifies a folder in Auto Save and Shared Saves. Most runners
// own their folder, so the source uses the runner ID. Sandbar writes to the
// common VIctory folder, while Bogdy has its own data directory. IBRA Darner continues
// the saves of Darner.
internal static class SaveSourceIds
{
    public const string VictoryBased = "victory";

    public static string ForRunner(string runnerId) => runnerId switch
    {
        RunnerIds.Sandbar => VictoryBased,
        RunnerIds.IbraDarner => RunnerIds.Darner,
        _ => runnerId
    };
}
