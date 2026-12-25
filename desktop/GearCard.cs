using System;
using System.Text;

internal sealed class GearCard
{
    internal string Title;
    internal int Start;
    internal string[][] Rows;

    internal static GearCard Parse(string url)
    {
        const string prefix = "d3gear:show/";
        if (!url.StartsWith(prefix, StringComparison.Ordinal) || url.Length > 24000)
            throw new FormatException();
        string encoded = url.Substring(prefix.Length).Replace('-', '+').Replace('_', '/');
        encoded = encoded.PadRight((encoded.Length + 3) / 4 * 4, '=');
        string[] lines = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(encoded)).Split('\n');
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
