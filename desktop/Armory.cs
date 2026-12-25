using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyVersion(Armory.Version)]
[assembly: AssemblyProduct("D3Tools")]

internal static class Armory
{
    internal const string Version = "2.9.2";
    internal static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3Watch", "armory");

    // Legacy files removed only on uninstall.
    internal static readonly string[] Files = {
        "assets/heroes.webp", "assets/hunter.webp", "assets/items.webp",
        "style.css", "icons.js", "catalog.js", "model.js", "themes.js",
        "followers.js", "live.js", "overlay.css", "overlay.js", "app.js", "index.html"
    };

    internal static bool IsComplete(Assembly program)
    {
        foreach (string name in new[] { "Armory.json", "GearIcons.png", "Heroes.png", "Hunter.png" })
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
}
