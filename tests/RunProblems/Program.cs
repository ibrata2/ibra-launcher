// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("launcher-problems-");
try
{
    var exe = Path.Combine(root.FullName, "game_scarlett_master.exe");
    File.WriteAllText(exe, "inert");

    RunProblem? Run(int code, params string[] lines)
    {
        var diagnosis = new RunDiagnosis(exe);
        foreach (var line in lines) diagnosis.Watch(line);
        return diagnosis.Finish(code);
    }

    void Expect(RunProblem? problem, string title)
    {
        if (problem?.Title.Contains(title, StringComparison.Ordinal) != true)
            throw new Exception($"Expected '{title}', got '{problem?.Title ?? "nothing"}'");
    }

    // Vodka with a file it does not know (skuza-oss/vodka#639).
    Expect(Run(1, "build unknown (f023)", "Error: no table of the pieces' functions for this build (pieces): streamed buffers cannot be bound"),
        "does not recognise this game file");

    // The game's own assertion, after its crash reporter has uploaded.
    Expect(Run(-2147483645, "INFO title: BacktraceBreakpad: Payload size: 17781196"), "0x80000003");

    Directory.CreateDirectory(Path.Combine(root.FullName, "data"));
    Expect(Run(-2147483645), "game file is missing");
    Directory.CreateDirectory(Path.Combine(root.FullName, "data", "ttdb", "graphics"));
    File.WriteAllText(Path.Combine(root.FullName, "data", "ttdb", "graphics", "ttdb_graphics.ttpf"), "inert");
    Expect(Run(-2147483645), "0x80000003");

    Expect(Run(-2005270523), "driver reset");
    Expect(Run(-2005270522), "driver reset");
    Expect(Run(-2005270521), "driver reset");
    Expect(Run(1, "host GPU device removed 0x887A0005", "memory allocation of 4096 bytes failed"), "driver reset");
    Expect(Run(1, "host GPU device reset 0x887A0007"), "driver reset");
    Expect(Run(1, "memory allocation of 4096 bytes failed"), "ran out of memory");
    Expect(Run(-1073741819), "access violation");
    Expect(Run(-1073741819, "fault in amdxc64.dll"), "AMD graphics driver");
    Expect(Run(-1073741795), "processor");
    Expect(Run(-1073741515), "Windows file");

    // A clean exit says nothing, whatever the log held; neither does a failure nobody has named.
    if (Run(0, "0x887A0005") != null || Run(1) != null || Run(-1, "plain output") != null)
        throw new Exception("A normal or unknown end must not be explained.");

    var runner = Path.Combine(root.FullName, "vodka.exe");
    File.WriteAllText(runner, "inert");
    if (GamePaths.Problem(root.FullName, runner) != GamePaths.RunnerAsGame || GamePaths.Problem(root.FullName, exe) != null)
        throw new Exception("A runner must not be accepted as the game.");

    Console.WriteLine("Run problem checks passed.");
}
finally
{
    root.Delete(recursive: true);
}
