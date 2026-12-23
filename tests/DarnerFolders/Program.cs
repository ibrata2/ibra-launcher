// SPDX-License-Identifier: GPL-2.0-only
using AmericasLauncher.Services;

var root = Directory.CreateTempSubdirectory("darner-folders-").FullName;
try
{
    var original = Path.Combine(root, "darner");
    var other = Path.Combine(root, "two = 二");
    var game = Path.Combine(root, "Darner");
    var file = Path.Combine(original, "folders.txt");
    var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    void Check(string? expected, string? workingDirectory = null)
    {
        var folders = DarnerFolders.Read(original, workingDirectory ?? game, k => env.GetValueOrDefault(k));
        if (folders.Data != expected) throw new Exception($"Expected '{expected}', got '{folders.Data}'");
    }

    Check(Path.Combine(original, "data"));
    env["VICTORY_HOME"] = other;
    Check(Path.Combine(other, "data"));
    env["VICTORY_DATA_DIR"] = original;
    Check(original);
    Directory.CreateDirectory(original);
    File.WriteAllText(file, $"# DARNER_HOME={original}\nDARNER_HOME=unused\n DARNER_HOME = {other} \n");
    Check(Path.Combine(other, "data"));
    env["DARNER_HOME"] = game;
    Check(Path.Combine(game, "data"));
    env["DARNER_HOME_PICKED"] = "1";
    Check(Path.Combine(other, "data"));
    env["DARNER_DATA_DIR"] = $" \"{game}\" ";
    Check(game);
    env["DARNER_DATA_DIR_PICKED"] = "1";
    Check(Path.Combine(other, "data"));
    env.Clear();

    var move = $"DARNER_HOME={other}\nMOVE_HOME_FROM={original}\n";
    File.WriteAllText(file, move);
    Check(null);
    env["DARNER_DATA_DIR"] = "player";
    Check(Path.Combine(game, "player"));
    Check(null, "");
    env.Clear();
    env["DARNER_HOME"] = original;
    Check(Path.Combine(original, "data"));
    env.Clear();
    if (File.ReadAllText(file) != move || Directory.Exists(other)) throw new Exception("A lookup performed a move.");
    File.WriteAllText(file, $"DARNER_HOME={other}\nMOVE_HOME_FROM={other}{Path.DirectorySeparatorChar}\n");
    Check(Path.Combine(other, "data"));
    File.WriteAllText(file, "DARNER_HOME=\n");
    Check(Path.Combine(original, "data"));
    using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) Check(null);
    File.WriteAllBytes(file, [0xfe, 0x80]);
    Check(null);
    File.WriteAllText(file, new string('x', 65537));
    Check(null);
    File.WriteAllText(file, "DARNER_HOME=bad\0path");
    Check(null);
    Console.WriteLine("Darner defaults, F1, environment, legacy, locked, invalid and pending folder checks passed.");
}
finally { Directory.Delete(root, true); }
