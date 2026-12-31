using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace Nfsu1Ps2;

static class Program
{
    [STAThread]
    static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
}

sealed class MainForm : Form
{
    static readonly Color Bg = Color.FromArgb(8, 12, 24), Panel_ = Color.FromArgb(16, 24, 46), Blue = Color.FromArgb(42, 168, 255), Txt = Color.FromArgb(232, 240, 255);
    Save? _s; string _path = "";
    const string Version = "1.0.0", Repo = "https://github.com/GabriLex/nfsu1profilemasterPS2";
    const int W = 580, H = 760;
    bool _en;
    readonly Dictionary<string, string> _tr = new();
    readonly Dictionary<Control, Rectangle> _base = new();
    readonly Panel _content = new() { Dock = DockStyle.Fill };
    readonly FlowLayoutPanel _nav = new() { Dock = DockStyle.Top, Height = 40, WrapContents = false, Padding = new Padding(10, 2, 0, 0) };
    static string Settings => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NFSU1ProfileMasterPS2.lang");
    string L(string it, string en) { _tr[it] = en; return _en ? en : it; }
    float Zoom => Math.Min(ClientSize.Width / (float)W, ClientSize.Height / (float)H);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string? id);
    readonly ComboBox _profiles = Combo(), _car = Combo(), _magCar = Combo();
    readonly Label _info = new() { AutoSize = true, ForeColor = Blue };
    readonly NumericUpDown _money = Num(int.MaxValue), _style = Num(int.MaxValue), _event = Num(113);
    readonly TextBox _name = new() { MaxLength = 7, Width = 220 };
    readonly DataGridView _stats = new(), _upg = new();
    readonly CheckedListBox _mags = new() { Width = 520, Height = 260, CheckOnClick = true, MultiColumn = true }, _parts = new() { Width = 520, Height = 130, CheckOnClick = true };
    readonly CheckBox _advance = new() { AutoSize = true };
    static readonly string[] Upg = { "Weight", "Suspension", "Engine", "Turbo", "NOS", "ECU", "Transmission", "Tyres", "Brakes" };
    static readonly string[] Stat = { "Total starts", "Total wins", "Total losses", "Circuit starts", "Circuit wins", "Circuit style", "Sprint starts", "Sprint wins", "Sprint style", "Drift starts", "Drift wins", "Drift style", "Drag starts", "Drag wins", "Drag style", "Drag wrecks" };

    static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    static NumericUpDown Num(int max) => new() { Maximum = max, Width = 220 };
    int I => Math.Max(0, _profiles.SelectedIndex);

    public MainForm()
    {
        _en = File.Exists(Settings) ? File.ReadAllText(Settings) == "en"
            : System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "it";
        Text = "NFSU1 Profiles Master PS2";
        using (var s = Save.Resource("app.ico")) Icon = new Icon(s);
        ClientSize = new Size(W, H); AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; BackColor = Bg; ForeColor = Txt; Font = new Font("Segoe UI", 9.5f);
        _car.Items.AddRange(Save.Cars.ToArray<object>()); _car.SelectedIndex = 0;
        _magCar.Items.Add(L("Auto carriera attuale", "Current career car"));
        _magCar.Items.AddRange(Save.Cars.ToArray<object>()); _magCar.SelectedIndex = 0;

        var head = new Panel { Dock = DockStyle.Top, Height = 100 };
        head.Paint += (_, e) =>
        {
            var g = e.Graphics;
            float z = Zoom;
            using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(head.ClientRectangle, Color.FromArgb(10, 40, 90), Bg, 90f);
            g.FillRectangle(bg, head.ClientRectangle);
            g.ScaleTransform(z, z);
            using var big = new Font("Impact", 36, FontStyle.Italic, GraphicsUnit.Pixel);
            using var small = new Font("Impact", 17, FontStyle.Italic, GraphicsUnit.Pixel);
            using var b = new SolidBrush(Blue); using var w = new SolidBrush(Txt); using var pen = new Pen(Blue, 3);
            g.DrawString("NEED FOR SPEED  UNDERGROUND", small, w, 14, 10);
            g.DrawString("PROFILES MASTER PS2", big, b, 10, 36);
            g.DrawString($"by GabriLex   v{Version}", small, w, 430, 58);
            g.DrawLine(pen, 14, 90, 566, 90);
        };
        foreach (var (code, x) in new[] { ("IT", 478), ("EN", 524) })
        {
            var b = new Button { Text = code, Bounds = new Rectangle(x, 10, 44, 28), FlatStyle = FlatStyle.Flat, Tag = code };
            b.Click += (_, _) => SetLanguage(code == "EN");
            head.Controls.Add(b);
        }
        var foot = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 30, Padding = new Padding(10, 6, 0, 0) };
        var link = new LinkLabel { Text = "GabriLex  •  github.com/GabriLex/nfsu1profilemasterPS2  •  v" + Version, AutoSize = true, LinkColor = Blue, ActiveLinkColor = Txt };
        link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(Repo) { UseShellExecute = true });
        foot.Controls.Add(link);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 74, Padding = new Padding(10, 4, 0, 0) };
        top.Controls.AddRange(new Control[] { Btn(L("APRI .PSU / .NFS", "OPEN .PSU / .NFS"), () => { if (Pick("Save|*.psu;*.nfs") is { } f) Open(f); }, false, 200), _profiles, _info });
        Controls.Add(_content); Controls.Add(_nav); Controls.Add(top); Controls.Add(head); Controls.Add(foot);
        _profiles.SelectedIndexChanged += (_, _) => ShowProfile();

        var p = Tab(L("Profilo", "Profile"));
        Row(p, L("Crediti", "Cash"), _money); Row(p, L("Punti stile", "Style points"), _style); Row(p, L("Evento 0-113", "Event 0-113"), _event); Row(p, L("Nome", "Name"), _name);
        p.Controls.Add(Btn(L("SALVA PROFILO", "SAVE PROFILE"), () =>
        {
            _s!.Set(I, Save.Money, (uint)_money.Value); _s.Set(I, Save.Style, (uint)_style.Value);
            _s.SetEvent(I, (int)_event.Value);
            if (_name.Text.Trim() != _s.Profiles[I].Name) _s.Rename(I, _name.Text.Trim());
            foreach (DataGridViewRow r in _stats.Rows) _s.Set(I, Save.StatOffsets[r.Index], uint.Parse($"{r.Cells[1].Value}"));
            Write();
        }));
        Grid(_stats, 230, L("Statistica", "Statistic"), L("Valore", "Value"));
        p.Controls.Add(_stats);

        p = Tab(L("Auto", "Car"));
        Row(p, L("Auto pronta / storia", "Ready / story car"), _car);
        p.Controls.Add(Btn(L("INIETTA AUTO", "INJECT CAR"), () => { _s!.Inject(I, _car.SelectedIndex); Write(); }));
        p.Controls.Add(Btn(L("ESTRAI AUTO (.json)", "EXTRACT CAR (.json)"), () =>
            SaveAs("car.json", System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "nfsu1-ps2-car", data = Convert.ToHexString(_s!.CarRecord(I)).ToLowerInvariant() })))));
        p.Controls.Add(Btn(L("IMPORTA AUTO (.json)", "IMPORT CAR (.json)"), () =>
        {
            if (Pick("JSON|*.json") is not { } f) return;
            using var j = JsonDocument.Parse(File.ReadAllText(f));
            _s!.SetCarRecord(I, Convert.FromHexString(j.RootElement.GetProperty("data").GetString()!)); Write();
        }));
        Grid(_upg, 250, "Upgrade", L("Livello 0-3", "Level 0-3"));
        _upg.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Unique" });
        p.Controls.Add(_upg);
        p.Controls.Add(Btn(L("APPLICA UPGRADE", "APPLY UPGRADES"), () =>
        {
            foreach (DataGridViewRow r in _upg.Rows)
            {
                _s!.Profile(I)[0x690D + 4 * r.Index] = byte.Parse($"{r.Cells[1].Value}") is var v && v <= 3 ? v : throw new ArgumentException("0-3");
                _s.Profile(I)[0x6939 + 4 * r.Index] = (byte)(r.Cells[2].Value is true ? 1 : 0);
            }
            Write();
        }));

        p = Tab(L("Magazine", "Magazines"));
        Row(p, L("Auto in copertina", "Car on covers"), _magCar);
        p.Controls.Add(_mags);
        p.Controls.Add(Btn(L("APPLICA / RICOSTRUISCI", "APPLY / REBUILD"), () =>
        {
            var car = _s!.CarRecord(I, _magCar.SelectedIndex - 1);
            for (int m = 0; m < 27; m++) _s.Award(I, m, _mags.GetItemChecked(m), car);
            Write();
        }));
        p.Controls.Add(Btn(L("SELEZIONA TUTTE", "SELECT ALL"), () => { for (int m = 0; m < 27; m++) _mags.SetItemChecked(m, true); }));
        for (int m = 0; m < 27; m++) _mags.Items.Add(m < 11 ? "RACE_" + (m + 1) : "TASK_" + (m - 10));

        p = Tab(L("Sblocchi / Profili", "Unlocks / Profiles"));
        _advance.Text = L("Avanza anche la carriera (serve per sbloccare tutto)", "Also advance career (needed to unlock all)");
        p.Controls.Add(_advance);
        p.Controls.Add(Btn(L("SBLOCCA VERNICI, ADESIVI E PEZZI", "UNLOCK PAINTS, VINYLS, PARTS"), () => { _s!.Unlock(I, _advance.Checked); Write(); }));
        p.Controls.Add(Btn(L("ESPORTA SOLO QUESTO PROFILO", "EXPORT THIS PROFILE"), () => SaveAs(_s!.Profiles[I].Name + ".psu", _s.Only(I))));
        p.Controls.Add(Btn(L("AGGIUNGI PROFILI DA .PSU", "ADD PROFILES FROM .PSU"), () => { if (Pick("PSU|*.psu") is { } f) Replace(_s!.With(Read(f))); }));
        p.Controls.Add(Btn(L("ELIMINA PROFILO", "DELETE PROFILE"), () =>
        {
            if (MessageBox.Show(this, _s!.Profiles[I].Name + "?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes) Replace(_s.Without(I));
        }));
        p.Controls.Add(Btn(L("CONVERTI VERSIONE (.psu vuoto di destinazione)", "CONVERT VERSION (empty target .psu)"), () =>
        {
            if (Pick("PSU|*.psu") is { } f) { var t = Read(f); SaveAs(t.Id + ".psu", _s!.ConvertTo(t)); }
        }));
        _parts.Items.AddRange(new object[] { L("Auto e vinile", "Car and vinyl"), "Upgrade", L("Eventi", "Events"), L("Crediti e stile", "Cash and style"), L("Statistiche", "Statistics"), "Magazine", L("Auto unique", "Unique cars") });
        p.Controls.Add(_parts);
        p.Controls.Add(Btn(L("COPIA LE VOCI DA UN ALTRO SALVATAGGIO", "COPY ITEMS FROM ANOTHER SAVE"), () =>
        {
            if (_parts.CheckedIndices.Count == 0 || Pick("Save|*.psu;*.nfs") is not { } f) return;
            var r = new (int, int)[][] {
                new[] { (0x662D, 0x2DC), (0x695D, 8) }, new[] { (0x6909, 0x54) }, new[] { (Save.Events, 0x72) },
                new[] { (Save.Money, 4), (Save.Style, 4) }, Save.StatOffsets.Select(o => (o, 4)).ToArray(),
                new[] { (Save.Mag, 27 * Save.MagSize), (Save.Given, 16) }, new[] { (0xF939, 128) } };
            _s!.CopyFrom(I, Read(f), 0, _parts.CheckedIndices.Cast<int>().SelectMany(k => r[k])); Write();
        }));

        p = Tab("Memory card");
        p.Controls.Add(Btn(L("APRI myMC++ (card .ps2, .max, .cbs, .psu)", "OPEN myMC++ (.ps2 cards, .max, .cbs, .psu)"), () =>
        {
            var exe = Path.Combine(AppContext.BaseDirectory, "tools", "mymcpp", "myMCpp.exe");
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! });
        }, false));
        p.Controls.Add(Btn(L("CARTELLA PCSX2 → .PSU", "PCSX2 FOLDER → .PSU"), () =>
        {
            using var d = new FolderBrowserDialog();
            if (d.ShowDialog(this) == DialogResult.OK) SaveAs(Path.GetFileName(d.SelectedPath) + ".psu", Save.FolderToPsu(d.SelectedPath));
        }, false));
        p.Controls.Add(Btn(L(".PSU → CARTELLA PCSX2", ".PSU → PCSX2 FOLDER"), () =>
        {
            if (Pick("PSU|*.psu") is not { } f) return;
            using var d = new FolderBrowserDialog();
            if (d.ShowDialog(this) == DialogResult.OK) MessageBox.Show(this, Save.PsuToFolder(File.ReadAllBytes(f), d.SelectedPath), Text);
        }, false));

        Show_(_first!);
        Dark(this); Snapshot(this); MarkLanguage();
        MinimumSize = new Size(440, 580);
        Resize += (_, _) => Rescale();
        Load += (_, _) =>
        {
            int on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, 4);
            var area = Screen.FromControl(this).WorkingArea;
            float z = Math.Min(DeviceDpi / 96f, (area.Height - 60f) / H);
            ClientSize = new Size((int)(W * z), (int)(H * z));
            CenterToScreen();
        };
    }

    Control? _first;
    void Show_(Control page)
    {
        foreach (Control c in _content.Controls) c.Visible = c == page;
        foreach (Button b in _nav.Controls) b.BackColor = b.Tag == page ? Color.FromArgb(20, 70, 140) : Panel_;
    }

    void Dark(Control c)
    {
        if (c is NumericUpDown or TextBox or ComboBox or CheckedListBox) { c.BackColor = Panel_; c.ForeColor = Txt; }
        if (c is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
        if (c is TextBox box) box.BorderStyle = BorderStyle.FixedSingle;
        if (c is CheckedListBox list) list.BorderStyle = BorderStyle.FixedSingle;
        if (c is Button button && button.Parent is Panel) button.FlatAppearance.BorderColor = Blue;
        c.HandleCreated += (_, _) => SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
        foreach (Control child in c.Controls) Dark(child);
    }

    void Snapshot(Control c)
    {
        foreach (Control child in c.Controls) { _base[child] = child.Bounds; if (child is not (DataGridView or UpDownBase or ComboBox)) Snapshot(child); }
    }

    void Rescale()
    {
        float z = Zoom;
        if (z <= 0) return;
        SuspendLayout();
        Font = new Font("Segoe UI", 9.5f * z * 96f / DeviceDpi);
        foreach (var (c, r) in _base) c.Bounds = new Rectangle((int)(r.X * z), (int)(r.Y * z), (int)(r.Width * z), (int)(r.Height * z));
        _mags.ColumnWidth = (int)(130 * z);
        ResumeLayout(true);
        Invalidate(true);
    }

    void SetLanguage(bool english)
    {
        _en = english;
        try { File.WriteAllText(Settings, english ? "en" : "it"); } catch (IOException) { }
        Translate(this);
        foreach (var g in new[] { _stats, _upg })
            foreach (DataGridViewColumn col in g.Columns) col.HeaderText = Other(col.HeaderText);
        _magCar.Items[0] = Other((string)_magCar.Items[0]!);
        for (int k = 0; k < _parts.Items.Count; k++) { bool on = _parts.GetItemChecked(k); _parts.Items[k] = Other((string)_parts.Items[k]!); _parts.SetItemChecked(k, on); }
        MarkLanguage();
        UpdateInfo();
    }

    string Other(string text)
    {
        foreach (var (it, en) in _tr)
            if (text == it || text == en) return _en ? en : it;
        return text;
    }

    void Translate(Control c)
    {
        if (c is Button or Label or CheckBox) c.Text = Other(c.Text);
        foreach (Control child in c.Controls) Translate(child);
    }

    void MarkLanguage()
    {
        Save.English = _en;
        foreach (var b in _base.Keys.OfType<Button>().Where(b => b.Tag is "IT" or "EN"))
            b.BackColor = (b.Tag is "EN") == _en ? Color.FromArgb(20, 90, 180) : Panel_;
    }

    void UpdateInfo()
    {
        if (_s == null) return;
        string region = _s.Id == ".nfs" ? L("file di cartella", "folder file") : _s.Id.Contains("20811") ? L("USA (classica / Greatest Hits)", "USA (original / Greatest Hits)")
            : _s.Id.Contains("51967") ? L("Europa (classica / Platinum)", "Europe (original / Platinum)") : _s.Id.Contains("65471") ? L("Giappone", "Japan")
            : _s.Id.Contains("65614") ? "Japan J-Tune (EA Best Hits)" : _s.Id.Contains("25136") ? L("Corea", "Korea") : L("sconosciuta", "unknown");
        _info.Text = $"ID: {_s.Id}  -  {L("Versione", "Version")}: {region}";
    }

    // mantiene le proporzioni mentre si trascina il bordo
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x214)
        {
            var r = Marshal.PtrToStructure<RECT>(m.LParam);
            int dw = Width - ClientSize.Width, dh = Height - ClientSize.Height, edge = (int)m.WParam;
            if (edge is 3 or 6) r.Right = r.Left + (r.Bottom - r.Top - dh) * W / H + dw;
            else r.Bottom = r.Top + (r.Right - r.Left - dw) * H / W + dh;
            Marshal.StructureToPtr(r, m.LParam, false);
        }
        base.WndProc(ref m);
    }

    FlowLayoutPanel Tab(string title)
    {
        var p = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(10), BackColor = Bg };
        _content.Controls.Add(p);
        var b = new Button { Text = title, Width = title.Length > 12 ? 140 : 100, Height = 32, FlatStyle = FlatStyle.Flat, Tag = p };
        b.Click += (_, _) => Show_(p);
        _nav.Controls.Add(b);
        _first ??= p;
        return p;
    }

    static void Row(Control p, string text, Control c)
    {
        var r = new FlowLayoutPanel { AutoSize = true };
        r.Controls.Add(new Label { Text = text, Width = 180 }); r.Controls.Add(c); p.Controls.Add(r);
    }

    void Grid(DataGridView g, int height, string a, string b)
    {
        g.Size = new Size(520, height); g.AllowUserToAddRows = g.AllowUserToDeleteRows = g.RowHeadersVisible = false;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        g.BackgroundColor = Bg; g.GridColor = Color.FromArgb(40, 60, 100); g.BorderStyle = BorderStyle.None; g.EnableHeadersVisualStyles = false;
        g.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Panel_, ForeColor = Txt, SelectionBackColor = Color.FromArgb(20, 90, 180), SelectionForeColor = Color.White };
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(10, 40, 90), ForeColor = Txt };
        g.Columns.Add("a", a); g.Columns.Add("b", b); g.Columns[0].ReadOnly = true;
    }

    Button Btn(string text, Action action, bool needsSave = true, int width = 520)
    {
        var b = new Button { Text = text, Width = width, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Panel_, ForeColor = Txt };
        b.FlatAppearance.BorderColor = Blue;
        b.Click += (_, _) =>
        {
            try
            {
                if (needsSave && _s == null) throw new InvalidOperationException(L("Prima apri un salvataggio.", "Open a save first."));
                action();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L("Errore", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        return b;
    }

    static Save Read(string f) => new(File.ReadAllBytes(f));
    static string? Pick(string filter)
    {
        using var d = new OpenFileDialog { Filter = filter };
        return d.ShowDialog() == DialogResult.OK ? d.FileName : null;
    }
    void SaveAs(string name, byte[] data)
    {
        using var d = new SaveFileDialog { FileName = name };
        if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllBytes(d.FileName, data);
    }

    void Open(string path) { _s = Read(path); _path = path; Reload(0); }
    void Reload(int index)
    {
        _profiles.Items.Clear();
        _profiles.Items.AddRange(_s!.Profiles.Select(p => (object)p.Name).ToArray());
        _profiles.SelectedIndex = Math.Min(index, _s.Profiles.Count - 1);
    }

    void ShowProfile()
    {
        if (_s == null || _profiles.SelectedIndex < 0) return;
        var d = _s.Profile(I).ToArray();
        UpdateInfo();
        _money.Value = Math.Min(_s.Get(I, Save.Money), int.MaxValue);
        _style.Value = Math.Min(_s.Get(I, Save.Style), int.MaxValue);
        int done = 0;
        while (done < 114 && d[Save.Events + done] == 2) done++;
        _event.Value = done >= 114 ? 113 : done < 85 ? done : done - 1;
        _name.Text = _s.Profiles[I].Name;
        _stats.Rows.Clear(); _upg.Rows.Clear();
        for (int k = 0; k < Stat.Length; k++) _stats.Rows.Add(Stat[k], _s.Get(I, Save.StatOffsets[k]));
        for (int k = 0; k < 9; k++) _upg.Rows.Add(Upg[k], d[0x690D + 4 * k], d[0x6939 + 4 * k] == 1);
        for (int m = 0; m < 27; m++) _mags.SetItemChecked(m, d[Save.Mag + m * Save.MagSize] != 0);
    }

    // scrive subito; la prima copia dell'originale resta in .bak
    void Write() { _s!.Seal(); Commit(_s.File); }
    void Replace(byte[] data) => Commit(data);
    void Commit(byte[] data)
    {
        if (!File.Exists(_path + ".bak")) File.Copy(_path, _path + ".bak");
        File.WriteAllBytes(_path, data);
        int i = I; _s = new Save(data); Reload(i);
        MessageBox.Show(this, L("Salvato.", "Saved."), Text);
    }
}
