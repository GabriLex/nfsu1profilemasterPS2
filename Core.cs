using System.Buffers.Binary;
using System.Text;
namespace Nfsu2Ps2;

/// <summary>Contenitore .psu: indipendente dal formato interno del salvataggio NFSU2.</summary>
public sealed class Save
{
    public static bool English;
    private static string Tr(string it, string en) => English ? en : it;
    public readonly byte[] File;
    public readonly string Id;

    public Save(byte[] file)
    {
        if (file.Length < 1024 || (file[0] & 0x20) == 0) throw new InvalidDataException(Tr("Non è un file .psu.", "Not a .psu file."));
        File = file;
        Id = Text(file, 64, 32);
    }

    public IEnumerable<(string Name, byte[] Data)> Files => Entries(File).Where(e => (e[0] & 0x20) == 0)
        .Select(e => (Text(e, 64, 32), e.AsSpan(512, Math.Min(e.Length - 512, BinaryPrimitives.ReadInt32LittleEndian(e.AsSpan(4)))).ToArray()));

    private static bool IsCareer(byte[] e) => (e[0] & 0x20) == 0 && e.Length >= 516 && Encoding.ASCII.GetString(e, 512, 4) == "20CM";

    /// <summary>Icone e prefisso ID (regione) dal salvataggio di destinazione; carriera e nome profilo da questo.</summary>
    public byte[] ConvertTo(Save target)
    {
        var mine = Entries(File).FirstOrDefault(IsCareer)
            ?? throw new InvalidDataException(Tr("Nessuna carriera nel file aperto.", "No career in the open file."));
        var theirs = Entries(target.File).FirstOrDefault(IsCareer)
            ?? throw new InvalidDataException(Tr("Il file di destinazione non contiene una carriera.", "The target file has no career."));
        int a = BinaryPrimitives.ReadInt32LittleEndian(mine.AsSpan(4)), b = BinaryPrimitives.ReadInt32LittleEndian(theirs.AsSpan(4));
        if (a != b) throw new InvalidDataException(Tr($"Versioni non compatibili: {a} e {b} byte.", $"Incompatible versions: {a} and {b} bytes."));
        if (Id.Length < 12 || target.Id.Length < 12) throw new InvalidDataException("ID");

        var name = Encoding.ASCII.GetBytes(target.Id[..12] + Id[12..]);   // es. BESLES-52725 + NOME
        byte[] Renamed(byte[] entry)
        {
            var copy = (byte[])entry.Clone();
            copy.AsSpan(64, 448).Clear();
            name.CopyTo(copy, 64);
            return copy;
        }
        var list = Entries(target.File).Select(e => IsCareer(e) ? Renamed(mine) : e).ToList();
        var head = Renamed(target.File[..512]);
        BinaryPrimitives.WriteInt32LittleEndian(head.AsSpan(4), list.Count);
        return head.Concat(list.SelectMany(e => e)).ToArray();
    }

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
            System.IO.File.WriteAllBytes(Path.Combine(dir, Path.GetFileName(Text(e, 64, 32))), e.AsSpan(512, len).ToArray());
        }
        return dir;
    }

    private static string Text(byte[] d, int o, int n) => Encoding.ASCII.GetString(d, o, n).Split('\0')[0];
}
