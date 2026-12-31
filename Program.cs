using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace Nfsu2Ps2;

static class Program
{
    [STAThread]
    static void Main() { ApplicationConfiguration.Initialize(); Application.Run(new MainForm()); }
}

sealed class MainForm : Form
{
    static readonly Color Bg = Color.FromArgb(6, 14, 10), Panel_ = Color.FromArgb(14, 30, 20), Blue = Color.FromArgb(120, 255, 0), Txt = Color.FromArgb(232, 240, 255);
    Save? _s;
    const string Version = "1.0.1", Repo = "https://github.com/GabriLex/nfsu2profilemasterPS2";
    const int W = 580, H = 820;
    bool _en;
    readonly Dictionary<string, string> _tr = new();
    readonly Dictionary<Control, Rectangle> _base = new();
    readonly Panel _content = new() { Dock = DockStyle.Fill };
    readonly FlowLayoutPanel _nav = new() { Dock = DockStyle.Top, Height = 80, WrapContents = true, Padding = new Padding(10, 2, 0, 0) };
    static string Settings => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NFSU2ProfileMasterPS2.lang");
    string L(string it, string en) { _tr[it] = en; return _en ? en : it; }
    float Zoom => Math.Min(ClientSize.Width / (float)W, ClientSize.Height / (float)H);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string? id);
    readonly Label _info = new() { AutoSize = true, ForeColor = Blue };
    Career? _c;
    readonly NumericUpDown _money = Num(int.MaxValue), _entered = Num(999999), _current = Num(6), _rep = Num(9999999), _races = Num(999), _record = Num(int.MaxValue);
    readonly ComboBox _stage = Combo(), _sponsor = Combo();
    readonly CheckBox _done = new() { AutoSize = true };
    readonly CheckedListBox _list = new() { Width = 520, Height = 200, CheckOnClick = true };
    List<Race> _shown = new();
    static NumericUpDown Num(int max) => new() { Maximum = max, Width = 220 };
    static ComboBox Combo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, FlatStyle = FlatStyle.Flat };

    readonly ComboBox _slot = Combo(), _other = Combo();
    readonly TextBox _name = new() { MaxLength = 7, Width = 220, BorderStyle = BorderStyle.FixedSingle };
    readonly ComboBox _ready = Combo();
    readonly CheckedListBox _perf = new() { Width = 520, Height = 160, CheckOnClick = true };
    readonly CheckBox _advance = new() { AutoSize = true };
    readonly Label _summary = new() { AutoSize = true };
    readonly NumericUpDown[] _spent = Enumerable.Range(0, 5).Select(_ => Num(int.MaxValue)).ToArray();
    readonly CheckedListBox _photos = new() { Width = 520, Height = 180, CheckOnClick = true, MultiColumn = true };
    readonly ComboBox _profiles = Combo();
    readonly ListBox _files = new() { Width = 520, Height = 260 };

    public MainForm()
    {
        _en = File.Exists(Settings) ? File.ReadAllText(Settings) == "en"
            : System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "it";
        using (var s = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico")!) Icon = new Icon(s);
        Text = "NFSU2 Profiles Master PS2";

        ClientSize = new Size(W, H); AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; BackColor = Bg; ForeColor = Txt; Font = new Font("Segoe UI", 9.5f);
        var head = new Panel { Dock = DockStyle.Top, Height = 100 };
        head.Paint += (_, e) =>
        {
            var g = e.Graphics;
            float z = Zoom;
            using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(head.ClientRectangle, Color.FromArgb(10, 70, 30), Bg, 90f);
            g.FillRectangle(bg, head.ClientRectangle);
            g.ScaleTransform(z, z);
            using var big = new Font("Impact", 36, FontStyle.Italic, GraphicsUnit.Pixel);
            using var small = new Font("Impact", 17, FontStyle.Italic, GraphicsUnit.Pixel);
            using var b = new SolidBrush(Blue); using var w = new SolidBrush(Txt); using var pen = new Pen(Blue, 3);
            g.DrawString("NEED FOR SPEED  UNDERGROUND 2", small, w, 14, 10);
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
        var link = new LinkLabel { Text = "GabriLex  •  github.com/GabriLex/nfsu2profilemaster  •  v" + Version, AutoSize = true, LinkColor = Blue, ActiveLinkColor = Txt };
        link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(Repo) { UseShellExecute = true });
        foot.Controls.Add(link);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 110, AutoScroll = true, Padding = new Padding(10, 4, 0, 0) };
        top.Controls.AddRange(new Control[] { Btn(L("APRI .PSU", "OPEN .PSU"), () => { if (Pick("PSU|*.psu") is { } f) Open(f); }, false, 200), _profiles, _info });
        Controls.Add(_content); Controls.Add(_nav); Controls.Add(top); Controls.Add(head); Controls.Add(foot);

        _profiles.SelectedIndexChanged += (_, _) => { if (!_loading && _s != null) Select(_profiles.SelectedIndex); };
        var p = Tab(L("Salvataggio", "Save"));
        p.Controls.Add(_files);
        p.Controls.Add(Btn(L("ESTRAI IL FILE SELEZIONATO", "EXTRACT SELECTED FILE"), () =>
        {
            var f = _s!.Files.ElementAt(Math.Max(0, _files.SelectedIndex));
            SaveAs(f.Name, f.Data);
        }));
        p.Controls.Add(Btn(L("CONVERTI VERSIONE (.psu vuoto di destinazione)", "CONVERT VERSION (empty target .psu)"), () =>
        {
            if (Pick("PSU|*.psu") is { } f) { var t = Read(f); var data = _s!.ConvertTo(t);
                string now = new Save(data).Id;
                SaveAs(now + ".psu", data);
                string _log = $"{L("Era", "Was")}: {_s.Id} ({Career.Region(_s.Id, _en)})  ->  {L("ora", "now")}: {now} ({Career.Region(now, _en)})";
                MessageBox.Show(this, _log, Text); }
        }));

        p = Tab(L("Carriera", "Career"));
        Row(p, L("Soldi", "Cash"), _money); Row(p, L("Gare disputate", "Races entered"), _entered); Row(p, L("Stage attuale", "Current stage"), _current);
        p.Controls.Add(Btn(L("SALVA VALORI", "SAVE VALUES"), () => { _c!.Set(Career.Money, (uint)_money.Value); _c.Set(Career.Entered, (uint)_entered.Value); _c.Set(Career.Current, (uint)_current.Value); Write(); }));
        p.Controls.Add(Btn(L("SCOPRI I NEGOZI NASCOSTI", "DISCOVER HIDDEN SHOPS"), () => { _c!.Shops(); Write(); }));
        p.Controls.Add(Btn(L("COMPLETA MAGAZINE E DVD (senza immagini)", "COMPLETE MAGAZINES AND DVDS (no images)"), () => { _c!.Covers(); Write(); }));
        p.Controls.Add(Btn(L("SBLOCCA AUTO UNIQUE", "UNLOCK UNIQUE CARS"), () => { _c!.UniqueCars(); Write(); }));

        _advance.Text = L("Copia anche la carriera finita", "Also copy the finished career");
        p.Controls.Add(_advance);
        p.Controls.Add(Btn(L("SBLOCCA TUTTO (pezzi, body kit, cerchi)", "UNLOCK ALL (parts, body kits, rims)"), () => { _c!.Unlock(_advance.Checked); Write(); }));

        p = Tab(L("Stage e gare", "Stages and races"));
        _stage.Items.AddRange(new object[] { "Intro", "Stage 1", "Stage 2", "Stage 3", "Stage 4", "Stage 5" });
        _sponsor.Items.AddRange(Career.Sponsors);
        Row(p, "Stage", _stage); Row(p, L("Reputazione", "Reputation"), _rep); Row(p, L("Gare vinte", "Races won"), _races); Row(p, "Sponsor", _sponsor);
        _done.Text = L("Stage completato", "Stage completed");
        p.Controls.Add(_done); p.Controls.Add(_list);
        Row(p, L("Record (1/4000 s o punti)", "Record (1/4000 s or points)"), _record);
        p.Controls.Add(Btn(L("SALVA STAGE", "SAVE STAGE"), () =>
        {
            int st = Math.Max(0, _stage.SelectedIndex);
            var won = _list.CheckedIndices.Cast<int>().Select(k => _shown[k].Hash).ToHashSet();
            _c!.ApplyStage(st, won, _done.Checked);
            _c.SetRep(st, (float)_rep.Value); _c.Set(Career.StageAt(st) + Career.Races, (uint)_races.Value);
            if (_sponsor.SelectedIndex >= 0) _c.Set(Career.StageAt(st) + Career.Sponsor, _sponsor.SelectedIndex == 0 ? 0 : Career.Hash(Career.Sponsors[_sponsor.SelectedIndex]));
            if (_list.SelectedIndex >= 0 && _record.Value > 0) _c.SetRecord(_shown[_list.SelectedIndex], (uint)_record.Value);
            Write();
        }));
        _stage.SelectedIndexChanged += (_, _) => ShowStage();
        _list.SelectedIndexChanged += (_, _) => { if (_c != null && _list.SelectedIndex >= 0) _record.Value = Math.Min(_c.Record(_shown[_list.SelectedIndex]), int.MaxValue); };

        p = Tab(L("Garage", "Garage"));
        Row(p, "Slot", _slot); Row(p, L("Scambia con", "Swap with"), _other); Row(p, L("Nome profilo", "Profile name"), _name);
        for (int k = 1; k <= 5; k++) { _slot.Items.Add($"Slot {k}"); _other.Items.Add($"Slot {k}"); }
        _slot.SelectedIndex = 0; _other.SelectedIndex = 1;
        Row(p, L("Auto pronta", "Ready car"), _ready);
        _ready.Items.AddRange(Career.Ready.Select(c => (object)c.Name).ToArray()); _ready.SelectedIndex = 0;
        p.Controls.Add(Btn(L("INIETTA AUTO NELLO SLOT", "INJECT CAR INTO SLOT"), () => { _c!.Inject(_slot.SelectedIndex, _ready.SelectedIndex); Write(); }));
        foreach (int k in PerfData.TuningIndices) _perf.Items.Add($"{PerfData.Parts[k].Category}  {PerfData.Parts[k].Label}");
        p.Controls.Add(_perf);
        p.Controls.Add(Btn(L("APPLICA PRESTAZIONI", "APPLY PERFORMANCE"), () =>
        {
            for (int k = 0; k < _perf.Items.Count; k++) _c!.SetPerf(_slot.SelectedIndex, PerfData.TuningIndices[k], _perf.GetItemChecked(k));
            Write();
        }));
        p.Controls.Add(Btn(L("MASSIMO TUNING (con unique)", "MAX OUT (with unique)"), () => { _c!.MaxOut(_slot.SelectedIndex); Write(); }));
        _slot.SelectedIndexChanged += (_, _) => ShowPerf();
        p.Controls.Add(Btn(L("SCAMBIA GLI SLOT", "SWAP SLOTS"), () => { _c!.SwapCars(_slot.SelectedIndex, _other.SelectedIndex); Write(); }));
        p.Controls.Add(Btn(L("ESTRAI AUTO (.ps2car)", "EXTRACT CAR (.ps2car)"), () => SaveAs($"slot{_slot.SelectedIndex + 1}.ps2car", _c!.Car(_slot.SelectedIndex))));
        p.Controls.Add(Btn(L("IMPORTA AUTO (.ps2car)", "IMPORT CAR (.ps2car)"), () =>
        {
            if (Pick("PS2 car|*.ps2car") is { } f) { _c!.SetCar(_slot.SelectedIndex, File.ReadAllBytes(f)); Write(); }
        }));
        p.Controls.Add(Btn(L("COPIA LO SLOT DA UN ALTRO .PSU", "COPY SLOT FROM ANOTHER .PSU"), () =>
        {
            if (Pick("PSU|*.psu") is { } f) { _c!.SetCar(_slot.SelectedIndex, new Career(File.ReadAllBytes(f)).Car(_slot.SelectedIndex)); Write(); }
        }));
        p.Controls.Add(Btn(L("RINOMINA PROFILO", "RENAME PROFILE"), () => { _c!.Rename(_name.Text.Trim()); Write(); }));

        p = Tab(L("Statistiche", "Statistics"));
        p.Controls.Add(_summary);
        for (int k = 0; k < 5; k++) Row(p, L($"Speso auto {k + 1}", $"Spent on car {k + 1}"), _spent[k]);
        for (int k = 0; k < 30; k++) _photos.Items.Add(k < 20 ? $"Magazine {k + 1}" : $"DVD {k - 19}");
        p.Controls.Add(_photos);
        p.Controls.Add(Btn(L("SALVA SPESE, MAGAZINE E DVD", "SAVE SPENDING, MAGAZINES, DVDS"), () =>
        {
            for (int k = 0; k < 5; k++) _c!.SetSpent(k, (uint)_spent[k].Value);
            for (int k = 0; k < 30; k++) _c!.SetPhoto(k, _photos.GetItemChecked(k));
            Write();
        }));

        p = Tab(L("Profili", "Profiles"));
        p.Controls.Add(Btn(L("ESPORTA SOLO QUESTO PROFILO", "EXPORT THIS PROFILE"), () => SaveAs(_c!.Names[Math.Max(0, _profiles.SelectedIndex)] + ".psu", _c.ExportCurrent())));
        p.Controls.Add(Btn(L("ESPORTA TUTTI (un .psu per profilo)", "EXPORT ALL (one .psu per profile)"), () =>
        {
            using var d = new FolderBrowserDialog();
            if (d.ShowDialog(this) != DialogResult.OK) return;
            var names = _c!.Names;
            for (int k = 0; k < names.Count; k++)
                File.WriteAllBytes(Path.Combine(d.SelectedPath, names[k] + ".psu"), new Career(_s!.File, k).ExportCurrent());
            MessageBox.Show(this, L("Esportati: ", "Exported: ") + names.Count + "\n" + L("Importali uno alla volta nella memory card.", "Import them one at a time into the memory card."), Text);
        }));
        p.Controls.Add(Btn(L("ELIMINA QUESTO PROFILO", "DELETE THIS PROFILE"), () =>
        {
            if (MessageBox.Show(this, _c!.Names[Math.Max(0, _profiles.SelectedIndex)] + "?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes) Commit(_c.DeleteCurrent());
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
        foreach (Button b in _nav.Controls) b.BackColor = b.Tag == page ? Color.FromArgb(30, 110, 20) : Panel_;
    }

    void Dark(Control c)
    {
        if (c is ListBox or NumericUpDown or TextBox or CheckedListBox) { c.BackColor = Panel_; c.ForeColor = Txt; }
        if (c is ListBox list) list.BorderStyle = BorderStyle.FixedSingle;
        if (c is Button button && button.Parent is Panel) button.FlatAppearance.BorderColor = Blue;
        c.HandleCreated += (_, _) => SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
        foreach (Control child in c.Controls) Dark(child);
    }

    void Snapshot(Control c)
    {
        foreach (Control child in c.Controls) { _base[child] = child.Bounds; if (child is not (UpDownBase or ComboBox)) Snapshot(child); }
    }

    void Rescale()
    {
        float z = Zoom;
        if (z <= 0) return;
        SuspendLayout();
        Font = new Font("Segoe UI", 9.5f * z * 96f / DeviceDpi);
        _photos.ColumnWidth = (int)(130 * z);
        foreach (var (c, r) in _base) c.Bounds = new Rectangle((int)(r.X * z), (int)(r.Y * z), (int)(r.Width * z), (int)(r.Height * z));
        ResumeLayout(true);
        Invalidate(true);
    }

    void SetLanguage(bool english)
    {
        _en = english;
        try { File.WriteAllText(Settings, english ? "en" : "it"); } catch (IOException) { }
        Translate(this);
        MarkLanguage();
        FillProfiles();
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
            b.BackColor = (b.Tag is "EN") == _en ? Color.FromArgb(40, 130, 20) : Panel_;
    }

    void UpdateInfo()
    {
        if (_s == null) return;
        _info.Text = $"{L("Cartella", "Folder")}: {_s.Id}  -  {L("Versione", "Version")}: {Career.Region(_s.Id, _en)}";
        if (_c != null)
        {
            string id = _c.Names[Math.Clamp(_profiles.SelectedIndex, 0, _c.Names.Count - 1)];
            _info.Text += $"\n{L("Profilo", "Profile")}: {id}  -  {L("Versione", "Version")}: {Career.Region(id, _en)}";
        }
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

    string _path = "";

    void ShowStats()
    {
        if (_c == null) return;
        var stages = Enumerable.Range(1, 5).ToArray();
        double rep = stages.Sum(s => (double)_c.GetRep(s));
        long wins = stages.Sum(s => (long)_c.Get(Career.StageAt(s) + Career.Races));
        for (int k = 0; k < 30; k++) _photos.SetItemChecked(k, _c.Photo(k));
        for (int k = 0; k < 5; k++) _spent[k].Value = Math.Min(_c.Spent(k), int.MaxValue);
        _summary.Text = string.Join("\n",
            $"{L("Soldi", "Cash")}: {_c.Get(Career.Money):N0}",
            $"{L("Gare disputate", "Races entered")}: {_c.Get(Career.Entered):N0}",
            $"{L("Gare vinte negli stage", "Stage race wins")}: {wins:N0}",
            $"{L("Reputazione totale", "Total reputation")}: {rep:N0}",
            $"{L("Reputazione media", "Average reputation")}: {(wins > 0 ? rep / wins : 0):N1}",
            $"Sponsor: {stages.Count(s => _c.Get(Career.StageAt(s) + Career.Sponsor) != 0)}",
            $"{L("Negozi nascosti", "Hidden shops")}: {_c.ShopCount}/18",
            $"Magazine: {Enumerable.Range(0, 20).Count(_c.Photo)}/20    DVD: {Enumerable.Range(20, 10).Count(_c.Photo)}/10");
    }

    void ShowPerf()
    {
        if (_c == null) return;
        for (int k = 0; k < _perf.Items.Count; k++) _perf.SetItemChecked(k, _c.GetPerf(_slot.SelectedIndex, PerfData.TuningIndices[k]));
    }

    void ShowStage()
    {
        if (_c == null) return;
        int st = Math.Max(0, _stage.SelectedIndex);
        _shown = Career.All.Where(r => r.Stage == st).ToList();
        _list.Items.Clear();
        foreach (var r in _shown) _list.Items.Add(r.Name, _c.Won(r));
        _rep.Value = (decimal)Math.Clamp(_c.GetRep(st), 0f, 9999999f);
        _races.Value = Math.Min(_c.Get(Career.StageAt(st) + Career.Races), 999u);
        uint sponsor = _c.Get(Career.StageAt(st) + Career.Sponsor);
        _sponsor.SelectedIndex = sponsor == 0 ? 0 : Array.FindIndex(Career.Sponsors, n => Career.Hash(n) == sponsor);
        _done.Checked = _c.StageDone(st);
        _record.Value = 0;
    }

    // scrive subito; la prima copia dell'originale resta in .bak
    void Write()
    {
        _c!.Seal();
        if (!File.Exists(_path + ".bak")) File.Copy(_path, _path + ".bak");
        File.WriteAllBytes(_path, _s!.File);
        int index = Math.Max(0, _profiles.SelectedIndex);
        Open(_path);
        _profiles.SelectedIndex = index;
        MessageBox.Show(this, L("Salvato.", "Saved."), Text);
    }

    void Open(string path)
    {
        _s = Read(path);
        _path = path;
        _c = new Career(_s.File);
        _profiles.SelectedIndex = -1;
        FillProfiles();
        Select(0);
        if (_c.Names.Count > 1)
            MessageBox.Show(this, L("Questo .psu contiene più profili, ma il gioco ne carica uno per cartella. Usa Profili > ESPORTA TUTTI.",
                "This .psu holds several profiles, but the game loads one per folder. Use Profiles > EXPORT ALL."), Text);
        _files.Items.Clear();
        _files.Items.AddRange(_s.Files.Select(f => (object)$"{f.Name}   ({f.Data.Length:N0} byte)").ToArray());
        UpdateInfo();
    }

    bool _loading;

    // elenco profili con ID e versione di ciascuno
    void FillProfiles()
    {
        if (_c == null) return;
        int keep = Math.Max(0, _profiles.SelectedIndex);
        _loading = true;
        _profiles.Items.Clear();
        _profiles.Items.AddRange(_c.Names.Select(n => (object)$"{n}  ({Career.Region(n, _en)})").ToArray());
        _profiles.SelectedIndex = Math.Min(keep, _profiles.Items.Count - 1);
        _loading = false;
    }
    void Commit(byte[] data)
    {
        if (!File.Exists(_path + ".bak")) File.Copy(_path, _path + ".bak");
        File.WriteAllBytes(_path, data);
        Open(_path);
        MessageBox.Show(this, L("Salvato.", "Saved."), Text);
    }

    void Select(int index)
    {
        _c = new Career(_s!.File, index);
        _money.Value = Math.Min(_c.Get(Career.Money), int.MaxValue);
        _entered.Value = Math.Min(_c.Get(Career.Entered), 999999u);
        _current.Value = Math.Min(_c.Get(Career.Current), 6u);
        int st = (int)Math.Min(_c.Get(Career.Current), 5u);
        if (_stage.SelectedIndex == st) ShowStage(); else _stage.SelectedIndex = st;
        _name.Text = _c.Profile;
        ShowPerf();
        ShowStats();
        UpdateInfo();
    }
}
