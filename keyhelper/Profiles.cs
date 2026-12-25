using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace KeyHelper
{
    internal enum StartMode { Toggle = 1, WhileHeld, Once }
    internal enum Strategy { Disabled = 1, Hold, Repeat }

    internal sealed class Binding
    {
        internal string Key;
        internal string Skill = "";
        internal Strategy Mode = Strategy.Disabled;
        internal int Interval = 300;
        internal int Delay;
    }

    internal sealed class Profile
    {
        internal static readonly string[] Defaults = { "1", "2", "3", "4", "LButton", "RButton" };
        internal static readonly string[] Keyboard = "1234567890ABCDEFGHIJKLMNOPQRSTUVWXYZ"
            .Select(c => c.ToString()).ToArray();
        internal static readonly string[] Hotkeys = Enumerable.Range(1, 11).Select(i => "F" + i).ToArray();
        internal string Name = "默认配置";
        internal string Build = "";
        internal string Toggle = "F2";
        internal StartMode Trigger = StartMode.Toggle;
        internal Binding[] Slots = Defaults.Select(key => new Binding { Key = key }).ToArray();

        internal static string BuildName(GearCard card)
        {
            // The overlay prefixes titles with 当前 / 我的 / 模板. Ignore that transient source.
            int split = card.Title.IndexOf(" · ", StringComparison.Ordinal);
            return split < 0 ? card.Title : card.Title.Substring(split + 3);
        }

        internal void ReadSkills(GearCard card)
        {
            if (card == null || card.Actor != "hero" || card.Skills.Count < 6)
                throw new InvalidDataException("请从新版配装工坊打开 Windows 游戏浮层。");
            Build = BuildName(card);
            for (int i = 0; i < 6; i++) {
                string[] row = card.Skills[(i + 2) % 6];
                Slots[i].Skill = row[2] + (row.Length > 3 && row[3] != "" ? " · " + row[3] : "");
            }
        }

        internal void Validate()
        {
            if (String.IsNullOrWhiteSpace(Name) || Name.IndexOfAny("[]\r\n".ToCharArray()) >= 0 ||
                Name.Equals("General", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请输入有效配置名，不能包含方括号或使用 General。");
            if (!Enum.IsDefined(typeof(StartMode), Trigger)) throw new InvalidDataException("无效启动方式。");
            if (!Hotkeys.Contains(Toggle)) throw new InvalidDataException("请选择 F1 到 F11 作为启停键。");
            if (Build.IndexOfAny("\r\n".ToCharArray()) >= 0) throw new InvalidDataException("无效配装名称");
            var used = new HashSet<string>();
            for (int i = 0; i < Slots.Length; i++) {
                Binding slot = Slots[i];
                if (slot.Mode < Strategy.Disabled || slot.Mode > Strategy.Repeat || slot.Skill.IndexOfAny("\r\n".ToCharArray()) >= 0)
                    throw new InvalidDataException("无效技能配置");
                if (i < 4 ? !Keyboard.Contains(slot.Key) : slot.Key != Defaults[i])
                    throw new InvalidDataException("技能键仅支持单个数字或字母。");
                if (slot.Mode != Strategy.Disabled && !used.Add(slot.Key))
                    throw new InvalidDataException("启用的技能不能重复使用同一按键。");
                if (slot.Interval < 20 || slot.Interval > 60000 || slot.Delay < 0 || slot.Delay > 60000)
                    throw new InvalidDataException("间隔范围 20–60000 毫秒，首次延迟范围 0–60000 毫秒。");
            }
        }
    }

    internal static class ProfileStore
    {
        internal static readonly string FileName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3Watch", "keyhelper.ini");

        private static string Value(Dictionary<string,string> section, string key, string fallback)
        {
            string value;
            return section.TryGetValue(key, out value) ? value : fallback;
        }

        private static int Number(Dictionary<string,string> section, string key, int fallback)
        {
            int value;
            if (!Int32.TryParse(Value(section, key, fallback.ToString()), out value))
                throw new InvalidDataException("无效数值 " + key);
            return value;
        }

        internal static List<Profile> Load(string path, out int selected, out int skipped)
        {
            skipped = 0;
            var sections = new Dictionary<string, Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
            var names = new List<string>();
            Dictionary<string,string> current = null;
            string text;
            try { text = File.ReadAllText(path, new UTF8Encoding(false, true)); }
            catch (DecoderFallbackException) { text = File.ReadAllText(path, Encoding.Default); }
            foreach (string raw in text.Split('\n')) {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) {
                    string name = line.Substring(1, line.Length - 2).Trim();
                    current = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    sections.Add(name, current);
                    if (!name.Equals("General", StringComparison.OrdinalIgnoreCase)) names.Add(name);
                } else {
                    int split = line.IndexOf('=');
                    if (split > 0 && current != null) current[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
                }
            }
            if (names.Count == 0) throw new InvalidDataException("文件中没有按键配置。");
            Dictionary<string,string> general;
            if (!sections.TryGetValue("General", out general)) general = new Dictionary<string,string>();
            selected = Math.Max(0, Math.Min(names.Count - 1, Number(general, "activatedprofile", 1) - 1));
            var list = new List<Profile>();
            foreach (string name in names) {
                var section = sections[name];
                var profile = new Profile { Name = name, Build = Value(section, "d3build", ""),
                    Toggle = Value(section, "d3toggle", Value(general, "starthotkey", "F2")).ToUpperInvariant() };
                profile.Trigger = (StartMode)Number(section, "lazymode", 1);
                if (!Profile.Hotkeys.Contains(profile.Toggle)) { profile.Toggle = "F2"; skipped++; }
                for (int i = 0; i < 6; i++) {
                    int n = i + 1;
                    Binding slot = profile.Slots[i];
                    slot.Skill = Value(section, "d3label_" + n, "");
                    if (i < 4) slot.Key = Value(section, "skill_" + n, slot.Key).ToUpperInvariant();
                    int mode = Number(section, "action_" + n, 1);
                    int delay = Number(section, "delay_" + n, 0);
                    slot.Interval = Number(section, "interval_" + n, 300);
                    if (mode < 1 || mode > 3 || delay < 0 || delay > 60000 || slot.Interval < 20 ||
                        slot.Interval > 60000 || (i < 4 && !Profile.Keyboard.Contains(slot.Key))) {
                        skipped++;
                        profile.Slots[i] = new Binding { Key = Profile.Defaults[i], Skill = slot.Skill };
                    } else {
                        slot.Mode = (Strategy)mode;
                        slot.Delay = delay;
                    }
                }
                profile.Validate();
                list.Add(profile);
            }
            return list;
        }

        internal static void Save(string path, List<Profile> profiles, int selected)
        {
            var ini = new StringBuilder("[General]\r\n");
            ini.AppendLine("activatedprofile=" + (selected + 1));
            ini.AppendLine("starthotkey=" + profiles[selected].Toggle);
            foreach (Profile profile in profiles) {
                profile.Validate();
                ini.AppendLine("[" + profile.Name + "]");
                ini.AppendLine("d3build=" + profile.Build);
                ini.AppendLine("d3toggle=" + profile.Toggle);
                ini.AppendLine("lazymode=" + (int)profile.Trigger);
                for (int i = 0; i < 6; i++) {
                    Binding slot = profile.Slots[i];
                    int n = i + 1;
                    if (i < 4) ini.AppendLine("skill_" + n + "=" + slot.Key);
                    ini.AppendLine("action_" + n + "=" + (int)slot.Mode);
                    ini.AppendLine("interval_" + n + "=" + slot.Interval);
                    ini.AppendLine("delay_" + n + "=" + slot.Delay);
                    ini.AppendLine("d3label_" + n + "=" + slot.Skill);
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] data = Encoding.Unicode.GetBytes("\uFEFF" + ini.ToString());
            Armory.WriteFile(path, data);
        }
    }
}
