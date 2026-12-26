// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using AmericasLauncher.Models;

namespace AmericasLauncher.Services;

public sealed class LaunchService
{
    // Vodka takes 16:10 sizes directly. Its native ultrawide mode instead reads the monitor's dimensions.
    internal static void ApplyVodkaResolution(Dictionary<string, string?> env, string resolution, string prefix = "LARP_")
    {
        if (resolution == "default" || env.ContainsKey(prefix + "RESOLUTION")) return;
        if (resolution == "ultrawide") env.TryAdd(prefix + "ULTRAWIDE", "1");
        else env[prefix + "RESOLUTION"] = resolution;
    }

    // Vodka's runtime downloads go beside the executable, including for a local build
    // or an unpacked release without a marker. Presets can use either path spelling.
    // User launch options are merged afterwards and keep their own {sourceDir} semantics.
    internal static string? ResolvePresetValue(RunnerProfile profile, string value, string runDir, string workDir)
    {
        if (!value.StartsWith("{sourceDir}", StringComparison.OrdinalIgnoreCase)) return value;
        var vodka = profile.Definition.Id is RunnerIds.Vodka or RunnerIds.IbraVodka;
        if (!vodka && RunnerService.LinkedExe(profile) == null) return value;

        var path = value.Replace(@"{sourceDir}\target\release", workDir, StringComparison.OrdinalIgnoreCase)
                        .Replace("{sourceDir}", vodka ? workDir : runDir, StringComparison.OrdinalIgnoreCase);
        return File.Exists(path) || Directory.Exists(path) ? path : null;
    }

    /// <summary>
    /// Starts the game with the runner's recommended settings for <paramref name="gpu"/> ("amd" or "nvidia"), under the
    /// user's own launch options (which win over the recommended ones).
    /// <paramref name="onExited"/> is called (possibly from a background thread) when the game process exits.
    /// </summary>
    internal async Task<Process> Launch(
        RunnerProfile profile, string gameFolder, string gameExe, Action<string> log,
        Action? onExited = null, CancellationToken ct = default,
        RunnerLaunchOptions? options = null, string consoleMode = "x", string gpu = "amd", bool useRecommended = true,
        string resolution = "default", Action<RunProblem>? onProblem = null, GuardedGameJob? guarded = null)
    {
        // A Custom Runner that runs its installed release does not use its source folder.
        if (!RunnerService.UsesRelease(profile) && await RunnerService.CustomSourceProblemAsync(profile, ct) is { } problem)
            throw new InvalidOperationException(problem);
        var exe = RunnerService.ExePath(profile);
        if (!File.Exists(exe)) throw new FileNotFoundException($"{profile.DisplayName} is not installed yet.", exe);
        if (!Directory.Exists(gameFolder)) throw new DirectoryNotFoundException("Game folder not found: " + gameFolder);
        if (!File.Exists(gameExe)) throw new FileNotFoundException("Game exe not found.", gameExe);

        var workDir = Path.GetDirectoryName(exe)!;

        // Windows 10: the runner needs the D3D12 Agility SDK (AgilityService).
        if (AgilityService.Needed)
        {
            if (AgilityService.HasExports(exe))
                await AgilityService.EnsureRuntimeAsync(exe, log, ct);
            else
                log("WARNING: Windows 10 and this runner was built without the D3D12 Agility SDK: it will likely fail " +
                    "with \"the device supports SM 0x65 only\". Press Install / Update (or Build) to build it again.");
        }

        // The runner's recommended settings for the chosen graphics card, with the user's own launch options on top.
        // Disabled when GPU is "off" or for Darner (manages its own settings).
        var applyRecommended = useRecommended && gpu != "off" && profile.Definition.Id != RunnerIds.Darner;
        var preset = applyRecommended ? profile.PresetFor(gpu) : null;
        var runDir = RunnerService.RunDir(profile);
        var userOptions = options;
        var merged = new RunnerLaunchOptions();
        if (preset != null)
        {
            foreach (var setting in preset.Env)
            {
                if (ResolvePresetValue(profile, setting.Value, runDir, workDir) is { } value)
                    merged.Env[setting.Name] = value;
            }
            merged.ExtraArgs = preset.Args ?? "";
        }
        if (options != null)
        {
            foreach (var (name, value) in options.Env) merged.Env[name] = value;
            if (!string.IsNullOrWhiteSpace(options.ExtraArgs))
                merged.ExtraArgs = (merged.ExtraArgs + " " + options.ExtraArgs).Trim();
        }
        options = merged;

        var env = LaunchOptionsService.ResolveEnv(options, runDir, gameFolder, gameExe, log);
        var prefix = profile.Definition.EnvironmentPrefix;
        if (prefix != null)
        {
            ApplyVodkaResolution(env, resolution, prefix);
            // A rebuild can replace everything beside the executable. Point the runner at the
            // same persistent cache, data and mods folders that the launcher manages. Vodka and
            // Vodka-RDNA read LARP_* variables, Project-Kovak reads KOVAK_*. TryAdd preserves
            // any paths already supplied by a preset or the player's launch options.
            if (RunnerService.SeparateDataRoot(profile) is { } root)
            {
                // The same engine compiles the same shaders: IBRA Vodka reuses Vodka's cache instead of building a second one.
                var cacheRoot = profile.Definition.Id == RunnerIds.IbraVodka ? RunnerService.VodkaRootDirectory : root;
                env.TryAdd(prefix + "CACHE_DIR", Path.Combine(cacheRoot, "cache"));
                if (!env.ContainsKey(prefix + "DATA_DIR"))
                    env[prefix + "DATA_DIR"] = RunnerService.VodkaDataRootFor(profile);
            }
            if (RunnerService.SeparateModsFolder(profile) is { } mods)
                env.TryAdd(prefix + "MODS_DIR", mods);
            if (profile.Definition.LaunchOptions == LaunchOptionFormat.Larp)
            {
                env.TryAdd("LARP_DSTORAGE_CACHE_GB", "256");
                env.TryAdd("LARP_LAZY_PIPELINES", "0");
                UseLocalVodkaShaders(workDir, env, log);
            }
        }
        if ((Paths.IsPortable || !string.IsNullOrWhiteSpace(RunnerService.CustomCacheRoot)) && !env.ContainsKey("VICTORY_CACHE_DIR"))
            env["VICTORY_CACHE_DIR"] = RunnerService.PipelineCacheDir;
        if (preset != null)
            log($"Recommended settings: {(gpu == "nvidia" ? "Nvidia" : gpu == "amd" ? "AMD" : "any card")} ({preset.Env.Count} variable(s)" +
                (string.IsNullOrWhiteSpace(preset.Args) ? "" : $", arguments: {preset.Args}") + ")");
        else if (!useRecommended)
            log("Recommended settings are turned off (Settings).");
        if (userOptions is { IsEmpty: false })
            log($"Your launch options: {userOptions.Env.Count} environment variable(s)" +
                (string.IsNullOrWhiteSpace(userOptions.ExtraArgs) ? "" : $", extra arguments: {userOptions.ExtraArgs.Trim()}"));

        // Start the game itself.
        // The game's output goes straight into a log file (cmd redirects it), NOT through a pipe owned by the launcher.
        // With a pipe, a slow reader (the launcher's UI) fills the small pipe buffer and the game's logging threads
        // block inside victory.exe. A file never blocks the game, and the game also survives the launcher closing.
        ct.ThrowIfCancellationRequested();
        var args = FormatArgs(LaunchOptionsService.ComposeArgs(profile.LaunchArgs, options), gameFolder, gameExe);
        var envConsole = (profile.UsesConsoleEnv && consoleMode != "off")
            ? (consoleMode == "s" ? "lockhart" : "anaconda")
            : null;
        if (profile.SupportsConsole && !profile.UsesConsoleEnv && consoleMode != "off")
            args += consoleMode == "s" ? " --console series-s" : " --console series-x";
        if (profile.SupportsConsole)
            log($"Console: {(consoleMode == "off" ? "OFF" : consoleMode == "s" ? "Xbox Series S" : "Xbox Series X")}");
        // Vodka reads its own options before "--"; everything after it goes to the game. -skipToIIS is a game argument,
        // so it must come after "--" (before it, the parser reads "-skipToIIS" as short flags and fails on "-s").
        if (profile.Definition.LaunchOptions != LaunchOptionFormat.Default && Regex.IsMatch(args, @"(^|\s)-skipToIIS(?=\s|$)"))
        {
            args = Regex.Replace(args, @"(^|\s)-skipToIIS(?=\s|$)", " ").Trim() + " -- -skipToIIS";
            // Project-Kovak takes the skip only as a game argument after "--" (its CLI has no environment switch).
            if (profile.Definition.LaunchOptions == LaunchOptionFormat.Larp) env["LARP_SKIP_INTRO"] = "1";
        }
        log($"> {args}");

        Directory.CreateDirectory(Path.GetDirectoryName(GameLogPath)!);
        try { File.WriteAllText(GameLogPath, ""); } catch { /* the old log is still locked: append to it */ }

        var psi = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
            Arguments = CmdArguments(args),
            WorkingDirectory = workDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true   // the Launch log's input box writes to the game
        };
        LaunchOptionsService.Apply(psi.Environment, env);
        psi.Environment["AL_EXE"] = exe;
        psi.Environment["AL_ARGS"] = args;
        psi.Environment["AL_LOG"] = GameLogPath;
        if (envConsole != null) psi.Environment["XCL_DEVICE_TYPE"] = envConsole;

        if (guarded != null) ct.ThrowIfCancellationRequested();
        var process = guarded?.Start(psi) ?? StartProcess(psi);

        // A runner can exit before its first log read. Drain its last error before reporting the exit.
        var diagnosis = new RunDiagnosis(gameExe);
        _ = Task.Run(() => FollowGameAsync(process, diagnosis, log, onExited, onProblem, ct, guarded));
        return process;
    }

    // Windows removes a variable that is set to an empty text. cmd then passes the literal %AL_ARGS% to the runner,
    // which rejects it as an unknown command. A runner without arguments must not mention the variable at all.
    internal static string CmdArguments(string args) =>
        string.IsNullOrWhiteSpace(args)
            ? "/d /c \"\"%AL_EXE%\" >>\"%AL_LOG%\" 2>&1\""
            : "/d /c \"\"%AL_EXE%\" %AL_ARGS% >>\"%AL_LOG%\" 2>&1\"";

    private static Process StartProcess(ProcessStartInfo psi)
    {
        var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start()) throw new InvalidOperationException("Failed to start the process.");
            return process;
        }
        catch
        {
            process.Dispose();
            throw;
        }
    }

    public static string GameLogPath => Path.Combine(Paths.Root, "logs", "game.log");

    private static async Task FollowGameAsync(Process process, RunDiagnosis diagnosis, Action<string> log,
        Action? onExited, Action<RunProblem>? onProblem, CancellationToken stopped, GuardedGameJob? guarded)
    {
        using var stop = new CancellationTokenSource();
        var tail = TailAsync(GameLogPath, line =>
        {
            log(line);
            diagnosis.Watch(line);
        }, stop.Token);
        if (guarded != null) await guarded.WaitForExitAsync();
        try
        {
            await process.WaitForExitAsync();
            stop.Cancel();
            try { await tail.WaitAsync(TimeSpan.FromSeconds(2)); }
            catch (TimeoutException) { /* a busy log reader must not keep the launcher locked */ }
            log($"Process exited with code {process.ExitCode}.");
            // A game the player stopped is not a failure.
            if (!stopped.IsCancellationRequested && diagnosis.Finish(process.ExitCode) is { } problem)
                onProblem?.Invoke(problem);
        }
        catch { /* the launcher or process was closed */ }
        finally
        {
            stop.Cancel();
            try { onExited?.Invoke(); }
            catch { /* the window is closing */ }
        }
    }

    /// <summary>Follows the game's log file and passes new lines to <paramref name="log"/>. Drains what is left when cancelled.</summary>
    private static async Task TailAsync(string path, Action<string> log, CancellationToken stop)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs);
            while (true)
            {
                var line = await reader.ReadLineAsync();
                if (line != null) { log(line); continue; }
                if (stop.IsCancellationRequested) break;
                try { await Task.Delay(250, stop); } catch (OperationCanceledException) { }
            }
        }
        catch { /* the log is only a convenience; never affect the game */ }
    }

    // A manual Cargo build can leave the replacement shaders in target\shader-replace. Vodka looks
    // beside the exe and two levels above it, so a target\release build misses that folder (#693).
    private static void UseLocalVodkaShaders(string workDir, IDictionary<string, string?> env, Action<string> log)
    {
        const string key = "LARP_SHADER_REPLACE";
        if (env.ContainsKey(key) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key))) return;
        var target = Directory.GetParent(workDir);
        if (target?.Parent == null || !target.Name.Equals("target", StringComparison.OrdinalIgnoreCase)) return;
        const string name = "shader-replace";
        var fallback = Path.Combine(target.FullName, name);
        if (Directory.Exists(Path.Combine(workDir, name)) || Directory.Exists(Path.Combine(target.Parent.FullName, name))
            || !Directory.Exists(fallback)) return;
        try
        {
            if (!Directory.EnumerateFiles(fallback, "*.dxil").Any()) return;
            env[key] = fallback;
            log("Using replacement shaders from " + fallback);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log("Could not check replacement shaders: " + ex.Message);
        }
    }

    private static string FormatArgs(string template, string gameFolder, string gameExe) =>
        template
            .Replace("{gameFolder}", gameFolder.TrimEnd('\\', '/'))
            .Replace("{gameExe}", gameExe);
}
