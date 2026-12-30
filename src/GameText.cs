using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

// The game's English text: every line in 0_english.bin, and lang_english.bin, which points to each line.
// Lines the game left in Chinese are replaced from data/english.tsv, built into this app.
class GameText
{
    const string TextName = "0_english.bin", IndexName = "lang_english.bin", ChineseName = "0_chinesesimplified.bin";
    const uint Unused = 0xffffffff;
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    readonly string folder, data, statePath;
    readonly string[] names = { TextName, IndexName };

    public GameText(string asset)
    {
        data = Path.GetDirectoryName(asset);
        folder = Path.Combine(data, "Persistent", "Windows", "res", "lua");
        statePath = Path.Combine(data, "translation" + Patcher.BackupSuffix + ".txt");
    }

    string Live(string name) { return Path.Combine(folder, name); }
    string Backup(string name) { return Path.Combine(data, name + Patcher.BackupSuffix); }

    // The game downloads its text on first start, so a new install may not have it yet.
    public bool Exists { get { return names.All(n => File.Exists(Live(n))) && File.Exists(Live(ChineseName)); } }

    // State file: hash of the table used, then the hashes of the two files this app wrote.
    string[] State()
    {
        string[] lines = File.Exists(statePath) ? File.ReadAllLines(statePath) : new string[0];
        return lines.Length == 3 ? lines : new[] { "", "", "" };
    }

    public bool Applied
    {
        get
        {
            string[] state = State();
            return Exists && state[0] == Hash(Table()) &&
                names.Select((n, i) => Hash(File.ReadAllBytes(Live(n))) == state[i + 1]).All(x => x);
        }
    }

    // True if this app's text is in the game, from this version or an older one.
    public bool HasChanges
    {
        get
        {
            string[] state = State();
            return Exists && names.Where((n, i) => Hash(File.ReadAllBytes(Live(n))) == state[i + 1]).Any();
        }
    }

    public void Apply()
    {
        if (Applied) return;
        byte[][] current = names.Select(n => File.ReadAllBytes(Live(n))).ToArray();
        bool[] ours;
        byte[][] source = Originals(current, out ours);
        byte[][] result = Translate(source[0], source[1], File.ReadAllBytes(Live(ChineseName)));
        for (int i = 0; i < names.Length; i++)
        {
            if (ours[i]) continue;
            File.WriteAllBytes(Backup(names[i]), source[i]);
            if (!File.ReadAllBytes(Backup(names[i])).SequenceEqual(source[i])) throw new IOException("Backup verification failed. The game text was not changed.");
        }
        // Written first, so an interrupted change can still be recognised and undone.
        File.WriteAllLines(statePath, new[] { Hash(Table()), Hash(result[0]), Hash(result[1]) });
        Write(current, result);
    }

    // Puts the original text back. Text from a newer game version is left alone. Returns false if there was nothing to undo.
    public bool Undo()
    {
        if (!Exists || !File.Exists(statePath)) return false;
        byte[][] current = names.Select(n => File.ReadAllBytes(Live(n))).ToArray();
        bool[] ours;
        byte[][] source = Originals(current, out ours);
        if (ours.Any(x => x)) Write(current, source);
        File.Delete(statePath);
        return ours.Any(x => x);
    }

    // The files as the game shipped them: the backup where the live file is one this app wrote, otherwise the live file.
    byte[][] Originals(byte[][] current, out bool[] ours)
    {
        string[] state = State();
        ours = names.Select((n, i) => Hash(current[i]) == state[i + 1]).ToArray();
        var source = new byte[names.Length][];
        for (int i = 0; i < names.Length; i++)
        {
            if (ours[i] && !File.Exists(Backup(names[i]))) throw new IOException("The backup of the game text is missing. Repair the game in TapTap, then try again.");
            source[i] = ours[i] ? File.ReadAllBytes(Backup(names[i])) : current[i];
        }
        List<uint> offsets;
        Parse(source[0], out offsets);
        CheckIndex(source[1], new HashSet<uint>(offsets));
        return source;
    }

    void Write(byte[][] current, byte[][] result)
    {
        Patcher.Replace(Live(names[0]), current[0], result[0]);
        try { Patcher.Replace(Live(names[1]), current[1], result[1]); }
        catch { Patcher.Replace(Live(names[0]), result[0], current[0]); throw; }
    }

    static byte[][] Translate(byte[] text, byte[] index, byte[] chineseText)
    {
        var table = new Dictionary<string, string>();
        foreach (string line in Utf8.GetString(Table()).Split('\n'))
            if (line.Length > 17) table[line.Substring(0, 16)] = line.Substring(17).Replace('⏎', '\n');

        List<uint> offsets, unused;
        List<string> lines = Parse(text, out offsets), chinese = Parse(chineseText, out unused);
        bool aligned = lines.Count == chinese.Count;
        int changed = 0;
        var output = new MemoryStream();
        var moved = new Dictionary<uint, uint>();
        using (SHA256 sha = SHA256.Create())
            for (int i = 0; i < lines.Count; i++)
            {
                string english;
                if (table.TryGetValue(Key(sha, lines[i]), out english) ||
                    (aligned && table.TryGetValue(Key(sha, chinese[i] + "\0" + lines[i]), out english))) { lines[i] = english; changed++; }
                moved[offsets[i]] = (uint)output.Length;
                byte[] bytes = Utf8.GetBytes(lines[i]);
                output.Write(BitConverter.GetBytes((uint)bytes.Length), 0, 4);
                output.Write(bytes, 0, bytes.Length);
                output.Write(new byte[4], 0, -bytes.Length & 3);
            }
        output.WriteByte(0);
        if (changed == 0) throw new InvalidDataException("None of the game's text was recognised. This game version may be unsupported.");

        byte[] newIndex = (byte[])index.Clone();
        foreach (int at in Slots(index))
        {
            uint old = BitConverter.ToUInt32(index, at);
            if (old != Unused) Buffer.BlockCopy(BitConverter.GetBytes(moved[old]), 0, newIndex, at, 4);
        }
        List<uint> check;
        if (!Parse(output.ToArray(), out check).SequenceEqual(lines)) throw new InvalidDataException("The new text could not be verified. No files changed.");
        return new[] { output.ToArray(), newIndex };
    }

    // Each line is a length, the UTF-8 text, and padding to four bytes. One zero byte ends the file.
    static List<string> Parse(byte[] file, out List<uint> offsets)
    {
        var lines = new List<string>();
        offsets = new List<uint>();
        int end = file.Length - 1, at = 0;
        if (end < 4 || file[end] != 0) throw Unsupported();
        while (at < end)
        {
            if (at + 4 > end) throw Unsupported();
            long length = BitConverter.ToUInt32(file, at);
            if (at + 4 + length > end) throw Unsupported();
            offsets.Add((uint)at);
            try { lines.Add(Utf8.GetString(file, at + 4, (int)length)); }
            catch (ArgumentException) { throw Unsupported(); }
            at += 4 + (int)((length + 3) & ~3L);
        }
        return lines;
    }

    // Positions in the index that hold an offset into the text: two tables, in number order and in name order.
    static IEnumerable<int> Slots(byte[] index)
    {
        if (index.Length < 12 || index.Length % 4 != 0) throw Unsupported();
        long words = index.Length / 4, n = BitConverter.ToUInt32(index, 4);
        if (3 + 2 * n > words) throw Unsupported();
        long m = BitConverter.ToUInt32(index, (int)(2 + 2 * n) * 4);
        if (3 + 2 * n + 3 * m != words) throw Unsupported();
        var slots = new List<int>();
        for (long i = 2 + n; i < 2 + 2 * n; i++) slots.Add((int)i * 4);
        for (long i = 3 + 2 * n + 2 * m; i < words; i++) slots.Add((int)i * 4);
        return slots;
    }

    static void CheckIndex(byte[] index, HashSet<uint> offsets)
    {
        foreach (int at in Slots(index))
        {
            uint value = BitConverter.ToUInt32(index, at);
            if (value != Unused && !offsets.Contains(value))
                throw new InvalidDataException("The game's text files do not match each other. Start the game once so it can finish updating, close it, then try again.");
        }
    }

    static Exception Unsupported() { return new InvalidDataException("Unexpected text file. This game version may be unsupported."); }

    static string Key(SHA256 sha, string line) { return Hex(sha.ComputeHash(Utf8.GetBytes(line)), 8); }
    static string Hash(byte[] bytes) { using (SHA256 sha = SHA256.Create()) return Hex(sha.ComputeHash(bytes), 32); }

    static string Hex(byte[] bytes, int count)
    {
        var text = new StringBuilder(count * 2);
        for (int i = 0; i < count; i++) text.Append(bytes[i].ToString("x2"));
        return text.ToString();
    }

    static byte[] table;
    static byte[] Table()
    {
        if (table != null) return table;
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("english.tsv"))
        using (var copy = new MemoryStream()) { stream.CopyTo(copy); return table = copy.ToArray(); }
    }
}
