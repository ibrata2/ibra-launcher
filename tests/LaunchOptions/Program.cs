// SPDX-License-Identifier: GPL-2.0-only
using System.Text;
using AmericasLauncher.Services;

static void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
}

// options.ini: the launch options of a larp package, named in plain words above each key (no "; Values:" line).
// Shaped like the files of Larpcity 1.2.4, Larp-AMD 4.6.1 and Gimzzy.
const string launchOptions = """
    ; What series-x.cmd and series-s.cmd start the game with: read at each launch.

    ; Frames a second the game aims for: default (the frame-rate cap set in the launcher or in the game, F10),
    ; or 30, 40, 60 to fix it here (then it wins over F10).
    frame_rate = default

    ; The upscaler (DLSS or FSR), its mode and sharpening are set in the game: a change there is kept in data\.

    ; The game's budget for streamed textures and geometry in MB: default, or a number lower than
    ; the game's own (6236 as a Series X, 3977 as a Series S), as 2000.
    stream_budget = default

    ; Mouse and keyboard as in Darner: the mouse turns the camera 1:1 (no stick emulation). on or off.
    darner_mouse = default

    ; The version of FSR frame generation: default (the newest the card offers), 3.1 or 4.0.
    fsr_fg_version = default

    ; Threads the game records its drawing on: default, or 5 to 8. default is larp's 8.
    recording_threads = default

    ; RX 6000 crash fix: default (on for RX 6000, off elsewhere), off, or shader
    ; hashes separated by commas. A change compiles all shaders again.
    heap_nonuniform = default

    ; With a pipeline list from a previous run, skip lets you play while compilation finishes.
    shader_wait = full

    ; Ray tracing: full, reduced, or off (off turns every ray-traced switch off). Reduced is cheaper.
    ray_tracing = reduced
    RAY_TRACING = off
    """;
var launch = CnfLaunchOptions.Read(launchOptions);
string Launch(string key) => string.Join(",", launch.Single(o => o.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Choices)
    + (launch.Single(o => o.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).FreeForm ? " +typed" : "");
Check(launch.Select(o => o.Key).SequenceEqual(["frame_rate", "stream_budget", "darner_mouse", "fsr_fg_version", "recording_threads", "heap_nonuniform", "shader_wait", "ray_tracing"]),
    "Every key of options.ini is an option once, in file order, case ignored");
Check(Launch("frame_rate") == "default,30,40,60", "Values named around an explanation in brackets, the last one running into the sentence");
Check(Launch("stream_budget") == "default +typed", "\"a number lower than ...\" lets the user type a value");
Check(Launch("darner_mouse") == "on,off,default", "A list in a later sentence, and the stored value kept as a choice");
Check(Launch("fsr_fg_version") == "default,3.1,4.0", "Version numbers are values, not sentence ends");
Check(Launch("recording_threads") == "default,5,6,7,8", "A range of numbers is expanded");
Check(Launch("heap_nonuniform") == "default,off +typed", "Hashes separated by commas are typed");
Check(Launch("shader_wait") == "full +typed", "No readable list: a field with the stored value");
Check(Launch("ray_tracing") == "full,reduced,off" && launch.Single(o => o.Key == "ray_tracing").Value == "off", "The last assignment wins");
Check(CnfLaunchOptions.Label("fsr_fg_version") == "FSR FG version" && CnfLaunchOptions.Label("stream_budget") == "Stream budget", "Labels from keys");
Check(launch.Single(o => o.Key == "frame_rate").Hint.StartsWith("Frames a second the game aims for", StringComparison.Ordinal), "The comment is the hint");

var optionsFile = Path.GetTempFileName();
try
{
    var original = launchOptions.ReplaceLineEndings("\r\n");
    File.WriteAllText(optionsFile, original, new UTF8Encoding(false));
    CnfIni.Save(optionsFile, "", "fsr_fg_version", "3.1", "default", StringComparison.OrdinalIgnoreCase);
    Check(CnfLaunchOptions.Read(File.ReadAllText(optionsFile)).Single(o => o.Key == "fsr_fg_version").Value == "3.1", "A launch option is saved");
    CnfIni.Save(optionsFile, "", "fsr_fg_version", "default", "3.1", StringComparison.OrdinalIgnoreCase);
    Check(File.ReadAllText(optionsFile) == original, "Setting it back restores options.ini byte for byte");
}
finally { File.Delete(optionsFile); }

Console.WriteLine("Launch options checks passed.");
