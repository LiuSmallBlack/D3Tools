using System;
using System.Drawing;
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
    private readonly Label title = new Label();
    private readonly Label slot = new Label();
    private readonly Label hint = new Label();
    private readonly Label item = new Label();
    private readonly Label[] groups = { new Label(), new Label(), new Label() };
    private readonly TrackBar opacity = new TrackBar();
    private readonly Button pin = new Button();
    private readonly ComboBox actor = new ComboBox();
    private readonly Label[] categories = { new Label(), new Label(), new Label() };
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
        BackColor = Color.FromArgb(22, 22, 26);
        ForeColor = Color.WhiteSmoke;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        Opacity = 0.88;
        StartPosition = FormStartPosition.Manual;
        Width = 358;
        AutoScaleMode = AutoScaleMode.None;
        AddLabel(title, 13, 4, 296, 34, Color.Silver);
        title.Cursor = Cursors.SizeAll;
        title.MouseDown += delegate { dragStart = PointToClient(Cursor.Position); };
        title.MouseMove += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left)
                Location = new Point(Cursor.Position.X - dragStart.X, Cursor.Position.Y - dragStart.Y);
        };
        AddButton(new Button(), "×", 310, 5, 38, delegate { Close(); });
        flow.SetBounds(12, 44, 334, 30);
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
        };
        Controls.Add(flow);
        actor.SetBounds(12, 81, 334, 30);
        actor.DropDownStyle = ComboBoxStyle.DropDownList;
        actor.AccessibleName = "角色与随从";
        actor.SelectedIndexChanged += delegate {
            if (actor.SelectedIndex < 0) return;
            string part = card == null ? null : card.Rows[index][0];
            card = cards[flow.SelectedIndex].People[actor.SelectedIndex];
            index = Array.FindIndex(card.Rows, row => row[0] == part);
            if (index < 0) index = card.Start;
            MoveSlot(0);
        };
        Controls.Add(actor);
        AddButton(new Button(), "‹", 12, 119, 45, delegate { MoveSlot(-1); });
        AddLabel(slot, 59, 119, 240, 31, Color.Wheat);
        slot.TextAlign = ContentAlignment.MiddleCenter;
        AddButton(new Button(), "›", 301, 119, 45, delegate { MoveSlot(1); });
        AddLabel(item, 14, 157, 330, 38, Color.FromArgb(247, 188, 101));
        item.Font = new Font(Font.FontFamily, 13, FontStyle.Bold);
        foreach (Label label in categories) AddLabel(label, 14, 0, 52, 26, Color.Wheat);
        foreach (Label group in groups) AddLabel(group, 70, 0, 274, 40, Color.WhiteSmoke);
        groups[1].ForeColor = Color.LightBlue;
        groups[2].ForeColor = Color.Silver;
        AddLabel(hint, 14, 0, 335, 46, Color.Wheat);
        hint.Font = new Font(Font.FontFamily, 9);
        AddButton(pin, "鼠标穿透", 12, 0, 108, delegate { ToggleLock(); });
        opacity.Left = 125;
        opacity.Width = 220;
        opacity.Maximum = 100;
        opacity.Minimum = 35;
        opacity.Value = 88;
        opacity.TickStyle = TickStyle.None;
        opacity.AccessibleName = "不透明度";
        opacity.ValueChanged += delegate { Opacity = opacity.Value / 100.0; };
        Controls.Add(opacity);
        Display(initial);
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - 18, area.Top + 40);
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
        button.FlatAppearance.BorderColor = Color.FromArgb(94, 80, 61);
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

    private void MoveSlot(int step)
    {
        index = (index + step + card.Rows.Length) % card.Rows.Length;
        title.Text = "流派 " + (flow.SelectedIndex + 1) + " / " + cards.Length + "    " + card.Title;
        string[] row = card.Rows[index];
        slot.Text = row[0] + "    " + (index + 1) + " / " + card.Rows.Length;
        item.Text = row[1];
        int y = item.Bottom;
        string[] names = { "主要", "次要", "备选" };
        for (int i = 0; i < groups.Length; i++) {
            Label label = groups[i];
            string text = row[i + 2];
            categories[i].Visible = label.Visible = text.Length > 0 || i == 0;
            if (text.Length == 0 && i > 0) continue;
            categories[i].Text = names[i];
            categories[i].Top = y + 2;
            label.Text = text.Length > 0 ? text.Replace(" · ", Environment.NewLine) : "未选择";
            label.Top = y;
            label.Height = TextRenderer.MeasureText(label.Text, Font, new Size(label.Width, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 12;
            y = label.Bottom;
        }
        pin.Top = y + 8;
        opacity.Top = pin.Top + 3;
        hint.Top = pin.Bottom + 5;
        Height = hint.Bottom + 6;
        if (IsHandleCreated) {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
        }
    }

    protected override void OnShown(EventArgs args)
    {
        base.OnShown(args);
        const uint ctrlAlt = 3;
        pin.Enabled = RegisterHotKey(Handle, 1, ctrlAlt | 0x4000, Keys.L);
        arrows = RegisterHotKey(Handle, 2, ctrlAlt, Keys.Left) && RegisterHotKey(Handle, 3, ctrlAlt, Keys.Right);
        if (!arrows) UnregisterHotKey(Handle, 2);
        actorKey = RegisterHotKey(Handle, 6, ctrlAlt, Keys.F);
        flowKeys = RegisterHotKey(Handle, 4, ctrlAlt, Keys.Up) && RegisterHotKey(Handle, 5, ctrlAlt, Keys.Down);
        if (!flowKeys) UnregisterHotKey(Handle, 4);
        UpdateHint();
    }

    private void UpdateHint()
    {
        hint.Text = (flowKeys ? "Ctrl+Alt+↑/↓ 流派" : "流派键已占用") +
            (actorKey ? "   ·   Ctrl+Alt+F 随从\n" : "   ·   随从键已占用\n") + (arrows ? "Ctrl+Alt+←/→ 切换" : "切换键已占用") + "   ·   " +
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
        for (int id = 1; id <= 6; id++) UnregisterHotKey(Handle, id);
        base.OnFormClosed(args);
    }
}
