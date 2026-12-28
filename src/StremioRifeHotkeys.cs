using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;
using System.Drawing;

class HotkeyWindow : Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    const int WM_HOTKEY = 0x0312;
    const uint MOD_NOREPEAT = 0x4000;
    static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    static readonly string State = Path.Combine(Dir, "player-mode.txt");
    static readonly string Log = Path.Combine(Dir, "hotkeys.log");
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    bool registered = false;
    public HotkeyWindow() {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        Opacity = 0;
        WindowState = FormWindowState.Minimized;
        IntPtr h = Handle;
        timer.Interval = 250;
        timer.Tick += delegate { SyncRegistration(); AutoRepair.Check(); };
        timer.Start();
        SyncRegistration();
        InitTray();
    }
    static readonly string OverlayState = Path.Combine(Dir, "overlay-enabled.txt");
    NotifyIcon tray;
    ControlPanel panel;
    ContextMenuStrip menu;
    ToolStripMenuItem anime, nvidia, rife, none, original, fps48, fps72, fps120, showOverlay;
    static int[] ReadState() {
        int mode = 1, fps = 4;
        try {
            string[] fields = File.ReadAllText(State).Trim().Split(',');
            if (fields.Length == 2) {
                int.TryParse(fields[0], out mode);
                int.TryParse(fields[1], out fps);
            }
        } catch {}
        if (mode < 1 || mode > 4) mode = 1;
        if (fps < 1 || fps > 4) fps = 4;
        return new int[] { mode, fps };
    }
    static void SetState(int mode, int fps) {
        try {
            File.WriteAllText(State, mode + "," + fps);
            WriteLog("tray -> " + mode + "," + fps);
        } catch (Exception e) { WriteLog("ERROR " + e.Message); }
    }
    static ToolStripMenuItem Choice(string label, EventHandler click) {
        ToolStripMenuItem item = new ToolStripMenuItem(label);
        item.Click += click;
        return item;
    }
    void InitTray() {
        if (!File.Exists(OverlayState)) File.WriteAllText(OverlayState, "1");
        menu = new ContextMenuStrip();
        anime = Choice("AnimeJaNai + RIFE", delegate { int[] s = ReadState(); SetState(1, s[1]); });
        nvidia = Choice("NVIDIA VSR", delegate { int[] s = ReadState(); SetState(2, 1); });
        rife = Choice("Somente RIFE", delegate { int[] s = ReadState(); SetState(3, s[1]); });
        none = Choice("Sem efeitos", delegate { SetState(4, 1); });
        ToolStripMenuItem modes = new ToolStripMenuItem("Modo de imagem");
        modes.DropDownItems.AddRange(new ToolStripItem[] { anime, nvidia, rife, none });
        original = Choice("FPS original", delegate { int[] s = ReadState(); SetState(s[0], 1); });
        fps48 = Choice("48 fps", delegate { int[] s = ReadState(); SetState(s[0] == 2 ? 3 : s[0], 2); });
        fps72 = Choice("72 fps", delegate { int[] s = ReadState(); SetState(s[0] == 2 ? 3 : s[0], 3); });
        fps120 = Choice("120 fps", delegate { int[] s = ReadState(); SetState(s[0] == 2 ? 3 : s[0], 4); });
        ToolStripMenuItem rates = new ToolStripMenuItem("Quadros por segundo");
        rates.DropDownItems.AddRange(new ToolStripItem[] { original, fps48, fps72, fps120 });
        showOverlay = Choice("Mostrar FPS e modo na tela", delegate {
            try {
                bool enabled = File.ReadAllText(OverlayState).Trim() == "1";
                File.WriteAllText(OverlayState, enabled ? "0" : "1");
                WriteLog("overlay -> " + (enabled ? "0" : "1"));
            } catch (Exception e) { WriteLog("ERROR " + e.Message); }
        });
        menu.Items.Add(Choice("Abrir painel de controles", delegate { ShowPanel(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(modes);
        menu.Items.Add(rates);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(showOverlay);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Choice("Fechar controles RIFE", delegate { Close(); }));
        menu.Opening += delegate {
            int[] s = ReadState();
            anime.Checked = s[0] == 1;
            none.Checked = s[0] == 4;
            nvidia.Checked = s[0] == 2;
            rife.Checked = s[0] == 3;
            original.Checked = s[1] == 1;
            fps48.Checked = s[1] == 2;
            fps72.Checked = s[1] == 3;
            fps120.Checked = s[1] == 4;
            rates.Enabled = s[0] != 2 && s[0] != 4;
            showOverlay.Checked = File.Exists(OverlayState) && File.ReadAllText(OverlayState).Trim() == "1";
        };
        tray = new NotifyIcon();
        tray.Icon = System.Drawing.SystemIcons.Information;
        tray.Text = "Stremio RIFE - modos e FPS";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowPanel(); };
        tray.Visible = true;
    }
    void ShowPanel() {
        if (panel == null || panel.IsDisposed) {
            panel = new ControlPanel();
            panel.FormClosed += delegate { panel = null; };
            panel.Show();
        }
        if (panel.WindowState == FormWindowState.Minimized) panel.WindowState = FormWindowState.Normal;
        panel.Activate();
    }
    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }
    static void WriteLog(string s) {
        try { File.AppendAllText(Log, DateTime.Now.ToString("s") + " " + s + Environment.NewLine); } catch {}
    }
    static bool StremioForeground() {
        IntPtr h = GetAncestor(GetForegroundWindow(), 2);
        if (h == IntPtr.Zero) return false;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        try { return Process.GetProcessById((int)pid).ProcessName.Equals("stremio-shell-ng", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }
    void SyncRegistration() {
        bool want = StremioForeground();
        if (want && !registered) {
            bool a = RegisterHotKey(Handle, 8, MOD_NOREPEAT, 0x77);
            bool b = RegisterHotKey(Handle, 9, MOD_NOREPEAT, 0x78);
            registered = a || b;
            WriteLog("register F8=" + a + " F9=" + b);
        } else if (!want && registered) {
            UnregisterHotKey(Handle, 8);
            UnregisterHotKey(Handle, 9);
            registered = false;
        }
    }
    static void ChangeState(int id) {
        try {
            int mode = 1, fps = 4;
            string[] fields = File.ReadAllText(State).Trim().Split(',');
            if (fields.Length == 2) {
                int.TryParse(fields[0], out mode);
                int.TryParse(fields[1], out fps);
            }
            if (mode < 1 || mode > 4) mode = 1;
            if (fps < 1 || fps > 4) fps = 4;
            if (id == 8) {
                if (mode == 4) return;
                fps = fps % 4 + 1;
                if (mode == 2) mode = 3;
            } else if (id == 9) { mode = mode % 4 + 1; if (mode == 2 || mode == 4) fps = 1; }
            File.WriteAllText(State, mode + "," + fps);
            WriteLog("key F" + id + " -> " + mode + "," + fps);
        } catch (Exception e) { WriteLog("ERROR " + e.Message); }
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == WM_HOTKEY) {
            int id = m.WParam.ToInt32();
            if (id == 8 || id == 9) ChangeState(id);
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) {
        UnregisterHotKey(Handle, 8);
        UnregisterHotKey(Handle, 9);
        if (tray != null) { tray.Visible = false; tray.Dispose(); }
        base.OnFormClosed(e);
    }
    [STAThread]
    static void Main() {
        bool first;
        using (Mutex single = new Mutex(true, @"Local\StremioRifeHotkeys", out first)) {
            if (!first) return;
            Application.Run(new HotkeyWindow());
        }
    }
}

class ControlPanel : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    static readonly string State = Path.Combine(Root, "player-mode.txt");
    static readonly string Overlay = Path.Combine(Root, "overlay-enabled.txt");
    static readonly Color Bg = Color.FromArgb(15, 17, 24);
    static readonly Color Surface = Color.FromArgb(27, 30, 42);
    static readonly Color Selected = Color.FromArgb(38, 38, 62);
    static readonly Color Accent = Color.FromArgb(164, 143, 255);
    static readonly Color White = Color.FromArgb(243, 241, 250);
    static readonly Color Muted = Color.FromArgb(162, 164, 182);
    readonly Panel[] cards = new Panel[4];
    readonly Label[] cardTitles = new Label[4];
    readonly Label[] cardDescriptions = new Label[4];
    readonly Button[] rates = new Button[4];
    readonly CheckBox osd = new CheckBox();
    readonly Label status = new Label();
    readonly Label fpsHint = new Label();
    readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer();
    int selectedMode = 1, selectedFps = 1;
    bool loading;
    static readonly string[] ModeNames = {"AnimeJaNai + RIFE", "NVIDIA VSR", "Somente RIFE", "Sem efeitos"};
    static readonly string[] ModeDetails = {"Anime com fluidez extra", "Imagem melhor, FPS original", "Fluidez sem filtro de imagem", "Vídeo como veio do Stremio"};
    static readonly string[] RateNames = {"Original", "48 fps", "72 fps", "120 fps"};

    public ControlPanel() {
        Text = "Stremio | Imagem e fluidez";
        ClientSize = new Size(522, 550);
        MinimumSize = Size;
        MaximumSize = Size;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Icon = SystemIcons.Information;
        Font = new Font("Segoe UI", 10F);
        BackColor = Bg;
        ForeColor = White;
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;
        AddLabel("STREMIO  /  CONTROLES", 24, 20, 470, 20, 9F, FontStyle.Bold, Accent);
        AddLabel("Imagem e fluidez", 24, 45, 470, 37, 20F, FontStyle.Bold, White);
        AddLabel("Escolha o efeito e depois a taxa de quadros.", 24, 85, 470, 26, 10F, FontStyle.Regular, Muted);
        AddLabel("MODO DE IMAGEM", 24, 124, 450, 20, 9F, FontStyle.Bold, Muted);
        CreateCard(0, 24, 152);
        CreateCard(1, 266, 152);
        CreateCard(2, 24, 241);
        CreateCard(3, 266, 241);
        AddLabel("QUADROS POR SEGUNDO", 24, 342, 225, 20, 9F, FontStyle.Bold, Muted);
        fpsHint.Location = new Point(252, 342);
        fpsHint.Size = new Size(246, 20);
        fpsHint.TextAlign = ContentAlignment.MiddleRight;
        fpsHint.Font = new Font("Segoe UI", 8.5F);
        fpsHint.ForeColor = Muted;
        Controls.Add(fpsHint);
        for (int i = 0; i < 4; i++) {
            int index = i;
            Button b = new Button {
                Text = RateNames[i], Location = new Point(24 + i * 120, 371),
                Size = new Size(112, 42), FlatStyle = FlatStyle.Flat,
                BackColor = Surface, ForeColor = White, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold), TabStop = true
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = Selected;
            b.Click += delegate { SelectFps(index + 1); };
            rates[i] = b;
            Controls.Add(b);
        }
        Panel line = new Panel {Location = new Point(24, 436), Size = new Size(474, 1), BackColor = Color.FromArgb(54, 57, 72)};
        Controls.Add(line);
        osd.Text = "Mostrar FPS e modo no vídeo";
        osd.Location = new Point(24, 451);
        osd.Size = new Size(474, 29);
        osd.ForeColor = White;
        osd.BackColor = Bg;
        osd.Cursor = Cursors.Hand;
        osd.CheckedChanged += delegate {
            if (!loading) try { File.WriteAllText(Overlay, osd.Checked ? "1" : "0"); } catch {}
        };
        Controls.Add(osd);
        Panel footer = new Panel {Location = new Point(24, 492), Size = new Size(474, 42), BackColor = Surface};
        status.Location = new Point(13, 4);
        status.Size = new Size(448, 35);
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Font = new Font("Segoe UI", 9F);
        status.ForeColor = Muted;
        footer.Controls.Add(status);
        Controls.Add(footer);
        refresh.Interval = 600;
        refresh.Tick += delegate { LoadChoice(); };
        LoadChoice();
        refresh.Start();
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        try {
            int dark = 1;
            if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0)
                DwmSetWindowAttribute(Handle, 19, ref dark, 4);
        } catch {}
    }
    Label AddLabel(string text, int x, int y, int w, int h, float size, FontStyle style, Color color) {
        Label l = new Label {Text = text, Location = new Point(x, y), Size = new Size(w, h),
            Font = new Font("Segoe UI", size, style), ForeColor = color, BackColor = Bg};
        Controls.Add(l);
        return l;
    }
    void CreateCard(int index, int x, int y) {
        Panel card = new Panel {Location = new Point(x, y), Size = new Size(232, 77),
            BackColor = Surface, Cursor = Cursors.Hand, TabStop = true};
        Label title = new Label {Text = ModeNames[index], Location = new Point(16, 12),
            Size = new Size(202, 24), Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = White, Cursor = Cursors.Hand};
        Label detail = new Label {Text = ModeDetails[index], Location = new Point(16, 40),
            Size = new Size(205, 23), Font = new Font("Segoe UI", 8.5F),
            ForeColor = Muted, Cursor = Cursors.Hand};
        card.Controls.Add(title); card.Controls.Add(detail);
        card.Click += delegate { SelectMode(index + 1); };
        title.Click += delegate { SelectMode(index + 1); };
        detail.Click += delegate { SelectMode(index + 1); };
        card.Paint += delegate(object sender, PaintEventArgs e) {
            using (Pen p = new Pen(selectedMode == index + 1 ? Accent : Color.FromArgb(58, 60, 75), selectedMode == index + 1 ? 2F : 1F))
                e.Graphics.DrawRectangle(p, 1, 1, card.Width - 3, card.Height - 3);
        };
        cards[index] = card;
        cardTitles[index] = title;
        cardDescriptions[index] = detail;
        Controls.Add(card);
    }
    void SelectMode(int mode) {
        selectedMode = mode;
        if (mode == 2 || mode == 4) selectedFps = 1;
        SaveChoice();
    }
    void SelectFps(int fps) {
        if (selectedMode == 2 || selectedMode == 4) return;
        selectedFps = fps;
        SaveChoice();
    }
    void SaveChoice() {
        try { File.WriteAllText(State, selectedMode + "," + selectedFps); } catch {}
        Render();
    }
    void LoadChoice() {
        try {
            string[] parts = File.ReadAllText(State).Trim().Split(',');
            int mode, fps;
            if (parts.Length < 2 || !int.TryParse(parts[0], out mode) ||
                !int.TryParse(parts[1], out fps)) return;
            if (mode < 1 || mode > 4 || fps < 1 || fps > 4) return;
            bool overlay = File.Exists(Overlay) && File.ReadAllText(Overlay).Trim() == "1";
            if (mode != selectedMode || fps != selectedFps || overlay != osd.Checked) {
                selectedMode = mode;
                selectedFps = fps;
                loading = true;
                osd.Checked = overlay;
                loading = false;
                Render();
            }
        } catch { loading = false; }
    }
    void Render() {
        for (int i = 0; i < cards.Length; i++) {
            bool active = selectedMode == i + 1;
            cards[i].BackColor = active ? Selected : Surface;
            cardTitles[i].BackColor = cards[i].BackColor;
            cardDescriptions[i].BackColor = cards[i].BackColor;
            cardTitles[i].ForeColor = active ? Accent : White;
            cards[i].Invalidate();
        }
        bool canInterpolate = selectedMode == 1 || selectedMode == 3;
        for (int i = 0; i < rates.Length; i++) {
            Button b = rates[i];
            b.Enabled = true;
            b.Cursor = canInterpolate ? Cursors.Hand : Cursors.Default;
            b.FlatAppearance.MouseOverBackColor = canInterpolate ? Selected : Surface;
            bool active = selectedFps == i + 1;
            b.BackColor = active ? Selected : Surface;
            b.ForeColor = active ? Accent : (canInterpolate ? White : Muted);
            b.FlatAppearance.BorderColor = active ? Accent : Color.FromArgb(58, 60, 75);
        }
        fpsHint.Text = canInterpolate ? "" : "Somente nos modos Anime e RIFE";
        if (selectedMode == 4) status.Text = "Sem filtros ou interpolação. Reprodução original.";
        else if (selectedMode == 2) status.Text = "NVIDIA VSR melhora a imagem; mantém o FPS original.";
        else if (selectedFps == 1) status.Text = selectedMode == 1 ? "Filtro de anime ativo; FPS original." : "Sem interpolação; FPS original.";
        else status.Text = selectedMode == 1 ? "Filtro de anime + interpolação RIFE." : "Interpolação RIFE sem filtro de imagem.";
    }
    protected override void OnFormClosed(FormClosedEventArgs e) {
        refresh.Stop();
        refresh.Dispose();
        base.OnFormClosed(e);
    }
}
