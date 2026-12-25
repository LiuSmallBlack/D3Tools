using System;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.IO.Compression;

internal sealed class GearCard
{
    internal string Title;
    internal string Actor = "hero";
    internal int Flow;
    internal GearCard[] People;
    internal int InitialActor;
    internal int Start;
    internal int Portrait = -1;
    internal string[][] Rows;
    internal readonly List<string[]> Skills = new List<string[]>();
    internal readonly List<string[]> Cube = new List<string[]>();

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
        if (cards.Length > 404) throw new FormatException();
        // Older links carry only one actor per build.
        if (cards[0].Contains("\t")) {
            var legacy = Array.ConvertAll(cards, ParseCard);
            foreach (GearCard card in legacy) card.People = new[] { card };
            return legacy;
        }
        if (cards.Length < 5) throw new FormatException();
        GearCard[] presets = { ParseCard(cards[1]), ParseCard(cards[2]), ParseCard(cards[3]) };
        var result = new System.Collections.Generic.List<GearCard>();
        for (int i = 4; i < cards.Length; i++) {
            GearCard card = ParseCard(cards[i]);
            if (card.Actor == "hero") {
                if (card.Flow != result.Count) throw new FormatException();
                card.People = new[] { card, presets[0], presets[1], presets[2] };
                card.InitialActor = Array.FindIndex(card.People, x => x.Actor == cards[0]);
                if (card.InitialActor < 0) throw new FormatException();
                result.Add(card);
            } else {
                if (card.Flow < 0 || card.Flow >= result.Count) throw new FormatException();
                int actor = Array.FindIndex(presets, x => x.Actor == card.Actor);
                if (actor < 0) throw new FormatException();
                result[card.Flow].People[actor + 1] = card;
            }
        }
        if (result.Count == 0) throw new FormatException();
        return result.ToArray();
    }

    private static GearCard ParseCard(string text)
    {
        string[] lines = text.Split('\n');
        if (lines.Length < 2 || lines.Length > 29) throw new FormatException();
        string[] header = lines[0].Split('\t');
        int start;
        if ((header.Length != 2 && header.Length != 4 && header.Length != 5) || header[0].Length > 80 || !int.TryParse(header[1], out start)
            || start < 0 || start >= lines.Length - 1) throw new FormatException();
        var card = new GearCard { Title = header[0], Start = start };
        var rows = new List<string[]>();
        for (int i = 0; i < lines.Length - 1; i++) {
            string[] fields = lines[i + 1].Split('\t');
            foreach (string field in fields)
                if (field.Length > 256 || Array.Exists(field.ToCharArray(), char.IsControl)) throw new FormatException();
            if (fields.Length == 3 || fields.Length == 4) {
                if (fields[0] == "S" && card.Skills.Count < 10) card.Skills.Add(fields);
                else if (fields[0] == "C" && card.Cube.Count < 4) card.Cube.Add(fields);
                else throw new FormatException();
                continue;
            }
            if ((fields.Length != 5 && fields.Length != 8) || fields[0].Length > 20 || fields[1].Length > 100)
                throw new FormatException();
            rows.Add(fields);
        }
        if (rows.Count > 14 || start >= rows.Count) throw new FormatException();
        card.Rows = rows.ToArray();
        if (header.Length >= 4) {
            card.Actor = header[2];
            if (!int.TryParse(header[3], out card.Flow)) throw new FormatException();
        }
        if (header.Length == 5 && (!int.TryParse(header[4], out card.Portrait) || card.Portrait < -1 || card.Portrait > 5))
            throw new FormatException();
        return card;
    }
}
