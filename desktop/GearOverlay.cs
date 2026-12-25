using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualBasic.ApplicationServices;

// Each subsequent protocol launch updates the open card, retaining its position and opacity.
internal sealed class OverlayApp : WindowsFormsApplicationBase
{
    private readonly GearCard[] initial;

    internal OverlayApp(GearCard[] card)
    {
        initial = card;
        IsSingleInstance = true;
    }

    protected override void OnCreateMainForm()
    {
        MainForm = new GearOverlay(initial);
    }

    protected override void OnStartupNextInstance(StartupNextInstanceEventArgs args)
    {
        args.BringToForeground = false;
        if (args.CommandLine.Count == 1)
            ((GearOverlay)MainForm).Display(GearCard.Parse(args.CommandLine[0]));
    }
}

internal sealed class GearOverlay : Form
{
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, Keys key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr window, int index, int value);

    private const int ExtendedStyle = -20, Transparent = 0x20, HotKey = 0x0312;
    private readonly Timer helperTimer = new Timer { Interval = 400 };
    private readonly Button helper = new Button();
    private readonly Label title = new Label();
    private readonly Bitmap heroes = LoadArt("Heroes.png");
    private readonly Bitmap hunter = LoadArt("Hunter.png");
    private int portrait = -2;
    private readonly Panel details = new Panel { AutoScroll = true };
    private readonly Button[] tabs = { new Button(), new Button(), new Button() };
    private readonly Button[] gear = new Button[14];
    private readonly ToolTip tooltip = new ToolTip();
    private readonly ImageList icons = new ImageList();
    private int view;
    private bool viewKey;
    private readonly Label hint = new Label();
    private readonly TrackBar opacity = new TrackBar();
    private readonly Button pin = new Button();
    private readonly ComboBox actor = new ComboBox();
    private readonly ComboBox flow = new ComboBox();
    private GearCard[] cards;
    private GearCard card;
    private int index;
    private bool locked, arrows, flowKeys, actorKey;
    private Point dragStart;

    internal GearOverlay(GearCard[] initial)
    {
        Text = "D3Tools · 游戏浮层";
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Color.FromArgb(22, 22, 22);
        ForeColor = Color.WhiteSmoke;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        Opacity = 0.88;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(492, 666);
        AutoScaleMode = AutoScaleMode.None;
        AddLabel(title, 13, 4, 300, 34, Color.Silver);
        title.Cursor = Cursors.SizeAll;
        title.MouseDown += delegate { dragStart = PointToClient(Cursor.Position); };
        title.MouseMove += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left)
                Location = new Point(Cursor.Position.X - dragStart.X, Cursor.Position.Y - dragStart.Y);
        };
        AddButton(helper, "按键助手", 317, 5, 119, KeyHelper.OverlayLink.Open);
        helperTimer.Tick += delegate {
            try { helper.Text = KeyHelper.OverlayLink.Status(); }
            catch (Exception) { helper.Text = "按键助手"; }
        };
        helperTimer.Start();
        AddButton(new Button(), "×", 444, 5, 38, delegate { Close(); });
        flow.SetBounds(10, 44, 300, 30);
        flow.DropDownStyle = ComboBoxStyle.DropDownList;
        flow.DropDownWidth = 490;
        flow.AccessibleName = "切换流派";
        flow.SelectedIndexChanged += delegate {
            if (flow.SelectedIndex < 0) return;
            GearCard build = cards[flow.SelectedIndex];
            int previous = card == null ? build.InitialActor : actor.SelectedIndex;
            actor.Items.Clear();
            foreach (GearCard person in build.People)
                actor.Items.Add(person == build ? "角色" : person.Title);
            actor.SelectedIndex = previous;
            try { KeyHelper.OverlayLink.Publish(build); }
            catch (Exception error) { tooltip.SetToolTip(helper, error.Message); }
        };
        Controls.Add(flow);
        actor.SetBounds(316, 44, 166, 30);
        actor.DropDownStyle = ComboBoxStyle.DropDownList;
        actor.AccessibleName = "角色与随从";
        actor.SelectedIndexChanged += delegate {
            if (actor.SelectedIndex < 0) return;
            string part = card == null ? null : card.Rows[index][0];
            card = cards[flow.SelectedIndex].People[actor.SelectedIndex];
            index = Array.FindIndex(card.Rows, row => row[0] == part);
            if (index < 0) index = card.Start;
            RenderCard();
        };
        Controls.Add(actor);
        LoadIcons();
        string[] names = { "词条", "技能", "萃取" };
        for (int i = 0; i < tabs.Length; i++) {
            int page = i;
            AddButton(tabs[i], names[i], 111 + i * 91, 83, 88, delegate { view = page; RenderDetails(); });
        }
        details.SetBounds(111, 122, 270, 438);
        Controls.Add(details);
        AddLabel(hint, 12, 610, 460, 48, Color.WhiteSmoke);
        hint.Font = new Font(Font.FontFamily, 9);
        AddButton(pin, "鼠标穿透", 12, 573, 108, delegate { ToggleLock(); });
        opacity.Left = 132;
        opacity.Top = 577;
        opacity.Width = 344;
        opacity.Maximum = 100;
        opacity.Minimum = 35;
        opacity.Value = 88;
        opacity.TickStyle = TickStyle.None;
        opacity.AccessibleName = "不透明度";
        opacity.ValueChanged += delegate { Opacity = opacity.Value / 100.0; };
        Controls.Add(opacity);
        Display(initial);
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - 18, area.Top + Math.Max(0, Math.Min(40, area.Height - Height)));
    }

    private void AddLabel(Label label, int x, int y, int width, int height, Color color)
    {
        label.SetBounds(x, y, width, height);
        label.UseMnemonic = false;
        label.AutoEllipsis = true;
        label.ForeColor = color;
        label.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(label);
    }

    private void AddButton(Button button, string text, int x, int y, int width, EventHandler click)
    {
        button.Text = text;
        button.SetBounds(x, y, width, 31);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = Color.Gray;
        button.Click += click;
        Controls.Add(button);
    }

    internal void Display(GearCard[] next)
    {
        cards = next;
        card = null;
        flow.BeginUpdate();
        flow.Items.Clear();
        foreach (GearCard build in cards) flow.Items.Add(build.Title);
        flow.SelectedIndex = 0;
        flow.EndUpdate();
    }

    internal static Bitmap LoadArt(string name)
    {
        using (var stream = typeof(GearOverlay).Assembly.GetManifestResourceStream(name))
        using (var source = new Bitmap(stream))
        using (var attributes = new ImageAttributes()) {
            // Convert once when loading, keeping alpha and the original sprite coordinates.
            attributes.SetColorMatrix(new ColorMatrix(new[] {
                new[] { .299f, .299f, .299f, 0f, 0f },
                new[] { .587f, .587f, .587f, 0f, 0f },
                new[] { .114f, .114f, .114f, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { 0f, 0f, 0f, 0f, 1f }
            }));
            var result = new Bitmap(source.Width, source.Height);
            using (var g = Graphics.FromImage(result))
                g.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
            return result;
        }
    }

    private void UpdatePortrait()
    {
        if (portrait == card.Portrait) return;
        portrait = card.Portrait;
        var background = new Bitmap(details.Width, details.Height);
        using (Graphics g = Graphics.FromImage(background))
        using (var shade = new SolidBrush(Color.FromArgb(190, 10, 10, 10))) {
            if (portrait == -1) g.DrawImage(hunter, details.ClientRectangle);
            else {
                int w = heroes.Width / 3, h = heroes.Height / 2;
                var source = new Rectangle(portrait % 3 * w, portrait / 3 * h, w, h);
                g.DrawImage(heroes, details.ClientRectangle, source, GraphicsUnit.Pixel);
            }
            g.FillRectangle(shade, details.ClientRectangle);
        }
        Image old = details.BackgroundImage;
        details.BackgroundImage = background;
        if (old != null) old.Dispose();
    }

    private void LoadIcons()
    {
        icons.ImageSize = new Size(31, 31);
        icons.ColorDepth = ColorDepth.Depth32Bit;
        using (var sheet = LoadArt("GearIcons.png")) {
            for (int i = 0; i < 25; i++) {
                var source = new Rectangle(i % 5 * 60, i / 5 * 60, 60, 60);
                icons.Images.Add(sheet.Clone(source, sheet.PixelFormat));
            }
        }
        for (int i = 0; i < gear.Length; i++) {
            int part = i;
            var button = new Button { ImageList = icons, ImageAlign = ContentAlignment.TopLeft,
                Font = new Font(Font.FontFamily, 8.5f), UseMnemonic = false, Padding = Padding.Empty };
            AddButton(button, "", 0, 0, 66, delegate { index = part; MoveSlot(0); });
            button.Paint += delegate(object sender, PaintEventArgs e) {
                bool active = view == 0 && index == part;
                if (card == null || part >= card.Rows.Length) return;
                string[] row = card.Rows[part];
                string quality = Quality(row);
                string name = row[1] == "空位" ? row[0] + " · 空" : row[1];
                Theme.Draw(e.Graphics, name, button.Font, Color.White,
                    new Rectangle(4, button.Height - 26, button.Width - 8, 22), true);
                Theme.Draw(e.Graphics, (active ? "▶ " : "") + quality, button.Font, Color.White,
                    new Rectangle(37, 5, button.Width - 41, 26), true);
            };
            gear[i] = button;
        }
    }

    private static string Quality(string[] row)
    {
        if (row.Length < 8) return "";
        switch (row[7]) {
            case "set": return "套装";
            case "eth": return "无形";
            case "leg": return "传奇";
            default: return "";
        }
    }

    private void RenderCard()
    {
        UpdatePortrait();
        int[][] rails = { new[] { 0, 1, 2, 3, 9, 11, 13 }, new[] { 8, 4, 5, 6, 10, 12, 7 } };
        foreach (Button button in gear) button.Visible = false;
        for (int side = 0; side < rails.Length; side++) {
            var indices = new System.Collections.Generic.List<int>();
            foreach (int part in rails[side]) {
                for (int i = 0; i < card.Rows.Length; i++) {
                    string[] row = card.Rows[i];
                    int id = row[0] == "专属物品" ? 13 : i;
                    if (row.Length == 8 && !int.TryParse(row[5], out id)) continue;
                    if (part == id) indices.Add(i);
                }
            }
            for (int n = 0; n < indices.Count; n++) {
                int i = indices[n];
                string[] row = card.Rows[i];
                Button button = gear[i];
                button.SetBounds(side == 0 ? 9 : 387, 82 + n * 481 / indices.Count, 96, 481 / indices.Count - 3);
                button.AccessibleName = row[0] + " · " + Quality(row) + " " + row[1];
                tooltip.SetToolTip(button, button.AccessibleName);
                int sprite;
                button.ImageIndex = row.Length == 8 && int.TryParse(row[6], out sprite) && sprite >= 0 && sprite < 25 ? sprite : -1;
                button.Visible = true;
            }
        }
        RenderDetails();
    }

    private void MoveSlot(int step)
    {
        index = (index + step + card.Rows.Length) % card.Rows.Length;
        view = 0;
        RenderDetails();
    }

    private void AddLine(string text, int x, int y, int width, Color color)
    {
        var label = new Label { Text = text, UseMnemonic = false, ForeColor = color, BackColor = Color.Transparent };
        int height = TextRenderer.MeasureText(text, Font, new Size(width, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        label.SetBounds(x + 8, y, width, height + 3);
        details.Controls.Add(label);
    }

    private void RenderDetails()
    {
        title.Text = "流派 " + (flow.SelectedIndex + 1) + " / " + cards.Length + "    " + cards[flow.SelectedIndex].Title;
        for (int i = 0; i < gear.Length; i++) {
            bool active = view == 0 && i == index;
            gear[i].FlatAppearance.BorderColor = active ? Color.White : Color.Gray;
            gear[i].FlatAppearance.BorderSize = active ? 3 : 1;
            gear[i].BackColor = active ? Color.FromArgb(68, 68, 68) : BackColor;
            gear[i].ForeColor = Color.White;
            gear[i].Invalidate();
        }
        for (int i = 0; i < tabs.Length; i++) {
            tabs[i].FlatAppearance.BorderSize = i == view ? 3 : 1;
            tabs[i].BackColor = i == view ? Color.White : BackColor;
            tabs[i].ForeColor = i == view ? Color.Black : Color.WhiteSmoke;
        }
        details.SuspendLayout();
        details.AutoScrollPosition = Point.Empty;
        while (details.Controls.Count > 0) details.Controls[0].Dispose();
        int y = 5;
        if (view == 0) {
            string[] row = card.Rows[index];
            string quality = Quality(row);
            AddLine(quality == "" ? row[1] : quality + " · " + row[1], 3, y + 8, 243, Color.WhiteSmoke);
            y = details.Controls[0].Bottom + 12;
            string[] names = { "主要", "次要", "备选" };
            string[][] groups = new string[3][];
            int count = 0;
            for (int i = 0; i < 3; i++) {
                groups[i] = row[i + 2].Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries);
                count += groups[i].Length;
            }
            if (count == 0) AddLine("未选择词条", 3, y, 240, Color.Silver);
            int stride = (details.Height - y - 8) / Math.Max(count, 1);
            for (int i = 0; i < 3; i++) {
                if (groups[i].Length == 0) continue;
                int top = y;
                foreach (string stat in groups[i]) {
                    AddLine(stat, 60, y, 185, ForeColor);
                    Control label = details.Controls[details.Controls.Count - 1];
                    int space = Math.Max(stride, label.Height + 3);
                    label.Top += (space - label.Height) / 2;
                    y += space;
                }
                AddLine(names[i], 3, (top + y - Font.Height) / 2, 52, Color.White);
            }
        } else {
            var lines = view == 1 ? card.Skills : cards[flow.SelectedIndex].Cube;
            if (view == 2) {
                AddLine("角色 · 卡奈魔盒", 3, y, 240, Color.WhiteSmoke);
                y += 34;
            }
            if (lines.Count == 0) AddLine("请刷新配装工坊后重新打开浮层", 3, y, 240, Color.Silver);
            int stride = (details.Height - y) / Math.Max(1, lines.Count);
            foreach (string[] line in lines) {
                int top = y;
                if (view == 2 || card != cards[flow.SelectedIndex]) y += Math.Max(0, (stride - 44) / 2);
                AddLine(line[1], 3, y, 75, Color.WhiteSmoke);
                AddLine(line[2], 81, y, 163, ForeColor);
                y = details.Controls[details.Controls.Count - 1].Bottom;
                if (line.Length > 3 && line[3].Length > 0) {
                    AddLine(line[3], 81, y, 163, Color.Gainsboro);
                    y = details.Controls[details.Controls.Count - 1].Bottom;
                }
                y = Math.Max(y + 2, top + stride);
            }
        }
        details.ResumeLayout(true);
    }

    protected override void OnShown(EventArgs args)
    {
        base.OnShown(args);
        const uint ctrlAlt = 3;
        pin.Enabled = RegisterHotKey(Handle, 1, ctrlAlt | 0x4000, Keys.L);
        arrows = RegisterHotKey(Handle, 2, ctrlAlt, Keys.Left) && RegisterHotKey(Handle, 3, ctrlAlt, Keys.Right);
        if (!arrows) UnregisterHotKey(Handle, 2);
        viewKey = RegisterHotKey(Handle, 7, ctrlAlt, Keys.V);
        actorKey = RegisterHotKey(Handle, 6, ctrlAlt, Keys.F);
        flowKeys = RegisterHotKey(Handle, 4, ctrlAlt, Keys.Up) && RegisterHotKey(Handle, 5, ctrlAlt, Keys.Down);
        if (!flowKeys) UnregisterHotKey(Handle, 4);
        UpdateHint();
    }

    private void UpdateHint()
    {
        hint.Text = (flowKeys ? "Ctrl+Alt+↑/↓ 流派" : "流派键已占用") +
            (actorKey ? "   ·   F 随从" : "   ·   F 已占用") + (viewKey ? "   ·   V 切页\n" : "   ·   V 已占用\n") + (arrows ? "Ctrl+Alt+←/→ 切换" : "切换键已占用") + "   ·   " +
            (pin.Enabled ? "Ctrl+Alt+L " + (locked ? "解锁" : "穿透") : "穿透键已占用");
    }

    private void ToggleLock()
    {
        if (!pin.Enabled) return;
        int style = GetWindowLong(Handle, ExtendedStyle);
        // Layered windows pass mouse events through even at 100% slider position.
        if (!locked && Opacity == 1) Opacity = 0.99;
        SetWindowLong(Handle, ExtendedStyle, locked ? style & ~Transparent : style | Transparent);
        locked = !locked;
        if (!locked) Opacity = opacity.Value / 100.0;
        pin.Text = locked ? "穿透中" : "鼠标穿透";
        UpdateHint();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == HotKey) {
            int id = message.WParam.ToInt32();
            if (id == 1) ToggleLock();
            else if (id == 7 && viewKey) { view = (view + 1) % 3; RenderDetails(); }
            else if (id == 6 && actorKey)
                actor.SelectedIndex = (actor.SelectedIndex + 1) % actor.Items.Count;
            else if (id >= 4 && flowKeys)
                flow.SelectedIndex = (flow.SelectedIndex + (id == 4 ? -1 : 1) + cards.Length) % cards.Length;
            else if (arrows) MoveSlot(id == 2 ? -1 : 1);
            return;
        }
        base.WndProc(ref message);
    }

    protected override void OnFormClosed(FormClosedEventArgs args)
    {
        for (int id = 1; id <= 7; id++) UnregisterHotKey(Handle, id);
        helperTimer.Dispose();
        heroes.Dispose();
        hunter.Dispose();
        if (details.BackgroundImage != null) details.BackgroundImage.Dispose();
        tooltip.Dispose();
        icons.Dispose();
        base.OnFormClosed(args);
    }
}
