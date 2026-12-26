using AmericasLauncher.Services;
var temp = Path.Combine(Path.GetTempPath(), "ibra-trainer-test-" + Guid.NewGuid().ToString("N"));
var mods = Path.Combine(temp, "mods");
Directory.CreateDirectory(mods);
var other = Path.Combine(mods, "vicex.dll");
var hook = Path.Combine(mods, "ViceHook.dll");
var menu = Path.Combine(mods, "ViceMenu.asi");
var save = Path.Combine(temp, "game-save.txt");
File.WriteAllText(other, "untouched"); File.WriteAllText(save, "untouched");
var package = args.Length == 1 ? args[0] : "src/AmericasLauncher/assets/ibra-trainer.zip";
void Check(bool condition, string label) { if (!condition) throw new Exception(label); }
void ExpectFailure(Action action)
{
    try { action(); } catch (IOException) { return; }
    throw new Exception("Expected IO failure.");
}
try
{
    using (var invalid = File.OpenRead(package)) ExpectFailure(() => IbraTrainerInstall.Install(mods, invalid));
    File.WriteAllText(hook, "test placeholder"); File.WriteAllText(menu, "test placeholder");
    string target;
    using (var good = File.OpenRead(package)) target = IbraTrainerInstall.Install(mods, good);
    Check(target == Path.Combine(mods, "scripts", "ibra-trainer"), "Wrong destination");
    foreach (var f in IbraTrainerInstall.Members) Check(File.Exists(Path.Combine(target, f)), "Missing member");
    var storage = Path.Combine(target, "store.json");
    File.WriteAllText(storage, "{\"language\":\"en\"}");
    using (var good = File.OpenRead(package)) IbraTrainerInstall.Install(mods, good);
    Check(File.ReadAllText(storage) == "{\"language\":\"en\"}", "Store not kept");
    Check(Directory.GetDirectories(Path.Combine(mods, ".ibra-trainer-backups"), "backup-*").Length == 1, "No backup");
    using (var invalid = new MemoryStream(new byte[] {1,2,3})) ExpectFailure(() => IbraTrainerInstall.Install(mods, invalid));
    Check(File.ReadAllText(storage) == "{\"language\":\"en\"}", "Corrupt package changed store");
    Check(File.ReadAllText(other) == "untouched" && File.ReadAllText(save) == "untouched", "Other files changed");
    Console.WriteLine("PASS: package integrity, dependency gate, install and update, storage backup, other trainer and game save preserved.");
}
finally { Directory.Delete(temp, true); }
