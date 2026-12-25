using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

[assembly: AssemblyVersion(Armory.Version)]
[assembly: AssemblyProduct("D3Tools")]

internal static class Armory
{
    internal const string Version = "2.7.2";
    private const string Prefix = "D3Watch.armory/";
    internal static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3Watch", "armory");

    // Write the entry page last so all its dependencies are available when it opens.
    internal static readonly string[] Files = {
        "assets/heroes.webp", "assets/hunter.webp", "assets/items.webp",
        "style.css", "icons.js", "catalog.js", "model.js", "themes.js",
        "followers.js", "live.js", "overlay.css", "overlay.js", "app.js", "index.html"
    };

    internal static bool IsComplete(Assembly program)
    {
        foreach (string name in Files) {
            using (Stream source = program.GetManifestResourceStream(Prefix + name))
                if (source == null || source.Length == 0) return false;
        }
        foreach (string name in new[] { "GearIcons.png", "Heroes.png", "Hunter.png" })
            using (Stream image = program.GetManifestResourceStream(name))
                if (image == null || image.Length == 0) return false;
        using (Stream prompt = program.GetManifestResourceStream("Prompt.png"))
            return prompt != null && prompt.Length > 0;
    }

    internal static void WriteFile(string path, byte[] data)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllBytes(temp, data);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        } finally {
            File.Delete(temp);
        }
    }

    internal static void Open()
    {
        Assembly program = Assembly.GetExecutingAssembly();
        if (!IsComplete(program)) throw new InvalidDataException("配装资源不完整，请重新安装 D3Tools。");
        Directory.CreateDirectory(Path.Combine(DirectoryPath, "assets"));
        foreach (string name in Files) {
            using (Stream source = program.GetManifestResourceStream(Prefix + name))
            using (var reader = new BinaryReader(source)) {
                WriteFile(Path.Combine(DirectoryPath, name), reader.ReadBytes(checked((int)source.Length)));
            }
        }
        string page = Path.Combine(DirectoryPath, "index.html");
        Process.Start(new ProcessStartInfo(page) { UseShellExecute = true });
    }
}
