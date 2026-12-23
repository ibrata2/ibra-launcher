// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.Text;
using AmericasLauncher.Services;

static void Check(bool valid, string name)
{
    if (!valid) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
}

var temp = Directory.CreateTempSubdirectory("launcher-msvc-");
try
{
    string Write(string path, string contents = "")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents, new UTF8Encoding(false));
        return path;
    }

    var studio = Path.Combine(temp.FullName, "Visual Studio (2026) テスト");
    var tools = Path.Combine(studio, @"VC\Tools\MSVC\14.51.36231");
    var kits = Path.Combine(temp.FullName, "Windows Kits");
    var script = Path.Combine(temp.FullName, "setup.cmd");
    var batch = Path.Combine(temp.FullName, "run.cmd");
    var marker = Path.Combine(temp.FullName, "called");
    var env = Path.Combine(temp.FullName, "captured.txt");
    const string version = "10.0.22621.0";
    foreach (var file in new[] { @"bin\Hostx64\x64\link.exe", @"bin\Hostx64\x64\cl.exe", @"lib\x64\msvcrt.lib", @"include\vcruntime.h" })
        Write(Path.Combine(tools, file));
    foreach (var v in new[] { version, "10.0.9999.0", "10.0.27000.0" })
    {
        Write(Path.Combine(kits, "Lib", v, @"um\x64\kernel32.lib"));
        if (v == "10.0.27000.0") continue;
        Write(Path.Combine(kits, "Lib", v, @"ucrt\x64\ucrt.lib"));
        foreach (var file in new[] { @"ucrt\stdio.h", @"um\Windows.h", @"shared\sdkddkver.h" })
            Write(Path.Combine(kits, "Include", v, file));
    }
    var fallback = MsvcEnvironment.Find(kits, [studio]);
    Check(fallback != null && fallback.Lib.Contains(version) && fallback.Include.Contains(version),
        "newest complete SDK by numeric version");
    Check(MsvcEnvironment.Find(kits, [], tools) == fallback, "chosen compiler stays paired with its libraries");
    Check(MsvcEnvironment.Find(kits, [studio], Path.Combine(temp.FullName, "absent")) == null,
        "missing selected toolset cannot silently switch");
    Check(MsvcEnvironment.Find(kits, []) == null, "missing compiler");

    int Run(string? setup, MsvcEnvironment? manual, bool required = true)
    {
        File.Delete(marker);
        File.Delete(env);
        if (setup != null) Write(script, "@echo off\r\n" + setup + "\r\n");
        var lines = new List<string> { "@echo off", "chcp 65001 >NUL" };
        MsvcEnvironment.AppendSetup(lines, setup == null ? null : script, manual, required);
        lines.Add("ver >NUL");
        lines.Add("(set LIB&set INCLUDE&set PATH) > captured.txt");
        lines.Add("echo yes > called");
        lines.Add("exit /b 0");
        Write(batch, string.Join("\r\n", lines) + "\r\n");
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c \"\"{batch}\"\"")
        {
            WorkingDirectory = temp.FullName, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.Environment.Remove("LIB");
        info.Environment.Remove("INCLUDE");
        using var cmd = Process.Start(info)!;
        if (!cmd.WaitForExit(15000))
        {
            cmd.Kill(entireProcessTree: true);
            throw new TimeoutException("Build setup did not finish.");
        }
        if (cmd.ExitCode != 0 && manual != null)
            throw new InvalidOperationException($"Setup failed ({cmd.ExitCode}): {cmd.StandardError.ReadToEnd()}");
        return cmd.ExitCode;
    }

    foreach (var setup in new string?[] { null, "exit /b 1", "set LIB=absent\r\nset INCLUDE=absent" })
    {
        Check(Run(setup, fallback) == 0 && File.Exists(marker), "command started");
        var result = File.ReadAllText(env);
        if (!result.Contains(fallback!.Lib))
            throw new Exception($"Wrong libraries: {result.Split('\n')[0]}");
        Check(result.Contains(fallback.Include) && result.Contains(fallback.Bin),
            "use verified compiler and SDK for " + (setup == null ? "no script" : setup.Split('\r')[0]));
    }
    var good = Path.Combine(temp.FullName, "working");
    foreach (var name in new[] { "msvcrt.lib", "kernel32.lib", "ucrt.lib", "vcruntime.h", "Windows.h", "stdio.h" })
        Write(Path.Combine(good, name));
    Check(Run($"set \"LIB={good}\"\r\nset \"INCLUDE={good}\"", fallback) == 0 &&
        File.ReadAllText(env).Contains("LIB=" + good) && !File.ReadAllText(env).Contains(tools), "keep working vcvars");
    Check(Run("exit /b 1", null) != 0 && !File.Exists(marker), "stop before building without headers and libraries");
    Check(Run(null, null, required: false) == 0 && File.Exists(marker), "other build commands do not require C++");
}
finally { temp.Delete(recursive: true); }
