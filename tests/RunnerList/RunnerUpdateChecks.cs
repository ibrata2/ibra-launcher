// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Models;
using AmericasLauncher.Services;

internal static class RunnerUpdateChecks
{
    public static async Task RunAsync()
    {
        await CheckCustomRepositoryChangeAsync();
        await CheckOverlappingRequestsAsync();
        await CheckReleaseRetryAsync();
        await CheckInstallationChangesAsync();
        CheckBogdyVersions();
        CheckLarpAmdVersions();
    }

    private static void CheckLarpAmdVersions()
    {
        var release = new CnfRelease("amd-4.7.4", "amd.zip", null);
        if (release.CompareWith("amd-4.7.5") != UpdateStatus.UpToDate ||
            release.CompareWith("v2026.12.06-amd-4.7.4") != UpdateStatus.UpToDate ||
            release.CompareWith("amd-4.7.3") != UpdateStatus.UpdateAvailable)
            throw new Exception("Larp-AMD update badges must compare the build version, including date-prefixed tags.");
    }

    private static async Task CheckCustomRepositoryChangeAsync()
    {
        var slot = new RunnerProfile { Id = RunnerIds.Custom, GitUrl = "https://github.com/example/first" };
        var first = new TaskCompletionSource<IReadOnlyList<GitHubReleases.Release>>();
        var second = new TaskCompletionSource<IReadOnlyList<GitHubReleases.Release>>();
        var requests = new Queue<Task<IReadOnlyList<GitHubReleases.Release>>>([first.Task, second.Task]);
        var cache = new CustomReleaseCache(_ => requests.Dequeue());
        var old = cache.ReadAsync(slot);
        var picker = cache.ReadAsync(slot, force: true);
        slot.GitUrl = "https://github.com/example/second";
        var current = cache.ReadAsync(slot);
        second.SetResult([new("new", false, null)]);
        first.SetResult([new("old", false, null)]);
        if (await old != null || await picker != null || (await current)?.Single().Tag != "new"
            || cache.Cached(slot).Single().Tag != "new")
            throw new Exception("The old repository populated the release picker for a reused slot.");

        var retry = new TaskCompletionSource<IReadOnlyList<GitHubReleases.Release>>();
        requests.Enqueue(retry.Task);
        var pending = cache.ReadAsync(slot, force: true);
        cache.Invalidate(slot.Id);
        retry.SetException(new HttpRequestException("offline"));
        if (await pending != null || cache.Cached(slot).Count != 0)
            throw new Exception("Clearing a slot must invalidate pending requests even if the same URL is added again.");

        requests.Enqueue(Task.FromResult<IReadOnlyList<GitHubReleases.Release>>([new("retry", false, null)]));
        if ((await cache.ReadAsync(slot))?.Single().Tag != "retry" || (await cache.ReadAsync(slot))?.Single().Tag != "retry")
            throw new Exception("The replacement slot did not cache its own releases.");
    }

    private static async Task CheckReleaseRetryAsync()
    {
        const CnfRunner runner = CnfRunner.Original;
        var successful = new CnfRelease("v2", "v2.zip", null);
        var responses = new Queue<Task<CnfRelease>>();
        responses.Enqueue(Task.FromResult(successful));
        responses.Enqueue(Task.FromException<CnfRelease>(new HttpRequestException("offline")));
        responses.Enqueue(Task.FromResult(new CnfRelease("v3", "v3.zip", null)));
        var checks = new CnfReleaseChecks(_ => new CnfInstallation("original", "", "v1", true),
            (_, _) => responses.Dequeue());

        await checks.CheckAsync(runner);
        try
        {
            await checks.CheckAsync(runner);
            throw new Exception("A current network error must reach the caller.");
        }
        catch (HttpRequestException) { }

        if (checks.Latest(runner)?.CompareWith("v1") != UpdateStatus.UpdateAvailable ||
            checks.IsChecking(runner) || (await checks.ForInstallAsync(runner))?.Url != "v3.zip")
            throw new Exception("A failed retry must preserve the badge but refresh the URL before installation.");
    }

    private static async Task CheckOverlappingRequestsAsync()
    {
        var installation = new CnfInstallation("original", "", "v1", true);
        var slow = new TaskCompletionSource<CnfRelease>();
        var requests = 0;
        var newest = new CnfRelease("v3", "v3.zip", null);
        var checks = new CnfReleaseChecks(_ => installation, (_, _) =>
            ++requests == 1 ? slow.Task : Task.FromResult(newest));

        // The row starts a check. A second check from the panel finishes first.
        var row = checks.CheckAsync(CnfRunner.Original);
        if (!checks.IsChecking(CnfRunner.Original) || checks.IsChecking(CnfRunner.Gimzzy))
            throw new Exception("A CNF check must belong to one runner.");
        await checks.CheckAsync(CnfRunner.Original);
        slow.SetResult(new CnfRelease("v2", "v2.zip", null));
        if (await row != null || checks.IsChecking(CnfRunner.Original) ||
            checks.Latest(CnfRunner.Original) != newest || checks.Latest(CnfRunner.Gimzzy) != null ||
            await checks.ForInstallAsync(CnfRunner.Original) != newest || requests != 2)
            throw new Exception("A stale row check changed the stable release or its download URL.");
    }

    private static async Task CheckInstallationChangesAsync()
    {
        const CnfRunner runner = CnfRunner.Community;
        var original = new CnfInstallation("larp", "Windows-Nvidia", "v1", true);
        var current = original;
        var pending = new TaskCompletionSource<CnfRelease>();
        var checks = new CnfReleaseChecks(_ => current, (_, _) => pending.Task);
        var release = new CnfRelease("v2", "FULL.zip", "UPDATE.zip");

        foreach (var changed in new[]
        {
            original with { Folder = "moved" }, original with { Platform = "Windows-AMD" },
            original with { Tag = "v2" }, original with { Installed = false }
        })
        {
            current = original;
            pending = new();
            var check = checks.CheckAsync(runner);
            current = changed;
            pending.SetResult(release);
            if (await check != null || checks.Latest(runner) != null)
                throw new Exception("Accepted a release for a replaced installation or GPU.");
        }

        current = original;
        pending = new();
        var old = checks.CheckAsync(runner);
        checks.Invalidate(runner);
        pending.SetException(new HttpRequestException("offline"));
        if (await old != null) throw new Exception("An invalidated check still reported a result.");
        pending = new();
        pending.SetResult(release);
        await checks.CheckAsync(runner);
        current = original with { Platform = "Windows-AMD" };
        if (checks.Latest(runner) != null) throw new Exception("Reused an incompatible UPDATE archive.");
    }

    private static void CheckBogdyVersions()
    {
        var update = new RunnerService.BogdyUpdate(true, "v1", "v2");
        if (update.Status != UpdateStatus.UpdateAvailable ||
            (update with { InstalledTag = "V2" }).Status != UpdateStatus.UpToDate ||
            (update with { Installed = false, InstalledTag = "v2" }).Status != UpdateStatus.NotInstalled ||
            (update with { InstalledTag = null }).Status != UpdateStatus.NotChecked ||
            (update with { InstalledTag = null, LatestTag = null }).Status != UpdateStatus.Unknown)
            throw new Exception("Bogdy must compare the installed package with the newest release and require its executable.");
    }
}
