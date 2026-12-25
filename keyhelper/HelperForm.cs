using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace KeyHelper
{
    internal sealed class HelperForm : Form
    {
        private readonly ComboBox profiles = Choice();
        private readonly ComboBox trigger = Choice();
        private readonly Label usage = new Label();
        private Keys triggerKey;
        private readonly ComboBox hotkey = Choice();
        private readonly TextBox name = new TextBox { MaxLength = 100 };
        private readonly Label build = new Label();
        private readonly Label status = new Label();
        private readonly ComboBox[] keys = new ComboBox[6];
        private readonly ComboBox[] modes = new ComboBox[6];
        private readonly Label[] skills = new Label[6];
        private readonly NumericUpDown[] intervals = new NumericUpDown[6];
        private readonly NumericUpDown[] delays = new NumericUpDown[6];
        private readonly Button enable = new Command { Primary = true };
        private readonly Timer clock = new Timer { Interval = 15 };
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private readonly KeyEngine engine = new KeyEngine(GameInput.Send);
        private readonly System.Threading.EventWaitHandle wake;
        private List<Profile> list = new List<Profile>();
        private int selected;
        private string binding = "", lastBuild = "";
        private bool filling, dirty, registered, ready;
        private long nextCheck;

        internal HelperForm(System.Threading.EventWaitHandle wake)
        {
            this.wake = wake;
            Text = "D3Tools · 按键助手";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Microsoft YaHei UI", 10);
            ForeColor = Theme.Ink;
            BackColor = Theme.Paper;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(836, 588);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            var heading = Caption("按键助手", 22, 12, 150);
            heading.Font = new Font(Font.FontFamily, 16, FontStyle.Bold);
            Place(status, 185, 13, 452, 34);
            Place(enable, 648, 12, 164, 37);
            enable.Click += delegate { Guard(ToggleReady); };
            Place(profiles, 24, 66, 262, 30);
            profiles.SelectionChangeCommitted += delegate {
                int next = profiles.SelectedIndex;
                profiles.SelectedIndex = selected;
                Guard(delegate { if (CanLeave()) SelectProfile(next); });
            };
            ActionButton("新建", 294, 62, 70, delegate { if (CanLeave()) Add(new Profile()); });
            ActionButton("另存为", 370, 62, 84, delegate { Add(Collect()); });
            ActionButton("删除", 460, 62, 70, Delete);
            ActionButton("导入 INI", 536, 62, 91, Import);
            ActionButton("导出 INI", 633, 62, 91, Export);
            ActionButton("保存", 730, 62, 82, SaveCurrent);
            Caption("配置名", 24, 108, 70);
            Place(name, 94, 112, 278, 28);
            Caption("启停键", 389, 108, 69);
            hotkey.Items.AddRange(Profile.Hotkeys);
            Place(hotkey, 455, 112, 90, 28);
            ActionButton("读取浮层配装", 558, 107, 143, ReadBuild);
            ActionButton("解除绑定", 707, 107, 105, delegate { Bind(null); });
            Caption("启动方式", 24, 149, 85);
            trigger.Items.AddRange(new[] { "开关模式", "按住运行", "单次执行" });
            Place(trigger, 110, 152, 132, 30);
            Place(build, 254, 148, 558, 30);
            build.ForeColor = Theme.Accent;
            string[] headers = { "技能位", "技能与符文", "游戏按键", "技能策略", "间隔 (ms)", "首次延迟 (ms)" };
            int[] x = { 24, 108, 362, 467, 586, 700 };
            for (int i = 0; i < x.Length; i++) Caption(headers[i], x[i], 185, 115).ForeColor = Theme.Grey;
            for (int i = 0; i < 6; i++) {
                int y = 225 + 44 * i;
                Caption(i < 4 ? "技能 " + (i + 1) : i == 4 ? "左键" : "右键", x[0], y - 3, 78);
                skills[i] = Caption("", x[1], y - 3, 248);
                keys[i] = Choice();
                if (i < 4) keys[i].Items.AddRange(Profile.Keyboard);
                else keys[i].Items.Add(Profile.Defaults[i]);
                Place(keys[i], x[2], y, 97, 30);
                modes[i] = Choice();
                modes[i].Items.AddRange(new[] { "禁用", "按住", "连点" });
                Place(modes[i], x[3], y, 108, 30);
                intervals[i] = new NumericUpDown { Minimum = 20, Maximum = 60000, Increment = 10 };
                delays[i] = new NumericUpDown { Maximum = 60000, Increment = 10 };
                Place(intervals[i], x[4], y, 102, 30);
                Place(delays[i], x[5], y, 110, 30);
                keys[i].Enabled = i < 4;
                modes[i].SelectedIndexChanged += Changed;
                keys[i].SelectedIndexChanged += Changed;
                intervals[i].ValueChanged += Changed;
                delays[i].ValueChanged += Changed;
            }
            Place(usage, 24, 495, 788, 34);
            usage.ForeColor = Theme.Grey;
            Caption("配装切换时载入已绑定的配置。最小化可继续使用，关闭窗口会停用助手。", 24, 531, 788).ForeColor = Theme.Grey;
            name.TextChanged += Changed;
            hotkey.SelectedIndexChanged += Changed;
            trigger.SelectedIndexChanged += Changed;
            Shown += delegate { Guard(Initialize); };
            clock.Tick += delegate { Guard(Poll); };
            FormClosing += delegate(object sender, FormClosingEventArgs args) {
                try { Disarm(); }
                catch (InvalidOperationException error) { status.Text = error.Message; args.Cancel = true; return; }
                if (args.CloseReason == CloseReason.UserClosing && !CanLeave()) args.Cancel = true;
            };
            FormClosed += delegate { clock.Dispose(); };
        }

        private static ComboBox Choice()
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = false, DropDownHeight = 280 };
        }

        private void Place(Control control, int x, int y, int width, int height)
        {
            control.SetBounds(x, y, width, height);
            var label = control as Label;
            if (label != null) {
                label.AutoEllipsis = true;
                label.UseMnemonic = false;
                label.TextAlign = ContentAlignment.MiddleLeft;
            }
            Controls.Add(control);
        }

        private Label Caption(string text, int x, int y, int width)
        {
            var label = new Label { Text = text };
            Place(label, x, y, width, 34);
            return label;
        }

        private void ActionButton(string text, int x, int y, int width, Action action)
        {
            var button = new Command { Text = text, BackColor = Color.White };
            Place(button, x, y, width, 36);
            button.Click += delegate { Guard(action); };
        }

        private void Guard(Action action)
        {
            try { action(); }
            catch (Exception error) {
                try { Disarm(); } catch (Exception release) { status.Text = release.Message; return; }
                status.ForeColor = Color.Firebrick;
                status.Text = error.Message;
            }
        }

        private void Initialize()
        {
            int skipped = 0;
            string warning = null;
            if (File.Exists(ProfileStore.FileName)) {
                try { list = ProfileStore.Load(ProfileStore.FileName, out selected, out skipped); }
                catch (Exception error) {
                    File.Copy(ProfileStore.FileName, ProfileStore.FileName + "." + Guid.NewGuid().ToString("N") + ".bak");
                    warning = "已备份无法读取的配置 · " + error.Message;
                    selected = 0;
                }
            }
            if (list.Count == 0) list.Add(new Profile());
            lastBuild = OverlayLink.Read();
            GearCard current = OverlayLink.Decode(lastBuild);
            if (current != null) {
                int match = list.FindIndex(p => p.Build == Profile.BuildName(current));
                if (match >= 0) {
                    selected = match;
                    list[match].ReadSkills(current);
                }
            }
            SelectProfile(selected);
            if (skipped > 0) status.Text = "已重置不支持的设置，请核对后再启用。";
            if (warning != null) status.Text = warning;
            clock.Start();
        }

        private void Changed(object sender, EventArgs args)
        {
            if (filling) return;
            Disarm();
            dirty = true;
            status.Text = "有未保存的修改";
            UpdateFields();
        }

        private void UpdateFields()
        {
            var mode = (StartMode)(trigger.SelectedIndex + 1);
            string key = hotkey.Text;
            if (mode == StartMode.WhileHeld)
                usage.Text = "按住 " + key + " 执行整套配置，松开停止并释放持续按住的技能，取消未到时间的技能。";
            else if (mode == StartMode.Once)
                usage.Text = "按一次 " + key + " 按首次延迟依次触发，每个启用的技能只点按一次。再次按键可取消未执行的技能。";
            else usage.Text = "按 " + key + " 启动，再按一次停止。切出游戏或按 Enter、Tab、Esc 会停止。";
            build.Text = binding.Length == 0 ? "未绑定配装 · 打开 Windows 游戏浮层后可读取六个技能位" : "绑定配装   " + binding;
            for (int i = 0; i < 6; i++) {
                intervals[i].Enabled = mode != StartMode.Once && modes[i].SelectedIndex == 2;
                delays[i].Enabled = modes[i].SelectedIndex > 0;
            }
        }

        private bool CanLeave()
        {
            return !dirty || MessageBox.Show(this, "放弃当前未保存的修改？", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        private void SelectProfile(int next)
        {
            Disarm();
            selected = next;
            Profile profile = list[next];
            filling = true;
            profiles.Items.Clear();
            foreach (var p in list) profiles.Items.Add(p.Name);
            profiles.SelectedIndex = next;
            name.Text = profile.Name;
            hotkey.SelectedItem = profile.Toggle;
            trigger.SelectedIndex = (int)profile.Trigger - 1;
            binding = profile.Build;
            for (int i = 0; i < 6; i++) {
                Binding slot = profile.Slots[i];
                keys[i].SelectedItem = slot.Key;
                modes[i].SelectedIndex = (int)slot.Mode - 1;
                intervals[i].Value = slot.Interval;
                delays[i].Value = slot.Delay;
                skills[i].Text = slot.Skill;
            }
            filling = dirty = false;
            UpdateFields();
        }

        private Profile Collect()
        {
            var profile = new Profile { Name = name.Text.Trim(), Toggle = hotkey.Text, Build = binding,
                Trigger = (StartMode)(trigger.SelectedIndex + 1) };
            for (int i = 0; i < 6; i++) {
                profile.Slots[i] = new Binding { Key = keys[i].Text, Skill = skills[i].Text,
                    Mode = (Strategy)(modes[i].SelectedIndex + 1), Interval = (int)intervals[i].Value, Delay = (int)delays[i].Value };
            }
            profile.Validate();
            return profile;
        }

        private void Commit(List<Profile> next, int current)
        {
            ProfileStore.Save(ProfileStore.FileName, next, current);
            list = next;
            SelectProfile(current);
        }

        private void SaveCurrent()
        {
            var next = new List<Profile>(list);
            next[selected] = Collect();
            if (next.Any(p => p != next[selected] && String.Equals(p.Name, next[selected].Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("配置名已存在，请换一个名称。");
            if (binding != "" && next.Any(p => p != next[selected] && p.Build == binding))
                throw new InvalidDataException("该配装已绑定其他配置，请先解除原绑定。");
            Commit(next, selected);
            status.Text = "已保存 · 快捷键未启用";
        }

        private static void UniqueName(Profile profile, List<Profile> existing)
        {
            string original = profile.Name;
            int n = 2;
            while (existing.Any(p => String.Equals(p.Name, profile.Name, StringComparison.OrdinalIgnoreCase)))
                profile.Name = original + " (" + n++ + ")";
            if (profile.Build.Length > 0 && existing.Any(p => p.Build == profile.Build)) profile.Build = "";
        }

        private void Add(Profile profile)
        {
            UniqueName(profile, list);
            var next = new List<Profile>(list) { profile };
            Commit(next, next.Count - 1);
        }

        private void Delete()
        {
            if (MessageBox.Show(this, "删除配置「" + list[selected].Name + "」？", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            var next = new List<Profile>(list);
            next.RemoveAt(selected);
            if (next.Count == 0) next.Add(new Profile());
            Commit(next, Math.Min(selected, next.Count - 1));
        }

        private void Bind(GearCard card)
        {
            var profile = Collect();
            if (card != null) profile.ReadSkills(card);
            binding = card == null ? "" : profile.Build;
            for (int i = 0; i < 6; i++) skills[i].Text = card == null ? "" : profile.Slots[i].Skill;
            Changed(this, EventArgs.Empty);
        }

        private void ReadBuild()
        {
            lastBuild = OverlayLink.Read();
            var card = OverlayLink.Decode(lastBuild);
            if (card == null) throw new InvalidDataException("请先从配装工坊打开 Windows 游戏浮层。");
            Bind(card);
        }

        private void Import()
        {
            if (!CanLeave()) return;
            using (var file = new OpenFileDialog { Filter = "按键配置 (*.ini)|*.ini" }) {
                if (file.ShowDialog(this) != DialogResult.OK) return;
                int active, skipped;
                var incoming = ProfileStore.Load(file.FileName, out active, out skipped);
                int first = list.Count;
                var next = new List<Profile>(list);
                foreach (var p in incoming) { UniqueName(p, next); next.Add(p); }
                Commit(next, first + active);
                status.Text = "已导入 " + incoming.Count + " 套 · 已重置 " + skipped + " 项不支持的设置";
            }
        }

        private void Export()
        {
            using (var file = new SaveFileDialog { Filter = "按键配置 (*.ini)|*.ini", FileName = "D3Tools-keys.ini" }) {
                if (file.ShowDialog(this) != DialogResult.OK) return;
                SaveCurrent();
                ProfileStore.Save(file.FileName, list, selected);
                status.Text = "已导出全部配置";
            }
        }

        private void SetState(string message, string overlay)
        {
            status.Text = message;
            status.ForeColor = engine.Running ? Theme.Green : Theme.Ink;
            enable.Text = ready ? "停用快捷键" : "启用快捷键";
            OverlayLink.Status(overlay);
        }

        private void Disarm()
        {
            ready = false;
            if (registered) GameInput.UnregisterHotKey(Handle, 21);
            registered = false;
            engine.Stop();
            SetState("快捷键未启用", "按键助手");
        }

        private void ToggleReady()
        {
            if (ready) { Disarm(); return; }
            SaveCurrent();
            Arm();
        }

        private void Arm()
        {
            Profile profile = list[selected];
            if (profile.Slots.All(s => s.Mode == Strategy.Disabled)) throw new InvalidDataException("请先为至少一个技能选择按住或连点。");
            triggerKey = (Keys)Enum.Parse(typeof(Keys), profile.Toggle);
            ready = true;
            SetState("已就绪 · 暗黑 III · " + profile.Toggle + " · " + trigger.Text, profile.Toggle + " 待命");
        }

        private void Poll()
        {
            if (elapsed.ElapsedMilliseconds >= nextCheck || engine.Running) {
                nextCheck = elapsed.ElapsedMilliseconds + 250;
                if (wake.WaitOne(0)) { WindowState = FormWindowState.Normal; Activate(); }
                string data = OverlayLink.Read();
                if (data != lastBuild) {
                    lastBuild = data;
                    var card = OverlayLink.Decode(data);
                    if (card != null) {
                        int match = list.FindIndex(p => p.Build == Profile.BuildName(card));
                        bool wasReady = ready;
                        Disarm();
                        if (dirty) status.Text = "配装已切换，请先保存修改";
                        else if (match < 0) status.Text = "新配装尚未绑定";
                        else {
                            list[match].ReadSkills(card);
                            SelectProfile(match);
                            if (wasReady) Arm();
                            else status.Text = "已载入 " + list[match].Name;
                        }
                    }
                }
            }
            if (!ready) { engine.Stop(); return; }
            bool focused = GameInput.InGame();
            if (!focused && registered) {
                GameInput.UnregisterHotKey(Handle, 21);
                registered = false;
            }
            if (focused && !registered) {
                // MOD_NOREPEAT keeps a held trigger from restarting a stopped run.
                registered = GameInput.RegisterHotKey(Handle, 21, 0x4000, triggerKey);
                if (!registered) throw new InvalidOperationException("启停键已被占用，请换一个功能键。");
            }
            if (engine.Running) {
                engine.Tick(elapsed.ElapsedMilliseconds, focused && !GameInput.InterruptRequested(),
                    GameInput.IsDown(triggerKey));
                if (!engine.Running) Standby();
            }
        }

        private void Standby()
        {
            engine.Stop();
            string key = list[selected].Toggle;
            SetState("已停止 · " + key + " 重新开始", key + " 待命");
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x312 && message.WParam.ToInt32() == 21 && registered && ready) {
                Guard(delegate {
                    Profile profile = list[selected];
                    // A fast release and new press can land between two timer ticks.
                    if (engine.Running && profile.Trigger != StartMode.WhileHeld) Standby();
                    else if (GameInput.InGame() && !GameInput.InterruptRequested()) {
                        long now = elapsed.ElapsedMilliseconds;
                        engine.Start(profile, now);
                        engine.Tick(now, true, GameInput.IsDown(triggerKey));
                        if (engine.Running) SetState(trigger.Text + " · " + profile.Name, profile.Toggle + " 运行中");
                        else Standby();
                    }
                });
                return;
            }
            base.WndProc(ref message);
        }
    }
}
