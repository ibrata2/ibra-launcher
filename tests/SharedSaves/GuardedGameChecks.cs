// SPDX-License-Identifier: GPL-2.0-only
using System.ComponentModel;
using System.Diagnostics;
using AmericasLauncher.Services;

internal static class GuardedGameChecks
{
    private const int LockUnavailable = 31;

    internal static async Task<int> MutateAsync(string root, string ready, string target, string mode)
    {
        var store = new SharedSaves(root);
        try
        {
            using var mutation = store.BeginPrivateMutation();
            mutation.VerifyTarget(target);
            if (mode == "hold")
            {
                File.WriteAllText(ready + ".held", "");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                while (!File.Exists(ready + ".release")) await Task.Delay(100, timeout.Token);
            }
            else
            {
                // Model the selected-target Install sequence using the production lease.
                var backup = target + ".test-initial";
                mutation.VerifyTarget(backup);
                SaveBackupStore.CopySnapshot(target, backup);
                mutation.Replace(ready, target, ".replaced");
            }
            return 0;
        }
        catch (IOException ex) when (ex.Message.StartsWith("Shared saves are in use.", StringComparison.Ordinal))
        {
            return LockUnavailable;
        }
    }

    internal static async Task RunAsync(SharedSaves store, SharedSaves second, SharedSaves.Runner runner,
        SharedSaves.Runner peer, string fixture)
    {
        Directory.CreateDirectory(fixture);
        var started = Path.Combine(fixture, "started");
        var finish = Path.Combine(fixture, "finish");
        File.WriteAllText(Path.Combine(fixture, "writer.ps1"), """
            Set-Content -LiteralPath started -Value "$env:AL_TEST_WRITER|$($args[0])"
            while (-not (Test-Path -LiteralPath finish)) { Start-Sleep -Milliseconds 100 }
            """);
        File.WriteAllText(Path.Combine(fixture, "wrapper.cmd"), """
            @echo off
            start "" /b "%AL_TEST_SHELL%" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File writer.ps1 "two words"
            """);
        var staged = Path.Combine(fixture, "replacement");
        SaveBackupStore.CopySnapshot(runner.Folder, staged);
        File.WriteAllText(Path.Combine(staged, "mutation-marker"), "new");
        var original = SaveScanner.ContentHash(runner.Folder);
        var replacement = SaveScanner.ContentHash(staged);
        var sharingRoot = Path.GetDirectoryName(store.Folder)!;
        Process SpawnMutation(string mode)
        {
            var program = Environment.ProcessPath!;
            var start = new ProcessStartInfo(program) { WorkingDirectory = fixture, UseShellExecute = false, CreateNoWindow = true };
            if (Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(typeof(GuardedGameChecks).Assembly.Location);
            foreach (var arg in new[] { "--private-mutation", sharingRoot, staged, runner.Folder, mode })
                start.ArgumentList.Add(arg);
            return Process.Start(start) ?? throw new InvalidOperationException("Could not start the mutation check.");
        }

        async Task<int> MutationExitAsync(string mode, CancellationToken token)
        {
            using var process = SpawnMutation(mode);
            try { await process.WaitForExitAsync(token); return process.ExitCode; }
            finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        }

        ProcessStartInfo StartInfo(string file) => new(file, "/d /c wrapper.cmd")
        {
            WorkingDirectory = fixture,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            Environment =
            {
                ["AL_TEST_SHELL"] = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                ["AL_TEST_WRITER"] = "synthetic"
            }
        };

        static void MustBeLocked(Action operation)
        {
            try { operation(); }
            catch (IOException ex) when (ex.Message.StartsWith("Shared saves are in use.", StringComparison.Ordinal)) { return; }
            throw new Exception("A second Shared Saves instance was not blocked by the guarded writer lock.");
        }

        async Task PlayAsync(bool stop)
        {
            File.Delete(started);
            File.Delete(finish);
            using var lease = store.BeginVerifiedPlay(runner.Id, runner.Name, runner.Folder);
            using var job = new GuardedGameJob();
            using var wrapper = job.Start(StartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var wait = job.WaitForExitAsync();
            try
            {
                await wrapper.WaitForExitAsync(timeout.Token);
                while (!File.Exists(started)) await Task.Delay(100, timeout.Token);
                if (job.CanRelease || wait.IsCompleted)
                    throw new Exception("The wrapper exited before its synthetic writer, but the job was marked finished.");
                // These operations would change state if the lease were released here.
                if (stop) MustBeLocked(() => second.Move(store.Folder, fixture, [runner, peer]));
                else
                {
                    MustBeLocked(() => second.Enable([runner, peer], null));
                    if (await MutationExitAsync("replace", timeout.Token) != LockUnavailable
                        || SaveScanner.ContentHash(runner.Folder) != original
                        || Directory.Exists(runner.Folder + ".test-initial") || !Directory.Exists(staged))
                        throw new Exception("A separate process changed the private saves or created a backup while the writer was alive.");
                }
                if (File.ReadAllText(started).Trim() != "synthetic|two words")
                    throw new Exception("Guarded startup changed the effective environment, working directory or arguments.");
                if (stop) job.Stop();
                else File.WriteAllText(finish, "");
                await wait.WaitAsync(timeout.Token);
                if (!job.CanRelease) throw new Exception("Confirmed job exit did not allow lease release.");
            }
            finally
            {
                if (!job.CanRelease) job.Stop();
                await wait.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        using (store.BeginVerifiedPlay(runner.Id, runner.Name, runner.Folder))
        using (var failed = new GuardedGameJob())
        {
            try
            {
                using var unexpected = failed.Start(StartInfo(Path.Combine(fixture, "missing-shell.exe")));
                throw new Exception("A missing executable started.");
            }
            catch (Win32Exception) when (failed.CanRelease) { }
        }
        await PlayAsync(stop: false);

        using var mutationTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using (var holder = SpawnMutation("hold"))
        {
            try
            {
                while (!File.Exists(staged + ".held")) await Task.Delay(100, mutationTimeout.Token);
                MustBeLocked(() => { using var writer = store.BeginVerifiedPlay(runner.Id, runner.Name, runner.Folder); });
                MustBeLocked(() => { using var mutation = store.BeginPrivateMutation(); });
                File.WriteAllText(staged + ".release", "");
                await holder.WaitForExitAsync(mutationTimeout.Token);
                if (holder.ExitCode != 0) throw new Exception("The competing mutation did not release its lease.");
            }
            finally { if (!holder.HasExited) holder.Kill(entireProcessTree: true); }
        }

        try
        {
            using var mutation = store.BeginPrivateMutation();
            mutation.Replace(Path.Combine(fixture, "missing-stage"), runner.Folder, ".replaced");
            throw new Exception("A missing staged save was accepted.");
        }
        catch (DirectoryNotFoundException) { }
        if (SaveScanner.ContentHash(runner.Folder) != original)
            throw new Exception("Failed replacement changed the original saves.");
        if (await MutationExitAsync("replace", mutationTimeout.Token) != 0
            || SaveScanner.ContentHash(runner.Folder) != replacement
            || SaveScanner.ContentHash(runner.Folder + ".test-initial") != original
            || SaveScanner.ContentHash(runner.Folder + ".replaced") != original)
            throw new Exception("Replacement after writer exit did not preserve both recovery copies.");
        Console.WriteLine("Passed cross-process writer/mutation exclusion, failed replacement, and post-exit replacement");

        second.Enable([runner, peer], null);
        await PlayAsync(stop: true);
        second.Move(store.Folder, fixture, [runner, peer]);
        second.Move(second.DataFolder(second.Read()), null, [runner, peer]);
        second.Disable();
        Console.WriteLine("Passed guarded failed start, wrapper exit, normal writer exit, Stop and cross-instance locking");
    }
}
