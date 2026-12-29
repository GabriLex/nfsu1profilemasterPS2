using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Nfsu1Ps2;

/// <summary>Salvataggio .psu (piu' profili) o file .nfs di una memory card a cartelle.</summary>
public sealed class Save
{
    public const int Size = 63933, Money = 0x79A1, Style = 0x359, Events = 0x6979, Car = 0x662D, CarLen = 0x338;
    public static bool English;
    private static string Tr(string it, string en) => English ? en : it;
    public readonly byte[] File;
    public readonly List<(string Name, int Data, int Entry)> Profiles = new();
    public readonly string Id;
    private static readonly uint[] T = Table();
    private static readonly JsonElement Data = Load();

    public Save(byte[] file)
    {
        File = file;
        if (file.Length == Size) { Id = ".nfs"; Profiles.Add((Text(file, 4, 7), 0, -1)); return; }
        if (file.Length < 512) throw new InvalidDataException(Tr("File non valido.", "Invalid file."));
        Id = Text(file, 64, 32);
        for (int o = 512; o + 512 <= file.Length;)
        {
            bool dir = (file[o] & 0x20) != 0;
            int len = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(o + 4));
            string name = Text(file, o + 64, 32);
            if (!dir && len == Size && o + 512 + Size <= file.Length && name.EndsWith(".nfs", StringComparison.OrdinalIgnoreCase))
                Profiles.Add((name[..^4], o + 512, o + 64));
            if (len < 0 || len > file.Length) break;
            o += 512 + (dir ? 0 : (len + 1023) / 1024 * 1024);
        }
        if (Profiles.Count == 0) throw new InvalidDataException(Tr("Nessun profilo NFSU (.nfs) trovato.", "No NFSU profile (.nfs) found."));
    }

    public string Region => Id.Contains("20811") ? "USA (classica / Greatest Hits)" : Id.Contains("51967") ? "Europa (classica / Platinum)"
        : Id.Contains("65471") ? "Giappone" : Id.Contains("65614") ? "Giappone J-Tune (EA Best Hits)" : Id.Contains("25136") ? "Corea"
        : "sconosciuta";

    public Span<byte> Profile(int i) => File.AsSpan(Profiles[i].Data, Size);
    public uint Get(int i, int off) => BinaryPrimitives.ReadUInt32LittleEndian(Profile(i)[off..]);
    public void Set(int i, int off, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(Profile(i)[off..], v);

    /// <summary>Ricalcola il checksum di tutti i profili.</summary>
    public void Seal()
    {
        for (int i = 0; i < Profiles.Count; i++) Set(i, Size - 4, Checksum(Profile(i)[..(Size - 4)]));
    }

    public void SetEvent(int i, int n)
    {
        var d = Profile(i);
        int done = n == 113 ? 114 : n < 85 ? n : n + 1;
        d.Slice(Events, 114).Clear();
        d.Slice(Events, done).Fill(2);
        if (done > 0) d.Slice(Events + done, Math.Min(5, 114 - done)).Fill(1);
    }

    public void Rename(int i, string name)
    {
        var (old, _, entry) = Profiles[i];
        if (name.Length is < 1 or > 7 || !name.All(char.IsAsciiLetterOrDigit)) throw new ArgumentException(Tr("Nome: 1-7 lettere o numeri.", "Name: 1-7 letters or digits."));
        if (entry < 0) throw new ArgumentException(Tr("Il nome di un .nfs sciolto va cambiato partendo dal .psu.", "Rename needs a .psu, not a loose .nfs."));
        if (Profiles.Where((p, k) => k != i).Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ArgumentException(Tr("Nome già usato.", "Name already used."));
        Profile(i).Slice(4, old.Length + 1).Clear();
        Encoding.ASCII.GetBytes(name).CopyTo(Profile(i)[4..]);
        File.AsSpan(entry, 32).Clear();
        Encoding.ASCII.GetBytes(name + ".nfs").CopyTo(File.AsSpan(entry));
        Profiles[i] = (name, Profiles[i].Data, entry);
    }

    public static IEnumerable<string> Cars => Data.GetProperty("cars").EnumerateArray().Select(c => c[0].GetString()!);

    public void Inject(int i, int car)
    {
        foreach (var block in Data.GetProperty("cars")[car][1].EnumerateArray())
            Convert.FromHexString(block[1].GetString()!).CopyTo(Profile(i)[block[0].GetInt32()..]);
    }

    /// <summary>Pezzi, vernici, adesivi e bodykit. Senza advance la carriera resta (e parte resta bloccata).</summary>
    public void Unlock(int i, bool advance)
    {
        var d = Profile(i);
        var keep = new List<(int Off, int Len)> { (4, 20), (Car, CarLen), (Money, 4), (Style, 4), (0x79D5, 27 * 0x454), (0xEECD, 16), (0xF8ED, 12), (0xF935, 4) };
        foreach (int o in new[] { 0xF91D, 0xF8F9, 0xF911, 0xF905 }) keep.Add((o, 12));
        if (!advance) keep.Add((Events, 114));
        var old = new List<byte[]>();
        foreach (var k in keep) old.Add(d.Slice(k.Off, k.Len).ToArray());
        Convert.FromBase64String(Data.GetProperty("jeff").GetString()!).AsSpan(0, Size - 4).CopyTo(d);
        foreach (var r in Data.GetProperty("racer").EnumerateArray())
            Convert.FromBase64String(r[1].GetString()!).CopyTo(d[r[0].GetInt32()..]);
        for (int k = 0; k < keep.Count; k++) old[k].CopyTo(d[keep[k].Off..]);
        if (advance) d[Events + 113] = 0;
        d.Slice(0xF939, 128).Fill(1);
    }

    /// <summary>ID e icone dal salvataggio di destinazione, profili da questo.</summary>
    public byte[] ConvertTo(Save target)
    {
        if (Id == ".nfs" || target.Id == ".nfs") throw new InvalidDataException(Tr("Per convertire servono due .psu.", "Converting needs two .psu files."));
        var list = Entries(target.File).Where(e => !IsProfile(e)).Concat(Entries(File).Where(IsProfile)).ToList();
        var head = target.File[..512];
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4), list.Count);
        Seal();
        return head.Concat(list.SelectMany(e => e)).ToArray();
    }

    private static bool IsProfile(byte[] e) => (e[0] & 0x20) == 0 && Text(e, 64, 32).EndsWith(".nfs", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<byte[]> Entries(byte[] f)
    {
        for (int o = 512; o + 512 <= f.Length;)
        {
            int len = BinaryPrimitives.ReadInt32LittleEndian(f.AsSpan(o + 4));
            int n = 512 + ((f[o] & 0x20) != 0 ? 0 : (len + 1023) / 1024 * 1024);
            yield return f[o..Math.Min(f.Length, o + n)];
            o += n;
        }
    }

    public const int Mag = 0x79D5, MagSize = 0x454, Given = 0xEECD;
    public static readonly int[] StatOffsets = { 0xF8ED, 0xF8F1, 0xF8F5, 0xF91D, 0xF921, 0xF925, 0xF8F9, 0xF8FD, 0xF901, 0xF911, 0xF915, 0xF919, 0xF905, 0xF909, 0xF90D, 0xF935 };

    /// <summary>Il blocco auto attuale, oppure con sopra un'auto pronta o storia.</summary>
    public byte[] CarRecord(int i, int car = -1)
    {
        var copy = Profile(i).ToArray();
        if (car >= 0)
            foreach (var b in Data.GetProperty("cars")[car][1].EnumerateArray())
                Convert.FromHexString(b[1].GetString()!).CopyTo(copy, b[0].GetInt32());
        return copy.AsSpan(Car, CarLen).ToArray();
    }

    public void SetCarRecord(int i, byte[] record)
    {
        if (record.Length != CarLen) throw new InvalidDataException("File auto non valido / invalid car file.");
        var d = Profile(i);
        var hash = d.Slice(Car + 4, 4).ToArray();   // resta il nome interno dell'auto
        record.CopyTo(d[Car..]);
        hash.CopyTo(d[(Car + 4)..]);
    }

    public void Award(int i, int mag, bool on, byte[] car)
    {
        var d = Profile(i);
        int r = Mag + mag * MagSize;
        d[r] = (byte)(on ? 1 : 0);
        if (mag >= 11) { d[r + 1] = d[r]; d[Given + mag - 11] = d[r]; }
        if (!on) return;
        car.CopyTo(d[(r + 4)..]);
        Convert.FromHexString(Data.GetProperty("lay")[mag].GetString()!).CopyTo(d[(r + 0x33C)..]);
    }

    public void CopyFrom(int i, Save other, int j, IEnumerable<(int Off, int Len)> ranges)
    {
        foreach (var (o, n) in ranges) other.Profile(j).Slice(o, n).CopyTo(Profile(i)[o..]);
    }

    private byte[] Pack(IReadOnlyCollection<byte[]> list)
    {
        if (Id == ".nfs") throw new InvalidDataException("Serve un .psu / a .psu is required.");
        var head = File[..512];
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4), list.Count);
        return head.Concat(list.SelectMany(e => e)).ToArray();
    }

    private static string EntryName(byte[] e) => Text(e, 64, 32);
    public byte[] Only(int i) { Seal(); return Pack(Entries(File).Where(e => !IsProfile(e) || EntryName(e) == Profiles[i].Name + ".nfs").ToList()); }
    public byte[] Without(int i)
    {
        if (Profiles.Count < 2) throw new InvalidDataException("È l'unico profilo / only profile.");
        Seal();
        return Pack(Entries(File).Where(e => !IsProfile(e) || EntryName(e) != Profiles[i].Name + ".nfs").ToList());
    }
    public byte[] With(Save other)
    {
        if (other.Id == ".nfs") throw new InvalidDataException("Serve un .psu / a .psu is required.");
        Seal();
        var mine = Entries(File).ToList();
        var names = mine.Select(EntryName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        mine.AddRange(Entries(other.File).Where(e => IsProfile(e) && !names.Contains(EntryName(e))));
        return Pack(mine);
    }

    /// <summary>Cartella di salvataggio PCSX2 (memory card a cartelle) -> .psu.</summary>
    public static byte[] FolderToPsu(string folder)
    {
        var files = new DirectoryInfo(folder).GetFiles().Where(f => !f.Name.StartsWith('_')).ToArray();
        if (!files.Any(f => f.Name.Equals("icon.sys", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Scegli la cartella del salvataggio (con icon.sys) / pick the save folder.");
        var ms = new MemoryStream();
        void Entry(string name, int mode, int length, DateTime t)
        {
            var e = new byte[512];
            BinaryPrimitives.WriteUInt16LittleEndian(e, (ushort)mode);
            BinaryPrimitives.WriteInt32LittleEndian(e.AsSpan(4), length);
            foreach (int o in new[] { 8, 24 })
            {
                e[o + 1] = (byte)t.Second; e[o + 2] = (byte)t.Minute; e[o + 3] = (byte)t.Hour;
                e[o + 4] = (byte)t.Day; e[o + 5] = (byte)t.Month;
                BinaryPrimitives.WriteUInt16LittleEndian(e.AsSpan(o + 6), (ushort)t.Year);
            }
            Encoding.ASCII.GetBytes(name).CopyTo(e, 64);
            ms.Write(e);
        }
        var now = DateTime.Now;
        Entry(new DirectoryInfo(folder).Name, 0x8427, files.Length + 2, now);
        Entry(".", 0x8427, 0, now);
        Entry("..", 0x8427, 0, now);
        foreach (var f in files)
        {
            var data = System.IO.File.ReadAllBytes(f.FullName);
            Entry(f.Name, 0x8497, data.Length, f.LastWriteTime);
            ms.Write(data);
            ms.Write(new byte[(1024 - data.Length % 1024) % 1024]);
        }
        return ms.ToArray();
    }

    /// <summary>.psu -> cartella dentro la memory card a cartelle scelta.</summary>
    public static string PsuToFolder(byte[] psu, string parent)
    {
        string root = Path.GetFileName(Text(psu, 64, 32));
        if (root.Length == 0 || root.StartsWith('.')) throw new InvalidDataException(Tr("PSU non valido.", "Invalid PSU."));
        string dir = Path.Combine(parent, root);
        if (Directory.Exists(dir)) throw new IOException("La cartella esiste già / folder exists: " + dir);
        Directory.CreateDirectory(dir);
        foreach (var e in Entries(psu).Where(e => (e[0] & 0x20) == 0))
        {
            int len = BinaryPrimitives.ReadInt32LittleEndian(e.AsSpan(4));
            System.IO.File.WriteAllBytes(Path.Combine(dir, Path.GetFileName(EntryName(e))), e.AsSpan(512, len).ToArray());
        }
        return dir;
    }

    public static int StandardCars => Data.GetProperty("ncars").GetInt32();

    public static uint Checksum(ReadOnlySpan<byte> d)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in d) c = c << 8 ^ T[c >> 24 ^ b];
        for (int n = d.Length; n > 0; n >>= 8) c = c << 8 ^ T[(c >> 24 ^ (uint)n) & 255];
        return ~c;
    }

    public static Stream Resource(string name) => typeof(Save).Assembly.GetManifestResourceStream(name)!;
    private static JsonElement Load() { using var s = Resource("data.json"); return JsonDocument.Parse(s).RootElement; }
    private static string Text(byte[] d, int o, int n) => Encoding.ASCII.GetString(d, o, n).Split('\0')[0];
    private static uint[] Table() => Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i << 24;
        for (int k = 0; k < 8; k++) c = (c & 0x80000000) != 0 ? c << 1 ^ 0x04C11DB7 : c << 1;
        return c;
    }).ToArray();
}
