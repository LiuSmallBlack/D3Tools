using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using Words = System.Collections.Generic.Dictionary<string,string>;

// Field names match version 1 JSON backups shared with the other clients.
public class Roll {
    public string id;
    public List<string> must, alt;
    public Roll() { id = ""; must = new List<string>(); alt = new List<string>(); }
}
public class Companion {
    public string hero, mode;
    public int[] skills;
    public Roll[] gear;
}
public class Upload {
    public string player, theme;
    public long captured;
    public string[] items;
    public string[][] observed;
}
public class Plan {
    public string id, hero, name, theme, custom, notes, seasonNote, profile;
    public int template;
    public Roll[] gear;
    public string[] cube, gems, passive;
    public string[][] active;
    public Words special;
    public Companion follower;
    public Upload upload;
}
public class Backup {
    public int version;
    public List<Plan> builds;
}
public class Skill { public string name; public Words runes; }
public class Hero {
    public Dictionary<string,Skill> skills;
    public Words passive;
    public string[] powers;
}
public class Follower { public string[] skills, relics; }
public class Equipment {
    public string name, effect, type, slot;
    public int icon, category;
    public bool eth, set, power;
    internal string Quality { get { return eth ? "无形" : set ? "套装" : "传奇"; } }
    public string[] heroes;
    public Dictionary<string,int[]> wearable;
    public Dictionary<string,string[]> options;
}
public class Stat { public string name, group; public bool secondary; }

internal static class Json {
    static DataContractJsonSerializer Codec<T>() {
        return new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings {
            UseSimpleDictionaryFormat = true, MaxItemsInObjectGraph = 4000000
        });
    }
    internal static T Read<T>(Stream stream) { return (T)Codec<T>().ReadObject(stream); }
    internal static T Parse<T>(byte[] bytes) {
        using (var stream = new MemoryStream(bytes)) return Read<T>(stream);
    }
    internal static byte[] Encode<T>(T value) {
        using (var stream = new MemoryStream()) {
            Codec<T>().WriteObject(stream, value);
            return stream.ToArray();
        }
    }
    internal static T Copy<T>(T value) { return Parse<T>(Encode(value)); }
}

public class Library {
    public Dictionary<string,Plan[]> variants;
    public Dictionary<string,string[]> themes, shardPowers;
    public Dictionary<string,Hero> heroes;
    public Dictionary<string,Follower> followers;
    public Dictionary<string,Equipment> items;
    public Dictionary<string,Stat> stats;
    public Dictionary<string,int> portraits;
    public Words names, followerModes;
    public string[] slots, gems, primaryShards, weaponShards, streaks;
    public string[][][][] priority;
    public Companion[] presets;
    public Plan[] examples;

    internal static Library Load() {
        using (var source = typeof(Library).Assembly.GetManifestResourceStream("Armory.json"))
            return Json.Read<Library>(source);
    }
    internal string Item(string key) { return key == "" ? "空位" : items[key].name; }
    internal string Season(Plan p) { return p.theme == "custom" ? p.custom : themes[p.theme][0]; }
    internal bool Fits(string hero, Roll[] gear, int index, string key, string theme) {
        Equipment item;
        if (!items.TryGetValue(key, out item) || !item.wearable[hero].Contains(index)) return false;
        if (item.eth && theme != "ether") return false;
        if (index != 12 || followers.ContainsKey(hero)) return true;
        Equipment main;
        if (!items.TryGetValue(gear[11].id, out main)) return true;
        if (gear[11].id == key) return false;
        if (main.slot == "twohand") return (hero == "demonhunter" && item.type == "quiver") ||
            (hero == "crusader" && item.slot == "offhand");
        return hero != "demonhunter" || item.slot != "onehand" || main.type == "handcrossbow" || main.type == "repeatingcrossbow";
    }
    internal string Alternate(Plan p, Roll roll, int index, string key, bool companion) {
        Stat stat = stats[key];
        string target = roll.must.FirstOrDefault(k => stats[k].group == stat.group);
        if (target == null && !companion) {
            var matches = roll.must.Where(k => stats[k].secondary == stat.secondary &&
                priority[p.template][index].Any(row => row.Contains(key) && row.Contains(k))).ToArray();
            if (matches.Length == 1) target = matches[0];
        }
        if (target == null) return stat.name + (stat.secondary ? "（次要自选）" : "（主要自选）");
        return stats[target].name + (stats[target].secondary == stat.secondary ? " → " : " 互斥 ") + stat.name;
    }
    bool ValidGear(Roll[] gear, string hero, bool companion) {
        if (gear.Length != (companion ? 14 : 13)) return false;
        for (int i = 0; i < gear.Length; i++) {
            var r = gear[i];
            if (r.id != "" && (!items.ContainsKey(r.id) || (companion && !Fits(hero,gear,i,r.id,"normal")))) return false;
            if (!r.must.Concat(r.alt).All(k => stats.ContainsKey(k) && (!companion ||
                (r.id != "" && items[r.id].options[hero].Contains(k))))) return false;
        }
        return true;
    }
    internal bool Valid(Plan p) {
        if (!themes.ContainsKey(p.theme) || string.IsNullOrWhiteSpace(p.name) || p.custom == null ||
            p.notes == null || p.seasonNote == null || p.special == null || p.special.Values.Contains(null) ||
            variants[p.theme][p.template].hero != p.hero || !ValidGear(p.gear,p.hero,false)) return false;
        var h = heroes[p.hero];
        var f = p.follower;
        if (f != null && (!followers.ContainsKey(f.hero) || !followerModes.ContainsKey(f.mode) ||
            f.skills.Length != 4 || f.skills.Where((k,i) => k < 0 || k/2 != i).Any() || !ValidGear(f.gear,f.hero,true))) return false;
        return p.cube.Length == (p.theme == "shadow" ? 4 : 3) && p.cube.All(k => k == "" || items.ContainsKey(k)) &&
            p.gems.Length == 3 && p.gems.All(k => k == "" || gems.Contains(k)) && p.passive.Length == 4 &&
            p.passive.All(k => k == "" || h.passive.ContainsKey(k)) && p.active.Length == 6 &&
            p.active.All(pair => pair.Length == 2 && (pair[0] == "" ? pair[1] == "" : h.skills.ContainsKey(pair[0]) &&
                (pair[1] == "" || h.skills[pair[0]].runes.ContainsKey(pair[1]))));
    }
    internal List<Plan> Restore(string path) {
        using (var input = File.OpenRead(path)) {
            if (input.Length > 32000000) throw new InvalidDataException("备份过大。");
            var data = Json.Read<Backup>(input);
            if (data.version != 1 || !data.builds.All(Valid)) throw new InvalidDataException("配装格式或内容无效。");
            return data.builds;
        }
    }
    internal static void Save(string path, List<Plan> plans) {
        var bytes = Json.Encode(new Backup { version = 1, builds = plans });
        if (bytes.Length > 32000000) throw new InvalidDataException("配装库超过 32 MB，请分批备份。");
        Armory.WriteFile(path, bytes);
    }
}
