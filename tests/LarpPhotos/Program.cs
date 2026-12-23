// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AmericasLauncher.Services;

static class Program
{
    private static void Refuses<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}");
    }

    [STAThread]
    static void Main()
    {
        var temp = Directory.CreateTempSubdirectory("LauncherPhotos-");
        try
        {
            string folder = Path.Combine(temp.FullName, "テスト", "storage");
            string PathFor(string name) => Path.Combine(folder, name);
            Refuses<IOException>(() => LarpPhotos.List(folder));
            if (Directory.Exists(folder)) throw new Exception("Viewer created storage.");
            Directory.CreateDirectory(folder);

            var source = BitmapSource.Create(32, 24, 96, 96, PixelFormats.Bgr24, null,
                Enumerable.Repeat((byte)72, 32 * 24 * 3).ToArray(), 32 * 3);
            var encoder = new JpegBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var jpg = new MemoryStream();
            encoder.Save(jpg);
            byte[] wrapped = [3, 4, 5, .. jpg.ToArray(), 7, 8, 9];
            const string slot = "GA411_121";
            File.WriteAllBytes(PathFor(slot), wrapped);
            File.WriteAllBytes(PathFor("GA412_3"), [.. jpg.ToArray()[..^2]]);
            File.WriteAllBytes(PathFor("GA811_121"), [0xff, 0xd8, 0xff, 1, 2, 3, 0xff, 0xd9]);
            File.WriteAllBytes(PathFor("GA812_4294967295"), new byte[4 * 1024 * 1024 + 1]);
            foreach (var other in new[] { "GA411_1.jpg", "GA411_test", "GA411_", "GA412_12345678901", "GA841_12", "settings.txt" })
                File.WriteAllBytes(PathFor(other), wrapped);
            Directory.CreateDirectory(PathFor("GA411_89"));
            var names = LarpPhotos.List(folder);
            if (!names.Order().SequenceEqual(new[] { slot, "GA412_3", "GA811_121", "GA812_4294967295" }))
                throw new Exception("Unexpected slot names.");
            Refuses<InvalidDataException>(() => LarpPhotos.Preview(folder, "../" + slot));
            Refuses<InvalidDataException>(() => LarpPhotos.Preview(folder, "GA812_4294967295"));
            Refuses<InvalidDataException>(() => LarpPhotos.Preview(folder, "GA811_121"));
            Refuses<InvalidDataException>(() => LarpPhotos.Preview(folder, "GA412_3"));
            using (File.Open(PathFor(slot), FileMode.Open, FileAccess.Read, FileShare.None))
                Refuses<IOException>(() => LarpPhotos.Preview(folder, slot));
            var cancelled = new CancellationToken(true);
            Refuses<OperationCanceledException>(() => LarpPhotos.List(folder, cancelled));
            Refuses<OperationCanceledException>(() => LarpPhotos.Preview(folder, slot, cancelled));

            var image = LarpPhotos.Preview(folder, slot);
            if (!image.IsFrozen || image.PixelWidth != 32 || image.PixelHeight != 24)
                throw new Exception("Cannot transfer decoded image to the UI.");
            if (!File.ReadAllBytes(PathFor(slot)).SequenceEqual(wrapped))
                throw new Exception("Original file changed.");
            File.WriteAllText(PathFor(slot), "changed by game");
            string output = Path.Combine(temp.FullName, "photo.png");
            Refuses<InvalidDataException>(() => LarpPhotos.ExportPng(image, PathFor(slot)));
            LarpPhotos.ExportPng(image, output);
            var png = File.ReadAllBytes(output);
            Refuses<IOException>(() => LarpPhotos.ExportPng(image, output));
            using var stream = File.OpenRead(output);
            var frame = new PngBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            if (frame.PixelWidth != 32 || frame.PixelHeight != 24 || !png.SequenceEqual(File.ReadAllBytes(output))
                || File.ReadAllText(PathFor(slot)) != "changed by game")
                throw new Exception("Export must save the preview without replacing an existing file.");
            Console.WriteLine("Phone photo checks passed.");
        }
        finally { temp.Delete(recursive: true); }
    }
}
