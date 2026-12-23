// SPDX-License-Identifier: GPL-2.0-only
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using AmericasLauncher.Models;
using AmericasLauncher.Services;
using Windows.Win32;
using Windows.Win32.Storage.FileSystem;
using Runner = AmericasLauncher.Services.SharedSaves.Runner;

if (args is ["--private-mutation", var mutationRoot, var mutationReady, var target, var mode])
    return await GuardedGameChecks.MutateAsync(mutationRoot, mutationReady, target, mode);

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    Console.WriteLine("Passed " + message);
}

static void Blocked(Action action, string message)
{
    try { action(); }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
    {
        Console.WriteLine("Blocked " + message);
        return;
    }
    throw new Exception("Allowed " + message);
}

// Like an Explorer tab, the watcher holds an open directory handle below saves.
static FileSystemWatcher HoldSubfolder(string folder) =>
    new(Path.Combine(folder, "user", "profile")) { EnableRaisingEvents = true };

static Microsoft.Win32.SafeHandles.SafeFileHandle HoldLink(string path, FILE_SHARE_MODE sharing) =>
    PInvoke.CreateFile(path, (uint)FILE_ACCESS_RIGHTS.FILE_LIST_DIRECTORY, sharing, null, FILE_CREATION_DISPOSITION.OPEN_EXISTING,
        FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_OPEN_REPARSE_POINT, null);

static void CheckRemovalAttempts(params int[] results)
{
    const FILE_DISPOSITION_INFO_EX_FLAGS extended = FILE_DISPOSITION_INFO_EX_FLAGS.FILE_DISPOSITION_FLAG_DELETE
        | FILE_DISPOSITION_INFO_EX_FLAGS.FILE_DISPOSITION_FLAG_IGNORE_READONLY_ATTRIBUTE;
    FILE_DISPOSITION_INFO_EX_FLAGS?[] order =
        [extended | FILE_DISPOSITION_INFO_EX_FLAGS.FILE_DISPOSITION_FLAG_POSIX_SEMANTICS, extended, null];
    var attempts = new List<FILE_DISPOSITION_INFO_EX_FLAGS?>();
    int error = SaveJunction.RemoveWithFallback(flags =>
    {
        attempts.Add(flags);
        return results[attempts.Count - 1];
    });
    Check(attempts.SequenceEqual(order.Take(results.Length)) && error == results[^1],
        "junction removal attempts for Windows results " + string.Join(", ", results));
}

static void CheckSwitchBlocked(Action action, Runner runner, string source)
{
    try { action(); }
    catch (IOException ex)
    {
        Check(ex.InnerException is IOException or UnauthorizedAccessException
            && ex.Message.Contains(runner.Name) && ex.Message.EndsWith(source, StringComparison.Ordinal)
            && ex.Message.Contains("File Explorer") && ex.Message.Contains("try again"),
            "blocked switch identifies the runner, folder and remedy for " + runner.Name);
        return;
    }
    throw new Exception("Switched an in-use folder for " + runner.Name);
}

static string Write(string saves, string container, string title, int version = 18)
{
    var folder = Directory.CreateDirectory(Path.Combine(saves, "user", "profile", container, "v" + version));
    var header = new byte[296];
    BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(16), 1796068800 + version);
    Encoding.Unicode.GetBytes(title).CopyTo(header, 36);
    File.WriteAllBytes(Path.Combine(folder.FullName, "1"), header);
    var data = Path.Combine(folder.FullName, "0");
    File.WriteAllText(data, title);
    return data;
}

CheckRemovalAttempts(0);
foreach (int unsupported in new[] { 1, 50, 87 })
{
    CheckRemovalAttempts(unsupported, 0);
    CheckRemovalAttempts(unsupported, unsupported, 0);
}
CheckRemovalAttempts(5);          // Access denied.
CheckRemovalAttempts(32);         // Sharing violation.
CheckRemovalAttempts(87, 33);     // Lock violation after dropping POSIX semantics.
CheckRemovalAttempts(50, 1, 5);   // Basic removal of a read-only link can still fail.

var temp = Directory.CreateTempSubdirectory("launcher-shared-saves-");
try
{
    Runner Make(string id, string name, string title = "7952987A") =>
        new(id, name, Directory.CreateDirectory(Path.Combine(temp.FullName, id.Replace(':', '-'), "data", title, "saves")).FullName);

    // Older launchers registered the whole VIctory folder as one member.
    // Keep that membership while attributing individual writes to Sandbar.
    var victory = Make("victory", "VIctory Based Runners");
    var bogdy = Make("victory-bogdy", "VIctory - Bogdy");
    // Shared Saves keeps backups next to its root. Give this group its own backup history.
    var victoryRoot = Path.Combine(temp.FullName, "victory-sharing", "shared-saves");
    var group = new SharedSaves(victoryRoot);
    Write(victory.Folder, "SARC0000", "Initial VIctory save");
    group.Enable([victory, bogdy], victory);
    using (group.BeginPlay(RunnerIds.Sandbar, "Sandbar", id => id == "victory" ? victory.Folder : null))
        Write(victory.Folder, "SARC0001", "Sandbar save");
    using (group.BeginPlay(RunnerIds.Bogdy, bogdy.Name, id => id == "victory-bogdy" ? bogdy.Folder : null))
        Write(bogdy.Folder, "SARC0002", "Bogdy save");

    var afterPlay = new SharedSaves(victoryRoot).Describe([victory, bogdy]);
    Check(afterPlay.Runners.Single(r => r.Runner == victory).Included
        && afterPlay.Slots.Single(s => s.Save.Title == "Initial VIctory save").WrittenBy?.Id == "victory"
        && afterPlay.Slots.Single(s => s.Save.Title == "Sandbar save").WrittenBy?.Id == "sandbar"
        && afterPlay.Slots.Single(s => s.Save.Title == "Bogdy save").WrittenBy?.Id == "victory-bogdy",
        "VIctory stays a save source while each new slot records the playing runner");
    group.Disable();
    var backedUpSlots = group.Backups.List().Single().SharedSlots!;
    Check(backedUpSlots.Single(s => s.Save.Title == "Sandbar save").WrittenBy?.Id == "sandbar",
        "the backup retains Sandbar as the writer of its slot");

    var root = Path.Combine(temp.FullName, "shared-saves");
    var store = new SharedSaves(root);
    var a = Make("vodka", "Vodka");
    var b = Make("cnf-community", "Larpcity (Community)");
    var c = Make("minixs", "MiniXS");
    var other = Make("other", "Other game", "22222222");
    Write(a.Folder, "SARC0000", "Original chapter");
    Write(a.Folder, "SARC0015", "Original autosave");
    var locked = Write(b.Folder, "SARC0000", "Different chapter", 19);
    var originalA = SaveScanner.ContentHash(a.Folder);
    var originalB = SaveScanner.ContentHash(b.Folder);
    var settings = Path.Combine(Directory.GetParent(a.Folder)!.FullName, "settings.ini");
    File.WriteAllText(settings, "private");
    Check(store.Read() == null && store.BeginPlay(a.Id, a.Name, _ => a.Folder) == null, "off by default");
    var invalidRoot = Path.Combine(temp.FullName, "bad-runner");
    var invalid = new Runner("bad", "Bad path", invalidRoot + "\\bad\0title\\saves");
    var isProtected = store.Protection();
    Check(store.Protects(invalid.Folder) && isProtected("") && isProtected(invalid.Folder)
        && !isProtected(a.Folder), "an invalid target is protected without blocking the next valid folder");
    var initial = store.Describe([a, b, c]);
    Check(!initial.Enabled && initial.StartedFrom == null && initial.Slots.Count == 0
        && initial.Runners.Single(r => r.Runner.Id == a.Id).Personal?.Slots.Count == 2,
        "setup exposes each runner's own slots without enabling sharing");
    var empty = Make("empty", "New runner");
    var rdna = new Runner("vodka-rdna", "Vodka-RDNA", a.Folder);
    Check(store.Describe([a, rdna]) is { CanEnable: false, Runners.Count: 1 },
        "two profiles using the same data folder cannot form a group by themselves");
    Check(initial.CanEnable && store.Describe([a, c]).CanEnable && !store.Describe([a, other]).CanEnable
        && !store.Describe([c, empty]).CanEnable, "setup needs two matching runners and one readable starting save");
    var withBadPath = store.Describe([a, invalid, c]);
    Check(withBadPath.CanEnable && withBadPath.Runners.Single(r => r.Runner == invalid).Problem != null,
        "an unusable runner does not hide valid setup choices");
    Blocked(() => store.Enable([a], a), "only one runner");
    Blocked(() => store.Enable([a, a], a), "duplicate runner");
    Blocked(() => store.Enable([a, other], a), "different title IDs");
    Blocked(() => store.Enable([a, b], c), "source outside the group");
    Blocked(() => store.Enable([c, b], c), "empty starting save");
    Directory.CreateDirectory(b.Original);
    Check(!store.Describe([a, b]).CanEnable, "unavailable runner does not count toward the minimum");
    Blocked(() => store.Enable([a, b], a), "existing private copy");
    Directory.Delete(b.Original);
    var outside = Directory.CreateDirectory(Path.Combine(temp.FullName, "untouched")).FullName;
    var nested = Path.Combine(b.Folder, "nested");
    SaveJunction.Create(nested, outside);
    Blocked(() => store.Enable([a, b], a), "nested junction");
    Directory.Delete(nested);
    Check(!Directory.Exists(root), "rejected setup did not publish a shared folder");

    using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        CheckSwitchBlocked(() => store.Enable([a, b], a), b, b.Folder);
    Check(SaveScanner.ContentHash(a.Folder) == originalA && SaveScanner.ContentHash(b.Folder) == originalB
        && !Directory.Exists(a.Original) && !Directory.Exists(b.Original), "failed switch restored both originals");
    Check(store.Read() is { Enabled: false }, "interrupted setup kept the verified shared copy");

    using (var lease = store.BeginPrivateMutation()) lease.VerifyVodkaMigration();
    var index = Path.Combine(root, "sharing.json");
    using (File.Open(index, FileMode.Open, FileAccess.Read, FileShare.Read))
        Blocked(() => store.Enable([a, b, c], null), "record reader that denies replacement");
    Check(store.Read() is { Enabled: false, Switching: false } && !Directory.Exists(a.Original)
        && Directory.EnumerateFiles(root).SequenceEqual([index]), "failed record write leaves the prior state and no staging file");
    store.Enable([a, b, c], null);

    // Reopen a working installation written by a launcher that still used colon IDs.
    // Only the JSON identifiers change. Folder paths and junctions must stay intact.
    var legacyIndex = File.ReadAllText(index).Replace("\"cnf-community\"", "\"cnf:community\"");
    Check(legacyIndex.Contains("cnf:community"), "legacy shared member fixture");
    File.WriteAllText(index, legacyIndex);
    using (File.Open(root + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
    {
        RunnerIdMigration.Run(temp.FullName, [], []);
        Check(File.ReadAllText(index) == legacyIndex, "startup skipped a locked shared group");
    }
    RunnerIdMigration.Run(temp.FullName, [], []);
    Check(!File.ReadAllText(index).Contains("cnf:community") && SaveJunction.PointsTo(b.Folder, store.Folder),
        "startup updates legacy IDs without relinking any saves");
    store = new SharedSaves(root);
    var reopened = store.Describe([a, b, c]);
    Check(!reopened.NeedsRecovery && reopened.Runners.Single(r => r.Runner == b).Included,
        "an old member ID required relinking the shared folder");
    Check(store.Read() is { Enabled: true, Switching: false, Runners.Count: 3 }, "sharing survived reopening");
    using (var lease = store.BeginPrivateMutation())
        Blocked(lease.VerifyVodkaMigration, "Vodka migration while sharing is active");
    Check(store.Protects(a.Folder) && store.Protects(b.Original) && store.Protects(Path.GetDirectoryName(c.Folder)!)
        && store.Protects(store.Folder) && !store.Protects(other.Folder), "storage protects only shared locations and their parents");
    var incoming = Directory.CreateDirectory(Path.Combine(temp.FullName, "incoming")).FullName;
    Blocked(() => store.Replace(incoming, invalid.Folder, ".replaced"), "replacement with an invalid target");
    Check(Directory.Exists(incoming), "invalid destination leaves the incoming save in place");
    Blocked(() => store.Replace(incoming, a.Folder, ".replaced"), "restore over a shared link");
    var foreign = Path.Combine(temp.FullName, "manual", "saves");
    var personal = Write(outside, "SARC0003", "Player's own link");
    SaveJunction.Create(foreign, outside);
    Directory.CreateDirectory(foreign + ".before-sharing");
    Check(!store.Protects(foreign) && !store.Protects(Path.Combine(foreign, "user"))
        && !store.Protects(foreign + ".before-sharing"), "unrelated links and similarly named folders are not shared");
    store.Replace(incoming, foreign, ".replaced");
    Check(new DirectoryInfo(foreign).LinkTarget == null && SaveJunction.PointsTo(foreign + ".replaced", outside)
        && File.ReadAllText(personal) == "Player's own link", "restore still moves a player-created link aside without changing its target");
    Directory.Delete(foreign + ".replaced");

    var record = File.ReadAllBytes(index);
    void CheckUnreadable(string reason)
    {
        Check(store.BeginPlay(other.Id, other.Name, _ => other.Folder) == null
            && store.BeginPlay("custom", "Custom", _ => null) == null, reason + " record allows unrelated games");
        Blocked(() => store.BeginPlay(a.Id, a.Name, _ => a.Folder), reason + " record with a managed link");
        var protects = store.Protection(() => [invalid, a, b, c, other]);
        Check(protects(invalidRoot) && !protects(other.Folder), reason + " record keeps a bad link check local to its runner");
        Check(protects(a.Folder) && protects(b.Original) && protects(Path.GetDirectoryName(c.Folder)!)
            && store.Protects(Path.Combine(a.Original, "user")) && !protects(other.Folder)
            && !protects(Path.GetDirectoryName(other.Folder)!), reason + " record protects only managed locations");
        Blocked(() => store.Replace(foreign, b.Folder, ".replaced"), reason + " record still protects shared saves at replacement");
    }
    using (File.Open(index, FileMode.Open, FileAccess.Read, FileShare.None)) CheckUnreadable("locked");
    File.WriteAllText(index, "{");
    CheckUnreadable("damaged");
    var attempts = 0;
    var retry = store.Protection(() => ++attempts == 1 ? throw new UnauthorizedAccessException() : [a, b, c, other]);
    Check(retry(Path.GetDirectoryName(a.Folder)!) && !retry(other.Folder) && retry(b.Original) && attempts == 2,
        "discovery failure protects the first target and the next check retries once");
    File.Delete(index);
    CheckUnreadable("missing");
    File.WriteAllBytes(index, record);
    Check(new[] { a, b, c }.All(r => SaveJunction.PointsTo(r.Folder, store.Folder)
        && SaveScanner.ContentHash(r.Folder) == originalA), "all runners see the selected save");
    Check(SaveScanner.ContentHash(a.Original) == originalA && SaveScanner.ContentHash(b.Original) == originalB
        && !Directory.EnumerateFileSystemEntries(c.Original).Any(), "independent originals stayed intact");
    string? Origin(string title) => store.Describe([a, b, c]).Slots.Single(s => s.Save.Title == title).WrittenBy?.Name;
    Check(Origin("Original chapter") == a.Name && Origin("Original autosave") == a.Name, "starting runner per slot");
    Blocked(() => store.BeginPlay(b.Id, b.Name, _ => other.Folder), "changed title folder");
    using (store.BeginPlay(b.Id, b.Name, _ => b.Folder))
    {
        Blocked(() => new SharedSaves(root).Disable(), "second window switching during play");
        Blocked(() => store.BeginPlay(a.Id, a.Name, _ => a.Folder), "two writers");
        Write(b.Folder, "SARC0015", "Later autosave", 19);
        var live = store.Describe([a, b, c, other]);
        Check(live.Enabled && !live.NeedsRecovery && live.Title == a.Title && live.StartedFrom?.Id == a.Id
            && live.Runners.Single(r => r.Runner.Id == b.Id).Personal?.Title == "Different chapter"
            && live.Runners.Single(r => r.Runner.Id == other.Id).Problem != null,
            "shared view separates private progress and incompatible titles");
        Check(live.Slots.Single(s => s.Save.Title == "Later autosave").WrittenBy?.Id == b.Id
            && live.Slots.Single(s => s.Save.Title == "Original chapter").WrittenBy?.Id == a.Id,
            "a backup during play knows both runners");
        var view = store.Describe([a, b, c], scanPersonal: false);
        Check(!view.CanEnable && view.Runners.All(r => r.Personal == null) && view.Slots.SequenceEqual(live.Slots),
            "viewing shared slot writers does not require scanning private saves");
        Check(store.Describe([a, c], scanPersonal: false).NeedsRecovery,
            "the slot view still detects a missing runner");
        var backupRoot = Path.Combine(temp.FullName, "backup-migration");
        var backups = new SaveBackupStore(Path.Combine(backupRoot, "save-backups", "shared"));
        backups.Create(store.Folder, "Shared saves", SaveScanner.ContentHash(store.Folder),
            SaveScanner.Scan(store.Folder), false, sharedSlots: live.Slots);
        var backupIndex = Path.Combine(backups.Root, "index.json");
        var oldWriters = File.ReadAllText(backupIndex).Replace("\"cnf-community\"", "\"cnf:community\"");
        Check(oldWriters.Contains("cnf:community"), "legacy backup writer fixture");
        File.WriteAllText(backupIndex, oldWriters);
        RunnerIdMigration.Run(backupRoot, [], []);
        Check(!File.ReadAllText(backupIndex).Contains("cnf:community"), "startup migrates backup writers on disk");
        var reopenedBackups = new SaveBackupStore(backups.Root);
        var entry = reopenedBackups.List().Single();
        var saved = entry.SharedSlots!;
        Check(saved.Count == 2 && saved.Any(s => s.WrittenBy?.Id == b.Id) && saved.Any(s => s.WrittenBy?.Id == a.Id),
            "typed runner and slot information survived reading the backup index");
    }
    Check(Origin("Original chapter") == a.Name && Origin("Later autosave") == b.Name, "only the changed slot gets the new runner");
    using (store.BeginPlay(c.Id, c.Name, _ => c.Folder))
    {
        Blocked(() => store.BeginPlay(c.Id, c.Name, _ => c.Folder), "a second MiniXS Play");
        Blocked(() => new SharedSaves(root).Disable(), "failed second Play did not release the first session");
        Write(c.Folder, "SARC0003", "MiniXS after second Play");
    }
    Check(Origin("MiniXS after second Play") == c.Name, "first MiniXS session keeps attributing new saves");
    using (store.BeginPlay(c.Id, c.Name, _ => c.Folder)) { }
    Check(Origin("Later autosave") == b.Name, "starting without saving preserves the origin");
    using (store.BeginPlay(rdna.Id, rdna.Name, _ => rdna.Folder))
    {
        Blocked(store.Disable, "a second profile using a shared data folder holds the same game lock");
        Write(rdna.Folder, "SARC0014", "RDNA manual save");
    }
    Check(Origin("RDNA manual save") == rdna.Name && Origin("Original chapter") == a.Name,
        "a shared folder with two profiles credits the profile that saved");
    Write(a.Folder, "SARC0002", "Outside launcher");
    using (store.BeginPlay(a.Id, a.Name, _ => a.Folder)) { }
    Check(Origin("Outside launcher") == null, "untracked writes are not misattributed");
    var sharedHash = SaveScanner.ContentHash(store.Folder);
    Check(sharedHash == SaveScanner.ContentHash(a.Folder) && sharedHash == SaveScanner.ContentHash(c.Folder)
        && File.ReadAllText(settings) == "private", "live sharing with private settings");

    Directory.Delete(b.Folder);
    SaveJunction.Create(b.Folder, outside);
    Blocked(() => SaveJunction.Remove(b.Folder, store.Folder), "removing a link to another target");
    Blocked(() => SaveJunction.Remove(a.Original, store.Folder), "removing a private folder as a link");
    Blocked(store.Disable, "a link replaced by the user");
    Check(SaveJunction.PointsTo(a.Folder, store.Folder) && SaveJunction.PointsTo(b.Folder, outside), "foreign link left alone");
    Directory.Delete(b.Folder);
    Check(store.Describe([a, c]).NeedsRecovery, "missing junction is reported for recovery");
    store.Disable();
    Check(store.Read() is { Enabled: false } && SaveScanner.ContentHash(store.Folder) == sharedHash
        && Origin("Later autosave") == b.Name, "turning off retained shared progress and origins");
    var first = store.Backups.List().Single();
    Check(first.Note == "Before turning off shared saves" && first.Hash == sharedHash && first.SharedTitle == a.Title
        && SaveScanner.ZipContentHash(store.Backups.PathOf(first)) == sharedHash
        && first.SharedSlots!.All(s => s.Save.Identity.Length > 0), "verified off backup includes the game and exact slot identities");
    Check(!store.Protects(a.Folder) && store.Protects(store.Folder)
        && store.Describe([a, b, c]).Slots.Any(s => s.WrittenBy?.Id == b.Id), "retained slots stay visible after turn off");
    Check(store.Describe([a, b, c]).Runners.All(r => r.PreviouslyIncluded && !r.Included), "remember the last group separately");
    Check(store.Describe([c, empty]).CanEnable && !store.Describe([c, other]).CanEnable,
        "resume uses retained progress even when neither selected runner has a private save");
    Check(SaveScanner.ContentHash(a.Folder) == originalA && SaveScanner.ContentHash(b.Folder) == originalB
        && !Directory.EnumerateFileSystemEntries(c.Folder).Any() && new DirectoryInfo(a.Folder).LinkTarget == null,
        "turning off restored every runner including an empty original");
    Write(a.Folder, "SARC0001", "Private progress");
    var privateHash = SaveScanner.ContentHash(a.Folder);
    Blocked(() => store.Enable([a, b], a), "overwriting retained progress");
    using (var stop = new CancellationTokenSource())
    using (var ready = new ManualResetEventSlim())
    {
        var observer = new SharedSaves(root);
        var reads = Task.Run(() =>
        {
            ready.Set();
            do
            {
                if (observer.Read() == null) throw new Exception("Sharing record disappeared during a switch");
            } while (!stop.IsCancellationRequested);
        });
        try
        {
            ready.Wait();
            for (int i = 0; i < 4; i++)
            {
                store.Enable([a, b], null);
                store.Disable();
            }
        }
        finally
        {
            stop.Cancel();
            reads.GetAwaiter().GetResult();
        }
        Check(store.Read() is { Enabled: false, Switching: false }
            && SaveScanner.ContentHash(a.Folder) == privateHash && SaveScanner.ContentHash(store.Folder) == sharedHash,
            "concurrent status reads see complete records throughout Resume and Turn off");
    }
    foreach (var runner in new[] { a, b })
    {
        using (HoldSubfolder(runner.Folder))
            CheckSwitchBlocked(() => store.Enable([a, b], null), runner, runner.Folder);
        Check(store.Read() is { Enabled: false, Switching: false, Previous.Count: 2 }
            && !Path.Exists(a.Original) && !Path.Exists(b.Original)
            && SaveScanner.ContentHash(a.Folder) == privateHash && SaveScanner.ContentHash(b.Folder) == originalB
            && SaveScanner.ContentHash(store.Folder) == sharedHash, "failed resume preserves private and shared progress");
    }
    store.Enable([a, b], null);
    Check(SaveScanner.ContentHash(a.Folder) == sharedHash && !Directory.Exists(c.Original), "resume with a different selection");

    // A handle on the junction itself blocks unlinking, before any private folder is renamed.
    const FILE_SHARE_MODE sharedReadWrite = FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE;
    using (var held = HoldLink(a.Folder, sharedReadWrite))
    {
        Check(!held.IsInvalid, "held the runner junction without following it");
        CheckSwitchBlocked(store.Disable, a, a.Folder);
        Check(store.Read() is { Switching: true } && SaveJunction.PointsTo(a.Folder, store.Folder)
            && SaveScanner.ContentHash(a.Original) == privateHash && SaveScanner.ContentHash(store.Folder) == sharedHash,
            "blocked link removal keeps the link, its target and the private original");
    }
    var sharedAttributes = File.GetAttributes(store.Folder);
    File.SetAttributes(a.Folder, File.GetAttributes(a.Folder) | FileAttributes.ReadOnly);
    Check(File.GetAttributes(a.Folder).HasFlag(FileAttributes.ReadOnly), "the junction itself is read-only");
    using (var reader = HoldLink(a.Folder, sharedReadWrite | FILE_SHARE_MODE.FILE_SHARE_DELETE))
    using (HoldSubfolder(b.Original))
    {
        Check(!reader.IsInvalid, "held the read-only link with delete sharing");
        CheckSwitchBlocked(store.Disable, b, b.Original);
        Check(SaveScanner.ContentHash(a.Folder) == privateHash, "a compatible reader does not hold the old folder name");
    }
    Check(new DirectoryInfo(a.Folder).LinkTarget == null && File.GetAttributes(store.Folder) == sharedAttributes,
        "turn off removes a read-only junction without changing the shared folder attributes");
    Check(store.Read() is { Switching: true } && SaveScanner.ContentHash(a.Folder) == privateHash
        && !Path.Exists(b.Folder) && SaveScanner.ContentHash(b.Original) == originalB
        && SaveScanner.ContentHash(store.Folder) == sharedHash, "blocked turn-off keeps the remaining original for recovery");
    new SharedSaves(root).Disable();
    Check(SaveScanner.ContentHash(a.Folder) == privateHash && SaveScanner.ContentHash(b.Folder) == originalB
        && SaveScanner.ContentHash(store.Folder) == sharedHash, "reopen and finish interrupted restore");

    store.Enable([a, b], null);
    SaveBackupStore.Entry BackUp() => store.BackUp(store.Folder, store.Folder,
        SaveScanner.Scan(store.Folder, identifySlots: true), SaveScanner.ContentHash(store.Folder), false, "").Entry!;
    Check(BackUp().File == first.File, "verified shared backups deduplicate across restarts");
    using (store.BeginPlay(b.Id, b.Name, _ => b.Folder))
    {
        Write(b.Folder, "SARC0000", "New chapter", 25);
        Blocked(() => store.RestoreBackup(first, store.Folder), "shared restore during a game");
    }
    var changed = SaveScanner.ContentHash(store.Folder);
    Blocked(() => store.RestoreBackup(first, a.Folder), "restore to a runner alias instead of the confirmed shared folder");
    var archive = store.Backups.PathOf(first);
    var intact = File.ReadAllBytes(archive);
    File.WriteAllText(archive, "damaged");
    Blocked(() => store.RestoreBackup(first, store.Folder), "damaged shared backup");
    var replacementZip = Path.Combine(temp.FullName, "wrong.zip");
    SaveBackupStore.WriteZip(b.Original, replacementZip);
    File.Copy(replacementZip, archive, true);
    Blocked(() => store.RestoreBackup(first, store.Folder), "readable archive with different bytes");
    File.WriteAllBytes(archive, intact);
    Check(SaveScanner.ContentHash(a.Folder) == changed && store.Backups.List().Count == 1,
        "invalid incoming data never rotates history or changes shared progress");
    store.RestoreBackup(first, store.Folder);
    var safety = store.Backups.List().Single(e => e.Hash == changed);
    Check(safety.Note == "Before restoring shared saves" && SaveScanner.ZipContentHash(store.Backups.PathOf(safety)) == changed,
        "restore captured current progress without an automatic backup timer");
    Check(new[] { a, b }.All(r => SaveJunction.PointsTo(r.Folder, store.Folder) && SaveScanner.ContentHash(r.Folder) == sharedHash)
        && SaveScanner.ContentHash(a.Original) == privateHash && SaveScanner.ContentHash(b.Original) == originalB
        && Origin("Original chapter") == a.Name && Origin("Later autosave") == b.Name
        && Origin("MiniXS after second Play") == c.Name && Origin("Outside launcher") == null,
        "restore preserves links, originals and each slot's runner including unknown writers");
    store.Disable();
    store.RestoreBackup(safety, store.Folder);
    Check(store.Read() is { Enabled: false } && Origin("New chapter") == b.Name
        && SaveScanner.ContentHash(a.Folder) == privateHash && SaveScanner.ContentHash(b.Folder) == originalB,
        "restoring retained progress while off leaves independent saves in use");
    store.Enable([a, b], null);

    var ordinary = new SaveBackupStore(Path.GetDirectoryName(store.Backups.Root)!);
    ordinary.Create(a.Original, "Vodka", privateHash, SaveScanner.Scan(a.Original), false);
    while (store.Backups.List().Count < SaveBackupStore.SlotCount)
    {
        var n = store.Backups.List().Count;
        Write(a.Folder, "SARC0007", "Backup " + n, 26 + n);
        BackUp();
    }
    var all = store.Backups.List();
    foreach (var entry in all) store.Backups.SetLocked(entry, true);
    var latest = all[0];
    var latestZip = store.Backups.PathOf(latest);
    File.WriteAllText(latestZip, "damaged duplicate");
    Blocked(store.Disable, "locked damaged duplicate cannot count as a recovery copy");
    Blocked(() => store.RestoreBackup(first, store.Folder), "restore with no room for a verified recovery copy");
    Check(store.Read() is { Enabled: true, Switching: false } && SaveScanner.ContentHash(a.Folder) == latest.Hash
        && SaveScanner.ContentHash(a.Original) == privateHash, "failed safety backup keeps the entire group active");
    store.Backups.SetLocked(first, false);
    store.RestoreBackup(first, store.Folder);
    Check(!File.Exists(archive) && SaveScanner.ContentHash(a.Folder) == first.Hash
        && store.Backups.List().Any(e => e.Hash == latest.Hash && e.File != latest.File
            && SaveScanner.ZipContentHash(store.Backups.PathOf(e)) == latest.Hash)
        && ordinary.List().Single().Hash == privateHash, "restore survives rotation of its input and leaves the normal history alone");
    store.Disable();
    var picks = new List<Runner> { a, b, c, other };
    var parent = Directory.CreateDirectory(Path.Combine(temp.FullName, "new location")).FullName;
    var custom = store.Destination(parent);
    var retained = store.Describe(picks).Folder;
    var beforeMove = store.Backups.List().Select(e => e.File).ToList();
    void MoveTo(string? target) => store.Move(store.Describe(picks).Folder, target, picks);
    Blocked(() => MoveTo(retained), "a new location inside the live saves");
    Blocked(() => MoveTo(a.Folder), "a location inside an independent runner");
    Blocked(() => MoveTo(store.Backups.Root), "a location inside the backup history");
    Blocked(() => MoveTo("relative"), "a relative location");
    Directory.CreateDirectory(custom);
    File.WriteAllText(Path.Combine(custom, "untouched"), "unrelated");
    Blocked(() => MoveTo(parent), "occupied destination");
    Check(File.ReadAllText(Path.Combine(custom, "untouched")) == "unrelated", "nothing merged into an occupied folder");
    Directory.Delete(custom, true);
    var alias = Path.Combine(temp.FullName, "location-link");
    SaveJunction.Create(alias, parent);
    Blocked(() => MoveTo(alias), "linked destination parent");
    Directory.Delete(alias);
    MoveTo(parent);
    store = new SharedSaves(root);
    Check(store.Describe(picks) is { Enabled: false, NeedsRecovery: false } moved && moved.Folder == custom
        && SaveScanner.ContentHash(custom) == first.Hash && SaveScanner.ContentHash(a.Folder) == privateHash
        && store.Protects(parent) && store.Protects(custom) && store.Backups.List().Select(e => e.File).SequenceEqual(beforeMove),
        "moving retained progress survives restart, protects the new folder and leaves history and private saves in place");
    Blocked(() => store.Move(retained, null, picks), "stale folder selection");
    store.Enable([a, b], null);
    Check(SaveScanner.ContentHash(a.Folder) == first.Hash && SaveScanner.ContentHash(b.Folder) == first.Hash,
        "runners resume shared progress in its new location");
    using (store.BeginPlay(b.Id, b.Name, _ => b.Folder))
    {
        Blocked(() => MoveTo(null), "moving shared saves during play");
        Write(b.Folder, "SARC0009", "After moving", 41);
    }
    Check(Origin("After moving") == b.Name && SaveScanner.ContentHash(custom) == SaveScanner.ContentHash(a.Folder),
        "shared writes reach the chosen folder with runner attribution");
    var current = SaveScanner.ContentHash(custom);
    var parent2 = Directory.CreateDirectory(Path.Combine(temp.FullName, "second")).FullName;
    var custom2 = store.Destination(parent2);
    using (File.Open(Path.Combine(custom, "user", "profile", "SARC0009", "v41", "0"), FileMode.Open, FileAccess.Read, FileShare.Read))
        Blocked(() => MoveTo(parent2), "locked file during relocation");
    Check(store.Read() is { Moving: null } && SaveScanner.ContentHash(a.Folder) == current && !Directory.Exists(custom2),
        "failed move restored the original shared location");
    MoveTo(parent2);
    Check(!Directory.Exists(custom) && store.Describe(picks).Folder == custom2 && SaveScanner.ContentHash(b.Folder) == current,
        "changing an active custom location keeps every runner connected");
    using (File.Open(index, FileMode.Open, FileAccess.Read, FileShare.None))
        Check(store.Protects(custom2) && store.Protects(a.Folder) && !store.Protects(other.Folder),
            "damaged metadata still protects a moved folder and its group");
    var previous = store.Backups.List().Single(e => e.Hash == first.Hash);
    store.RestoreBackup(previous, custom2);
    Check(SaveScanner.ContentHash(a.Folder) == first.Hash && SaveScanner.ContentHash(custom2) == first.Hash
        && store.Backups.List().Any(e => e.Hash == current && e.SourcePath == custom2),
        "restore targets the moved folder and its safety copy records that path");
    MoveTo(null);
    Check(!Directory.Exists(custom2) && new DirectoryInfo(retained).LinkTarget == null
        && store.Describe(picks).Folder == retained && SaveScanner.ContentHash(b.Folder) == first.Hash,
        "reset moves live saves back to the launcher without disabling sharing");

    // Simulate an interruption on either side of the publication step.
    var inFlight = store.Read()! with { Moving = new(custom, first.Hash) };
    File.WriteAllText(index, JsonSerializer.Serialize(inFlight));
    Directory.Move(retained, retained + ".moving");
    Check(store.Describe(picks).NeedsRecovery && store.Protects(custom), "interrupted move protects both locations");
    Blocked(() => store.BeginPlay(a.Id, a.Name, _ => a.Folder), "starting before move recovery");
    var partial = Path.Combine(retained + ".moving", "extra");
    File.WriteAllText(partial, "unexpected change");
    Blocked(() => new SharedSaves(root).Disable(), "reconnecting an unverified original after an interrupted move");
    Check(!Directory.Exists(retained) && File.Exists(partial), "interrupted move keeps both paths intact for recovery");
    File.Delete(partial);
    new SharedSaves(root).Move(retained, parent, picks);
    Check(store.Read() is { Moving: null, Location: null } && SaveScanner.ContentHash(a.Folder) == first.Hash,
        "interruption before publication puts the verified original back");
    File.WriteAllText(index, JsonSerializer.Serialize(inFlight));
    Directory.Move(retained, custom);
    new SharedSaves(root).Move(retained, parent, picks);
    Check(store.Describe(picks).Folder == custom && SaveScanner.ContentHash(b.Folder) == first.Hash,
        "interruption after publication reconnects the verified destination");
    store.Disable();
    Check(SaveScanner.ContentHash(a.Folder) == privateHash && SaveScanner.ContentHash(b.Folder) == originalB
        && SaveScanner.ContentHash(custom) == first.Hash, "turn off after moving preserves shared and independent saves");
    var change = new SharedSaves.Replacement(Guid.NewGuid(), first.Hash, changed,
        safety.SharedSlots!.Where(s => s.WrittenBy != null).ToDictionary(s => s.Save.Identity, s => s.WrittenBy!));
    var restoring = store.Read()! with { Restoring = change };
    File.WriteAllText(index, JsonSerializer.Serialize(restoring));
    Directory.Move(custom, custom + change.Suffix);
    Check(store.Describe(picks).NeedsRecovery && store.Protects(custom + change.Suffix),
        "interruption between restore renames protects the previous folder");
    new SharedSaves(root).Disable();
    Check(store.Read() is { Enabled: false, Restoring: null } && SaveScanner.ContentHash(custom) == first.Hash
        && Origin("Original chapter") == a.Name, "restart before publishing a restore puts shared progress and writers back");
    File.WriteAllText(index, JsonSerializer.Serialize(restoring));
    Directory.Move(custom, custom + change.Suffix);
    VerifiedZip.WithSaves(store.Backups.PathOf(safety), custom, ready => Directory.Move(ready, custom));
    new SharedSaves(root).Disable();
    Check(store.Read() is { Enabled: false, Restoring: null } && SaveScanner.ContentHash(custom) == changed
        && Origin("New chapter") == b.Name && SaveScanner.ContentHash(a.Folder) == privateHash,
        "restart after publishing a restore commits its writers without changing private saves");
    MoveTo(null);
    var recoveryRoot = Path.Combine(temp.FullName, "recovery", "shared-saves");
    var repair = new SharedSaves(recoveryRoot);
    var startingRunner = Make("start", "Starting runner");
    var secondRunner = Make("second", "Second runner");
    Write(startingRunner.Folder, "SARC0000", "Starting save");
    Write(secondRunner.Folder, "SARC0000", "Second original");
    var startingHash = SaveScanner.ContentHash(startingRunner.Folder);
    var secondHash = SaveScanner.ContentHash(secondRunner.Folder);
    repair.Enable([startingRunner, secondRunner], startingRunner);
    repair.Disable();
    var good = repair.Backups.List().Single();
    repair.Enable([startingRunner, secondRunner], null);
    Directory.Delete(Path.Combine(repair.Folder, "user"), true);
    repair.Disable();
    Check(!repair.Read()!.Enabled && !Directory.EnumerateFileSystemEntries(repair.Folder).Any()
        && SaveScanner.ContentHash(startingRunner.Folder) == startingHash && SaveScanner.ContentHash(secondRunner.Folder) == secondHash,
        "turn off after deleting every shared slot still returns both originals");
    repair.Enable([startingRunner, secondRunner], null);
    repair.RestoreBackup(good, repair.Folder);
    Check(repair.Backups.List().Count == 1 && SaveScanner.ContentHash(secondRunner.Folder) == good.Hash,
        "restore into an empty shared folder needs no empty ZIP");

    var damaged = Path.Combine(repair.Folder, "user", "profile", "SARC0000", "v18", "1");
    File.WriteAllText(damaged, "bad header");
    var damagedHash = SaveScanner.ContentHash(repair.Folder);
    repair.Disable();
    var raw = repair.Backups.List().Single(e => e.Hash == damagedHash);
    Check(raw.SlotsInSave == 0 && SaveScanner.ZipContentHash(repair.Backups.PathOf(raw)) == damagedHash
        && SaveScanner.ContentHash(startingRunner.Folder) == startingHash && SaveScanner.ContentHash(secondRunner.Folder) == secondHash,
        "turn off preserves a verified raw copy when all headers are damaged");
    repair.Enable([startingRunner, secondRunner], null);
    repair.RestoreBackup(good, repair.Folder);
    Check(SaveScanner.ContentHash(startingRunner.Folder) == good.Hash && repair.Backups.List().Count == 2,
        "restore with no readable slots reuses a verified raw backup");

    for (int i = 2; i < SaveBackupStore.SlotCount; i++)
    {
        File.WriteAllText(damaged, "bad header " + i);
        repair.BackUp(repair.Folder, repair.Folder, SaveScanner.Scan(repair.Folder), SaveScanner.ContentHash(repair.Folder), true, "");
    }
    foreach (var item in repair.Backups.List()) repair.Backups.SetLocked(item, true);
    File.WriteAllText(damaged, "damaged without space for a raw backup");
    var unbacked = SaveScanner.ContentHash(repair.Folder);
    repair.Disable();
    Check(!repair.Read()!.Enabled && SaveScanner.ContentHash(repair.Folder) == unbacked, "locked slots cannot trap a damaged group");
    repair.Enable([startingRunner, secondRunner], null);
    var aside = repair.RestoreBackup(good, repair.Folder);
    Check(aside != null && SaveScanner.ContentHash(aside) == unbacked && SaveScanner.ContentHash(secondRunner.Folder) == good.Hash,
        "if all slots are locked, restore retains the whole damaged folder beside the new save");

    SharedSaves.Recovery ReviewChanges()
    {
        try { repair.Move(repair.Folder, null, [startingRunner, secondRunner]); }
        catch (SharedSaves.RecoveryNeeded ex) { return ex.Choice; }
        throw new Exception("A modified folder requires confirmation");
    }
    var recoveryIndex = Path.Combine(recoveryRoot, "sharing.json");
    var interrupted = new SharedSaves.Replacement(Guid.NewGuid(), good.Hash, good.Hash, repair.Read()!.Origins);
    File.WriteAllText(recoveryIndex, JsonSerializer.Serialize(repair.Read()! with { Restoring = interrupted }));
    var prior = repair.Folder + interrupted.Suffix;
    SaveBackupStore.CopySnapshot(repair.Folder, prior);
    Write(prior, "SARC0004", "Unexpected prior write");
    var decision = ReviewChanges();
    Check(decision.Folder == repair.Folder && decision.Other == prior, "recovery identifies the active and changed previous copies");
    Write(repair.Folder, "SARC0005", "Custom runner");
    Blocked(() => repair.Recover(decision), "reusing confirmation after another write");
    repair.Recover(ReviewChanges());
    Check(repair.Read() is { Restoring: null, Enabled: true } && Directory.Exists(prior)
        && SaveScanner.ReadSlots(startingRunner.Folder).Any(s => s.Title == "Custom runner"),
        "confirmed restore recovery keeps both changed copies");

    var movedTo = repair.Destination(parent);
    var parked = repair.Folder + ".moving";
    var pendingMove = new SharedSaves.Relocation(movedTo, SaveScanner.ContentHash(repair.Folder));
    File.WriteAllText(recoveryIndex, JsonSerializer.Serialize(repair.Read()! with { Moving = pendingMove }));
    Directory.Move(repair.Folder, parked);
    SaveBackupStore.CopySnapshot(parked, movedTo);
    Write(movedTo, "SARC0006", "After crash");
    try
    {
        repair.BeginPlay(startingRunner.Id, startingRunner.Name, _ => startingRunner.Folder);
        throw new Exception("Allowed playing with an unfinished move");
    }
    catch (IOException ex) { Check(ex.Message.Contains("Save → Folders"), "Play gives a recovery route"); }
    var moveChoice = ReviewChanges();
    Check(moveChoice.Folder == movedTo && moveChoice.Other == parked, "move recovery offers the changed destination without discarding the source");
    repair.Recover(moveChoice);
    repair.Move(movedTo, null, [startingRunner, secondRunner]);
    Check(Directory.Exists(parked) && SaveScanner.ContentHash(parked) == pendingMove.Hash
        && SaveScanner.ReadSlots(secondRunner.Folder).Any(s => s.Title == "After crash"),
        "a previous move's leftover tree cannot block a new move");
    Check(SaveScanner.ContentHash(startingRunner.Original) == startingHash
        && SaveScanner.ContentHash(secondRunner.Original) == secondHash,
        "recovery leaves private saves alone");
    repair.Backups.SetLocked(raw, false);
    repair.Disable();
    Check(SaveScanner.ContentHash(startingRunner.Folder) == startingHash && SaveScanner.ContentHash(secondRunner.Folder) == secondHash,
        "turn off works again after accepting changed files");
    var guardedRoot = Path.Combine(temp.FullName, "guarded-sharing");
    var guarded = new SharedSaves(guardedRoot);
    var vodka = Make("verified-vodka", "Vodka");
    var peer = Make("verified-peer", "Peer");
    var independent = Make("verified-private", "Private");
    Write(vodka.Folder, "SARC0000", "Original");
    using (guarded.BeginVerifiedPlay(vodka.Id, vodka.Name, vodka.Folder))
        Blocked(() => guarded.Enable([vodka, peer], vodka), "default writer holds a lock before sharing is enabled");
    guarded.Enable([vodka, peer], vodka);
    var verifiedAlias = Path.Combine(temp.FullName, "verified-alias");
    SaveJunction.Create(verifiedAlias, Directory.GetParent(vodka.Folder)!.FullName);
    try
    {
        var aliasedSaves = Path.Combine(verifiedAlias, "saves");
        using (guarded.BeginVerifiedPlay(vodka.Id, vodka.Name, vodka.Folder))
            Blocked(() => guarded.BeginVerifiedPlay("unregistered", "Alias", aliasedSaves), "alias cannot bypass a held writer lock");
        Blocked(() => guarded.BeginVerifiedPlay("unregistered", "Alias", aliasedSaves), "unmatched alias cannot be treated as private");
    }
    finally { SaveJunction.Remove(verifiedAlias, Directory.GetParent(vodka.Folder)!.FullName); }
    using (guarded.BeginVerifiedPlay(independent.Id, independent.Name, independent.Folder))
        Blocked(guarded.Disable, "verified private writer cannot race a sharing mutation");
    Blocked(() => guarded.BeginVerifiedPlay("unknown", "Unknown", null), "unknown title in an active group");

    var guardedIndex = Path.Combine(guardedRoot, "sharing.json");
    var established = File.ReadAllBytes(guardedIndex);
    File.WriteAllText(guardedIndex, JsonSerializer.Serialize(guarded.Read()! with { Switching = true }));
    Blocked(() => guarded.BeginVerifiedPlay(independent.Id, independent.Name, independent.Folder), "pending sharing");
    File.WriteAllText(guardedIndex, "{");
    using (var lease = guarded.BeginPrivateMutation())
        Blocked(lease.VerifyVodkaMigration, "Vodka migration with a damaged sharing record");
    try
    {
        using var unexpected = guarded.BeginVerifiedPlay(independent.Id, independent.Name, independent.Folder);
        throw new Exception("Allowed unreadable sharing state");
    }
    catch (JsonException) { Console.WriteLine("Blocked unreadable sharing state"); }
    File.WriteAllBytes(guardedIndex, established);
    guarded.Disable();

    await GuardedGameChecks.RunAsync(guarded, new SharedSaves(guardedRoot), vodka, peer,
        Path.Combine(temp.FullName, "synthetic-writer"));

    var defaultData = Path.Combine(temp.FullName, "default-data");
    var inherited = Path.Combine(temp.FullName, "inherited-data");
    var adjacent = Path.Combine(temp.FullName, "linked-runner", "data");
    foreach (var oldRoot in new[] { inherited, adjacent })
        Check(VodkaDefaultSaves.RedirectedRoot(false, "", null, defaultData, () => oldRoot) == defaultData,
            "ordinary Vodka uses the Play default over " + oldRoot);
    Check(VodkaDefaultSaves.ProtectsStorage(Path.Combine(inherited, "saved"), inherited, defaultData)
        && VodkaDefaultSaves.ProtectsStorage(Path.GetDirectoryName(adjacent)!, adjacent, defaultData)
        && VodkaDefaultSaves.ProtectsStorage(Path.Combine(defaultData, "7952987A"), adjacent, defaultData)
        && !VodkaDefaultSaves.ProtectsStorage(independent.Folder, adjacent, defaultData),
        "storage protects the former inherited or adjacent root and the active default");
    Check(VodkaDefaultSaves.RedirectedRoot(false, "", null, defaultData, () => defaultData) == null,
        "an already matching default stays on the existing path");
    foreach (var option in new[] { "", inherited, "{file:save-location.txt}" })
        Check(VodkaDefaultSaves.RedirectedRoot(false, "", option, defaultData, () => inherited) == null,
            "configured option retains legacy discovery: " + option);
    Check(VodkaDefaultSaves.RedirectedRoot(true, "", null, defaultData, () => adjacent) == null
        && VodkaDefaultSaves.RedirectedRoot(false, inherited, null, defaultData, () => adjacent) == null,
        "portable and custom storage retain legacy discovery");

    var game = Directory.CreateDirectory(Path.Combine(temp.FullName, "test-game")).FullName;
    var exe = Path.Combine(game, "game.exe");
    File.WriteAllText(exe, "");
    var manifest = Path.Combine(game, "MicrosoftGame.config");
    var title = Path.Combine(defaultData, "7952987A");
    var selectedSaves = Path.Combine(title, "saves");
    var sibling = Directory.CreateDirectory(Path.Combine(defaultData, "11111111", "saves")).FullName;
    Write(sibling, "SARC0000", "Unrelated");
    Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == null, "missing title metadata does not select a populated sibling");
    File.WriteAllText(manifest, "<Game><TitleId>7952987a</TitleId></Game>");
    Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == title
        && !VodkaDefaultSaves.CanWrite(selectedSaves, directory: true), "absent selected saves are not replaced by a populated sibling");
    Directory.CreateDirectory(selectedSaves);
    Check(VodkaDefaultSaves.CanWrite(selectedSaves, directory: true), "the exact empty save directory can be written");
    File.WriteAllText(manifest, "<Game><TitleId>7952987A</TitleId><TitleId>11111111</TitleId></Game>");
    Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == null, "ambiguous title metadata is refused");
    foreach (var unsupported in new[] { "<![CDATA[7952987A]]>", "&#x37;952987A", "&#55;952987A" })
    {
        File.WriteAllText(manifest, $"<Game><TitleId>{unsupported}</TitleId></Game>");
        Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == null, "reject nonliteral TitleId: " + unsupported);
    }
    const string plain = "<Game configVersion='1'>\r\n  <TitleId> 7952987a </TitleId>\r\n</Game>";
    File.WriteAllText(manifest, plain, Encoding.Unicode);
    Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == null, "reject UTF-16 title metadata");
    File.WriteAllText(manifest, plain, new UTF8Encoding(true));
    Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == title, "accept ordinary UTF-8 title metadata with a BOM and CRLF");
    File.WriteAllText(manifest, plain, new UTF8Encoding(false));
    Check(VodkaDefaultSaves.TitleFolder(defaultData, exe) == title, "accept ordinary UTF-8 title metadata without a BOM");

    var pendingTitle = Path.Combine(defaultData, "pending-title");
    var pendingSettings = Path.Combine(pendingTitle, "settings.ini");
    Check(VodkaDefaultSaves.CanWaitForSettings(pendingSettings)
        && !VodkaDefaultSaves.CanWrite(pendingSettings, directory: false), "first-run settings may be pending before the title exists");
    Directory.CreateDirectory(pendingTitle);
    File.WriteAllText(pendingSettings, "created");
    Check(VodkaDefaultSaves.CanWrite(pendingSettings, directory: false), "the created settings file can be revalidated");
    var linkedSettingsParent = Path.Combine(defaultData, "linked-settings");
    SaveJunction.Create(linkedSettingsParent, pendingTitle);
    try
    {
        Check(!VodkaDefaultSaves.CanWrite(Path.Combine(linkedSettingsParent, "settings.ini"), directory: false)
            && !VodkaDefaultSaves.CanWaitForSettings(Path.Combine(linkedSettingsParent, "not-created.ini")),
            "linked created and pending settings destinations are unsafe");
    }
    finally { SaveJunction.Remove(linkedSettingsParent, pendingTitle); }

    var oldSaves = Directory.CreateDirectory(Path.Combine(title, "saves.old")).FullName;
    Write(oldSaves, "SARC0001", "Old");
    Write(selectedSaves, "SARC0000", "Current");
    Check(VodkaDefaultSaves.CanPromoteBackup(oldSaves), "normal redirected backup is eligible for Re-Save");
    var nestedBackupLink = Path.Combine(oldSaves, "nested");
    SaveJunction.Create(nestedBackupLink, sibling);
    var currentHash = SaveScanner.ContentHash(selectedSaves);
    try
    {
        Blocked(() =>
        {
            if (VodkaDefaultSaves.CanPromoteBackup(oldSaves))
                FolderSwap.Replace(oldSaves, selectedSaves, ".replaced", keepAside: true);
        }, "nested junction before Re-Save promotion");
        Check(currentHash == SaveScanner.ContentHash(selectedSaves), "rejected Re-Save leaves the live saves unchanged");
    }
    finally { SaveJunction.Remove(nestedBackupLink, sibling); }
    if (VodkaDefaultSaves.CanPromoteBackup(oldSaves))
        FolderSwap.Replace(oldSaves, selectedSaves, ".replaced", keepAside: true);
    Check(SaveScanner.ReadSlots(selectedSaves).Single().Title == "Old"
        && SaveScanner.ContentHash(selectedSaves + ".replaced") == currentHash, "valid Re-Save retains the previous live tree");
    File.WriteAllText(Path.Combine(defaultData, ".larp-root"), "");
    Check(!VodkaDefaultSaves.CanWrite(selectedSaves, directory: true), "a save destination inside a checkout cannot be written");
    var linked = Path.Combine(title, "linked-saves");
    SaveJunction.Create(linked, sibling);
    try { Check(!VodkaDefaultSaves.CanWrite(linked, directory: true), "linked destination cannot be written"); }
    finally { SaveJunction.Remove(linked, sibling); }
    Console.WriteLine("Shared saves checks passed.");
}
finally
{
    temp.Delete(recursive: true);
}

return 0;
