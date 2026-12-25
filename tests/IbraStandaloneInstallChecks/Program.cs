using System.Net.Http;
using System.Security.Cryptography;
using AmericasLauncher.Services;
var root = Path.Combine(Path.GetTempPath(), "ibra-standalone-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try {
    var dest = Path.Combine(root, "test.exe");
    byte[] existing = [1, 2, 3]; byte[] incoming = [4, 5, 6, 7];
    File.WriteAllBytes(dest, existing);
    try { await IbraStandaloneInstaller.InstallVerifiedAsync(new MemoryStream(incoming), dest, incoming.Length, new string('0',64), default); throw new Exception("Bad digest accepted"); }
    catch (InvalidDataException) { }
    if (!File.ReadAllBytes(dest).SequenceEqual(existing) || Directory.GetFiles(root).Length != 1) throw new Exception("Existing file or temp cleanup failed");
    await IbraStandaloneInstaller.InstallVerifiedAsync(new MemoryStream(incoming), dest, incoming.Length, Convert.ToHexString(SHA256.HashData(incoming)), default);
    if (!File.ReadAllBytes(dest).SequenceEqual(incoming)) throw new Exception("Verified payload rejected");
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
    var real = Path.Combine(root, IbraStandaloneInstaller.FileName);
    await IbraStandaloneInstaller.InstallAsync(http, real, default);
    if (new FileInfo(real).Length != IbraStandaloneInstaller.Size) throw new Exception("Release asset size mismatch");
    Console.WriteLine("PASS: real VODKA IBRA release downloaded and SHA-256 verified; corrupt payload rejected without replacement.");
} finally { Directory.Delete(root, true); }
