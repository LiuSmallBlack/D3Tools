using System;
using System.Text;
using System.IO;
using System.IO.Compression;

internal sealed class GearCard
{
    internal string Title;
    internal int Start;
    internal string[][] Rows;

    internal static GearCard[] Parse(string url)
    {
        bool compressed = url.StartsWith("d3gear:pack/", StringComparison.Ordinal);
        string prefix = compressed ? "d3gear:pack/" : "d3gear:show/";
        if (!url.StartsWith(prefix, StringComparison.Ordinal) || url.Length > 24000)
            throw new FormatException();
        string encoded = url.Substring(prefix.Length).Replace('-', '+').Replace('_', '/');
        encoded = encoded.PadRight((encoded.Length + 3) / 4 * 4, '=');
        byte[] data = Convert.FromBase64String(encoded);
        if (compressed) {
            using (var input = new GZipStream(new MemoryStream(data), CompressionMode.Decompress))
            using (var output = new MemoryStream()) {
                byte[] chunk = new byte[8192];
                int read;
                while ((read = input.Read(chunk, 0, chunk.Length)) > 0) {
                    if (output.Length + read > 1024 * 1024) throw new FormatException();
                    output.Write(chunk, 0, read);
                }
                data = output.ToArray();
            }
        }
        string text = new UTF8Encoding(false, true).GetString(data);
        string[] cards = text.Split(new[] { "\n\n" }, StringSplitOptions.None);
        if (cards.Length > 200) throw new FormatException();
        return Array.ConvertAll(cards, ParseCard);
    }

    private static GearCard ParseCard(string text)
    {
        string[] lines = text.Split('\n');
        if (lines.Length < 2 || lines.Length > 15) throw new FormatException();
        string[] header = lines[0].Split('\t');
        int start;
        if (header.Length != 2 || header[0].Length > 80 || !int.TryParse(header[1], out start)
            || start < 0 || start >= lines.Length - 1) throw new FormatException();
        var rows = new string[lines.Length - 1][];
        for (int i = 0; i < rows.Length; i++) {
            string[] fields = lines[i + 1].Split('\t');
            if (fields.Length != 5 || fields[0].Length > 20 || fields[1].Length > 100)
                throw new FormatException();
            foreach (string field in fields)
                if (field.Length > 256 || Array.Exists(field.ToCharArray(), char.IsControl)) throw new FormatException();
            rows[i] = fields;
        }
        return new GearCard { Title = header[0], Start = start, Rows = rows };
    }
}
