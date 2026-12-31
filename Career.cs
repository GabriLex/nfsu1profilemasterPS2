using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
namespace Nfsu2Ps2;

public sealed record Race(uint Hash, string Name, int Stage, int Kind, bool Set35, uint Key, bool Score);

/// <summary>Carriera NFSU2 PS2: stessa struttura del PC, posizioni diverse. Checksum identico al PC.</summary>
public sealed class Career
{
    public const int Size = 54278, Money = 0xA1A0, Entered = 0xA1A8, Current = 0xA1B4, Count = 0xA1B8, Events = 0xA1BC;
    private const int Stages = 0x9980, StageSize = 0x104, Records = 0xC8DA, RecordsEnd = 0xD32A;
    public const int Rep = 0xE0, Races = 0xE4, Sponsor = 0xE8, Done = 0xFC;

    public static readonly string[] Sponsors = "- STREETGLOW EUROLITE EDELBROCK TOYO YOKOHAMA BRIDE PIAA ALPINE OZ_WHEELS NITROUS_EXPRESS KENWOOD SPARCO NOS ENKEI BREMBO KONIG BILSTEIN STILLEN NEUSPEED GREDDY".Split(' ');
    private static readonly JsonElement Data = Load();
    public static readonly Race[] All = Data.GetProperty("events").EnumerateArray().Select(e => new Race(e[0].GetUInt32(), e[1].GetString()!, e[2].GetInt32(), e[3].GetInt32(), e[4].GetInt32() == 1, e[5].GetUInt32(), e[6].GetInt32() == 1)).ToArray();

    private readonly byte[] _f;
    private readonly int _o;

    private readonly List<int> _all = new();
    public IReadOnlyList<string> Names => _all.Select(o => Text(o - 512 + 64)).ToList();

    public Career(byte[] psu, int index = 0)
    {
        _f = psu;
        for (int o = 512; o + 512 <= psu.Length;)
        {
            int len = BinaryPrimitives.ReadInt32LittleEndian(psu.AsSpan(o + 4));
            bool dir = (psu[o] & 0x20) != 0;
            if (!dir && len == Size && o + 512 + Size <= psu.Length && Encoding.ASCII.GetString(psu, o + 512, 4) == "20CM") _all.Add(o + 512);
            if (len < 0 || len > psu.Length) break;
            o += 512 + (dir ? 0 : (len + 1023) / 1024 * 1024);
        }
        if (_all.Count == 0) throw new InvalidDataException("Nessuna carriera NFSU2 / no NFSU2 career (" + Size + " byte).");
        _o = _all[Math.Clamp(index, 0, _all.Count - 1)];
    }

    private string Text(int at) => Encoding.ASCII.GetString(_f, at, 32).Split('\0')[0];
    private const int EntrySize = 512 + (Size + 1023) / 1024 * 1024;

    private byte[] Rebuild(IEnumerable<byte> body, int removedOrAdded)
    {
        var file = body.ToArray();
        int count = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), count + removedOrAdded);
        return file;
    }

    /// <summary>.psu con il solo profilo scelto (icone comprese).</summary>
    public byte[] ExportCurrent()
    {
        var file = _f;
        int removed = 0;
        foreach (int o in _all.OrderByDescending(x => x).Where(x => x != _o))
        {
            file = file.Take(o - 512).Concat(file.Skip(o - 512 + EntrySize)).ToArray();
            removed++;
        }
        var result = Rebuild(file, -removed);
        var id = Encoding.ASCII.GetBytes(Text(_o - 512 + 64));
        result.AsSpan(64, 448).Clear();
        id.CopyTo(result, 64);
        return result;
    }

    public byte[] DeleteCurrent()
    {
        if (_all.Count < 2) throw new InvalidDataException("È l'unico profilo / only profile.");
        return Rebuild(_f.Take(_o - 512).Concat(_f.Skip(_o - 512 + EntrySize)), -1);
    }

    public static string Region(string id, bool en) =>
        id.Contains("21065") ? "USA" : id.Contains("52725") ? (en ? "Europe" : "Europa")
        : id.Contains("65766") || id.Contains("66051") || id.Contains("66960") ? (en ? "Japan" : "Giappone")
        : id.Contains("25241") ? (en ? "Korea" : "Corea") : (en ? "unknown" : "sconosciuta");

    public string FolderId => Text(64);

    /// <summary>Aggiunge i profili di un altro .psu dando loro l'ID di questo; restituisce cosa erano e cosa sono diventati.</summary>
    public (byte[] File, List<string> Report) Add(Career other, bool en)
    {
        string prefix = FolderId.Length >= 12 ? FolderId[..12] : throw new InvalidDataException("ID");
        var names = Names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var body = new List<byte>(_f);
        var report = new List<string>();
        int added = 0;
        foreach (int o in other._all)
        {
            string was = other.Text(o - 512 + 64);
            string now = was.Length > 12 ? prefix + was[12..] : was;
            if (!names.Add(now)) { report.Add($"{was}: {(en ? "skipped, already present" : "saltato, gia' presente")}"); continue; }
            var entry = other._f.AsSpan(o - 512, EntrySize).ToArray();
            entry.AsSpan(64, 448).Clear();
            Encoding.ASCII.GetBytes(now).CopyTo(entry, 64);
            body.AddRange(entry);
            added++;
            report.Add($"{(en ? "Was" : "Era")}: {was} ({Region(was, en)})  ->  {(en ? "now" : "ora")}: {now} ({Region(now, en)})");
        }
        return (Rebuild(body, added), report);
    }

    private Span<byte> D => _f.AsSpan(_o, Size);
    public uint Get(int off) => BinaryPrimitives.ReadUInt32LittleEndian(D[off..]);
    public void Set(int off, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(D[off..], v);
    public static int StageAt(int stage) => Stages + stage * StageSize;
    public float GetRep(int stage) => BinaryPrimitives.ReadSingleLittleEndian(D[(StageAt(stage) + Rep)..]);
    public void SetRep(int stage, float v) => BinaryPrimitives.WriteSingleLittleEndian(D[(StageAt(stage) + Rep)..], v);
    public bool StageDone(int stage) => D[StageAt(stage) + Done] != 0;
    public static uint Hash(string s) => Encoding.ASCII.GetBytes(s).Aggregate(uint.MaxValue, (h, c) => unchecked(h * 33 + c));

    private int Find(uint hash, bool create = false)
    {
        int n = (int)Math.Min(Get(Count), 384u);
        for (int i = 0; i < n; i++) if (Get(Events + 8 * i) == hash) return Events + 8 * i;
        if (!create) return -1;
        if (n >= 384) throw new InvalidDataException("Tabella eventi piena / event table full.");
        int o = Events + 8 * n;
        D.Slice(o, 8).Clear(); Set(o, hash); Set(Count, (uint)n + 1);
        return o;
    }

    public bool Won(Race r) => Find(r.Hash) is var o && o >= 0 && D[o + 6] == 1;

    public void ApplyStage(int stage, ISet<uint> won, bool done)
    {
        var mine = All.Where(r => r.Stage == stage).ToList();
        foreach (var r in mine)
        {
            bool want = won.Contains(r.Hash);
            int o = Find(r.Hash, want);
            if (o < 0) continue;
            if (want) { D[o + 4] = Math.Max(D[o + 4], (byte)1); D[o + 6] = 1; }
            else if (D[o + 6] == 1) D[o + 6] = 0;
        }
        int rec = StageAt(stage);
        void Fill(int rel, int size, Func<Race, bool> kind)
        {
            var ok = mine.Where(r => kind(r) && won.Contains(r.Hash)).Select(r => r.Hash).ToList();
            var old = Enumerable.Range(0, size).Select(i => Get(rec + rel + 4 * i)).Where(ok.Contains).ToList();
            var set = old.Concat(ok).Distinct().Take(size).ToList();
            for (int i = 0; i < size; i++) Set(rec + rel + 4 * i, i < set.Count ? set[i] : 0);
        }
        Fill(0, 35, r => r.Set35); Fill(0x8C, 4, r => r.Kind == 1); Fill(0x9C, 10, r => r.Kind == 2);
        D[rec + Done] = (byte)(done ? 1 : 0);
    }

    private int Slot(uint key)
    {
        for (int o = Records; o < RecordsEnd; o += 8) if (Get(o) == key) return o;
        return -1;
    }
    public uint Record(Race r) => Slot(r.Key) is var o && o >= 0 ? Get(o + 4) : 0;
    public void SetRecord(Race r, uint value)
    {
        int o = Slot(r.Key);
        if (o < 0) o = Slot(0);
        if (o < 0 || r.Key == 0) throw new InvalidDataException("Record non scrivibile / cannot write record.");
        Set(o, r.Key); Set(o + 4, value);
    }

    public void Shops() { foreach (var h in Data.GetProperty("shops").EnumerateArray()) D[Find(h.GetUInt32(), true) + 4] = 1; }
    public void Covers()
    {
        foreach (var h in Data.GetProperty("photo").EnumerateArray())
        {
            int o = Find(h.GetUInt32(), true);
            D[o + 4] = 2; D[o + 5] = 1; D[o + 6] = 1;
        }
    }
    public void UniqueCars() => D.Slice(RecordsEnd, 128).Fill(1);

    // Slot auto PS2: 5 da 0x7F8 byte a partire da 0x5870 (nome interno a +0x14). Si spostano interi, solo tra salvataggi PS2.
    public const int CarBase = 0x5870, CarSize = 0x7F8, NameOff = 0xD3AA;
    public byte[] Car(int slot) => D.Slice(CarBase + slot * CarSize, CarSize).ToArray();
    public void SetCar(int slot, byte[] car)
    {
        if (car.Length != CarSize) throw new InvalidDataException("File auto non valido / invalid car file.");
        car.CopyTo(D[(CarBase + slot * CarSize)..]);
    }
    public void SwapCars(int a, int b) { var x = Car(a); var y = Car(b); SetCar(a, y); SetCar(b, x); }
    public string Profile => Encoding.ASCII.GetString(D.Slice(NameOff, 7)).Split('\0')[0];

    /// <summary>Cambia il nome nel salvataggio, nella cartella e nel file interno.</summary>
    public void Rename(string name)
    {
        if (name.Length is < 1 or > 7 || !name.All(char.IsAsciiLetterOrDigit)) throw new ArgumentException("1-7: A-Z, 0-9");
        string oldId = Encoding.ASCII.GetString(_f, 64, 32).Split('\0')[0];
        if (oldId.Length < 12) throw new InvalidDataException("ID");
        var id = Encoding.ASCII.GetBytes(oldId[..12] + name);
        var spots = Text(_o - 512 + 64) == oldId ? new[] { 64, _o - 512 + 64 } : new[] { _o - 512 + 64 };
        foreach (int at in spots) { _f.AsSpan(at, 32).Clear(); id.CopyTo(_f, at); }
        D.Slice(NameOff, 7).Clear();
        Encoding.ASCII.GetBytes(name).CopyTo(D[NameOff..]);
    }

    // Confrontando due salvataggi: pezzi 0x18, unique 0x2E8, prestazioni 0x310 come su PC; bloccata/comprata a 0x42B/0x42C.
    private const int Visual = 0x18, Unique = 0x2E8, Perf = 0x310, Lock = 0x42B, Bought = 0x42C;
    private Span<byte> Part(int slot) => D.Slice(CarBase + slot * CarSize, CarSize);

    public static readonly (string Name, JsonElement Blocks)[] Ready = LoadCars();
    private static (string, JsonElement)[] LoadCars()
    {
        using var s = typeof(Career).Assembly.GetManifestResourceStream("cars.json")!;
        return JsonDocument.Parse(s).RootElement.EnumerateArray().Select(c => (c[0].GetString()!, c[1].Clone())).ToArray();
    }

    /// <summary>Come il programma PC: auto di serie nello slot, senza vinili, neon e potenziamenti.</summary>
    public void Inject(int slot, int car)
    {
        var s = Part(slot);
        s.Slice(Visual, 170 * 4).Clear();
        foreach (var b in Ready[car].Blocks.EnumerateArray()) Convert.FromHexString(b[1].GetString()!).CopyTo(s[b[0].GetInt32()..]);
        foreach (var (first, end) in new[] { (64, 68), (77, 93), (97, 153), (154, 159) }) s.Slice(Visual + first * 4, (end - first) * 4).Clear();
        s.Slice(Perf, PerfData.Parts.Count).Clear();
        s[Lock] = 0; s[Bought] = 1;
    }

    public bool GetPerf(int slot, int index) => Part(slot)[Perf + index] != 0;
    public void SetPerf(int slot, int index, bool on) => Part(slot)[Perf + index] = on ? (byte)1 : (byte)0;
    public void MaxOut(int slot)
    {
        foreach (int i in PerfData.TuningIndices) SetPerf(slot, i, true);
        foreach (var u in PerfData.UniqueParts) BinaryPrimitives.WriteUInt32LittleEndian(Part(slot)[(Unique + u.Index * 4)..], 1);
    }

    // Tabella di sblocco dello slot: intervalli del PC (NFSU2-Savegame-Editor di hackch, MIT) spostati di 6 byte (prova V2).
    private static readonly (int A, int B)[] Table = { (0x462, 0x475), (0x47E, 0x485), (0x59A, 0x5FD), (0x61E, 0x64D), (0x696, 0x6B1), (0x6B6, 0x6BD), (0x6C2, 0x6C9), (0x486, 0x495), (0x49A, 0x49D), (0x4A2, 0x4AD), (0x4B6, 0x4BD), (0x5FE, 0x61D), (0x7DA, 0x7E1), (0x4CE, 0x53D), (0x586, 0x58D) };

    /// <summary>Pezzi, body kit, vernici, vinili e cerchi. Con advance copia anche la carriera finita di riferimento.</summary>
    public void Unlock(bool advance)
    {
        using var s = typeof(Career).Assembly.GetManifestResourceStream("unlock.bin")!;
        var m = new MemoryStream(); s.CopyTo(m);
        var r = m.ToArray().AsSpan();
        const int Head = 0x5870 - 0x20, Stage = 0xADBC - Stages;
        uint money = Get(Money);
        // i record di pista restano del giocatore: stanno fuori dalle zone copiate
        r[..Head].CopyTo(D[0x20..]);
        r[(Head + Stage)..].CopyTo(D[0xADBC..]);
        if (advance) r.Slice(Head, Stage).CopyTo(D[Stages..]);
        Set(Money, money);
        UniqueCars();
        for (int slot = 0; slot < 5; slot++)
        {
            if (Get(CarBase + slot * CarSize + 0x14) == 0) continue;
            foreach (var (a, b) in Table) Part(slot).Slice(a + 6, b - a + 1).Fill(0xFF);
        }
    }

    // Spesa per auto: nello slot a +0x6C4 (su PC +0x6BE).
    public uint Spent(int slot) => Get(CarBase + slot * CarSize + 0x6C4);
    public void SetSpent(int slot, uint v) => Set(CarBase + slot * CarSize + 0x6C4, v);

    private static uint PhotoHash(int i) => Data.GetProperty("photo")[i].GetUInt32();
    public bool Photo(int i) => Find(PhotoHash(i)) is var o && o >= 0 && D[o + 4] == 2;
    public void SetPhoto(int i, bool on)
    {
        if (on == Photo(i)) return;
        int o = Find(PhotoHash(i), true);
        D[o + 4] = (byte)(on ? 2 : 0); D[o + 5] = D[o + 6] = (byte)(on ? 1 : 0);
    }
    public int ShopCount => Data.GetProperty("shops").EnumerateArray().Count(h => Find(h.GetUInt32()) is var o && o >= 0 && D[o + 4] == 1);

    public void Seal()
    {
        int a = 0x1C + (int)Get(8);
        Set(0x10, Crc(D[0x1C..a])); Set(0x14, Crc(D[a..])); Set(0x18, Crc(D[..0x18]));
    }
    public static uint Crc(ReadOnlySpan<byte> d)
    {
        uint r = ~BinaryPrimitives.ReadUInt32BigEndian(d);
        foreach (byte b in d[4..])
        {
            uint t = r & 0xFF000000;
            for (int k = 0; k < 8; k++) t = (t & 0x80000000) != 0 ? t << 1 ^ 0x04C11DB7 : t << 1;
            r = (r << 8 | b) ^ t;
        }
        return ~r;
    }
    private static JsonElement Load()
    {
        using var s = typeof(Career).Assembly.GetManifestResourceStream("ps2data.json")!;
        return JsonDocument.Parse(s).RootElement;
    }
}
