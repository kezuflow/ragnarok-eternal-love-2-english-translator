using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Ragnarok M: Eternal Love 2 English Patcher")]
[assembly: AssemblyProduct("Ragnarok M: Eternal Love 2 English Patcher")]
[assembly: AssemblyCompany("kezuflow")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

// The language list the game reads at startup, and where it sits inside resources.assets.
class LanguageConfig
{
    static readonly Encoding Latin = Encoding.GetEncoding(28591);
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly Regex Pattern = new Regex(@"\{\s*""_comment""[^\x00]*?""fallbackLanguage""[^\x00]*?\]\s*\}", RegexOptions.CultureInvariant);
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    readonly byte[] asset;
    readonly Dictionary<string, object> values;
    readonly string[] keys;
    public readonly int Index;
    public readonly int Length;
    public bool EnglishOn { get { return keys.Contains("English"); } }
    public bool EnglishDefault { get { return EnglishOn && (values["defaultLanguage"] as string) == "English"; } }

    public LanguageConfig(byte[] asset)
    {
        this.asset = asset;
        MatchCollection matches = Pattern.Matches(Latin.GetString(asset));
        if (matches.Count != 1) throw new InvalidDataException("Expected one language configuration. This game version may be unsupported.");
        Index = matches[0].Index;
        Length = matches[0].Length;
        // A patched configuration is shorter and padded with spaces, which can be reused.
        while (Index + Length < asset.Length && asset[Index + Length] == 32) Length++;

        values = Json.DeserializeObject(Utf8.GetString(asset, Index, matches[0].Length)) as Dictionary<string, object>;
        if (values == null || !values.ContainsKey("region") || (values["region"] as string) != "cn" ||
            !values.ContainsKey("languages") || !values.ContainsKey("defaultLanguage") || !values.ContainsKey("fallbackLanguage"))
            throw new InvalidDataException("Unexpected language configuration. No files changed.");
        var list = values["languages"] as object[];
        if (list == null) throw new InvalidDataException("Invalid language list. No files changed.");
        keys = list.Select(x => x as Dictionary<string, object>)
                   .Select(x => x != null && x.ContainsKey("key") ? x["key"] as string : null).ToArray();
        bool chineseOnly = keys.SequenceEqual(new[] { "ChineseSimplified" });
        bool withEnglish = keys.SequenceEqual(new[] { "ChineseSimplified", "English" });
        if (!chineseOnly && !withEnglish) throw new InvalidDataException("Unexpected language list. No files changed.");
    }

    // Returns a copy of the asset, the same size, with English listed and set as the default, or removed.
    // fallbackLanguage stays Chinese, so text without an English version still shows.
    public byte[] With(bool english)
    {
        var languages = ((object[])values["languages"]).Take(1).ToList();
        if (english) languages.Add(new Dictionary<string, object> { { "key", "English" }, { "label", "English" } });
        var updated = new Dictionary<string, object>(values);
        updated["languages"] = languages;
        updated["defaultLanguage"] = english ? "English" : "ChineseSimplified";
        updated["_comment"] = "cn"; // The long build note is shortened to make room.
        byte[] text = Utf8.GetBytes(Json.Serialize(updated));
        if (text.Length > Length) throw new InvalidDataException("Configuration is too large. No files changed.");
        byte[] result = (byte[])asset.Clone();
        for (int i = 0; i < Length; i++) result[Index + i] = 32;
        Buffer.BlockCopy(text, 0, result, Index, text.Length);
        return result;
    }

    // True if both assets are the same apart from their language configuration.
    public bool SameGameFile(LanguageConfig other)
    {
        if (asset.Length != other.asset.Length || Index != other.Index) return false;
        int end = Index + Math.Max(Length, other.Length);
        for (int i = 0; i < asset.Length; i++)
            if ((i < Index || i >= end) && asset[i] != other.asset[i]) return false;
        return true;
    }
}

static class Patcher
{
    public const string BackupSuffix = ".romel2-english.bak";
    static readonly Regex SavedLanguage = new Regex(@"\{[^{}]*""key""\s*:\s*""CurrentLang""[^{}]*""s""\s*:\s*""(?<value>[A-Za-z]*)""[^{}]*\}", RegexOptions.CultureInvariant);

    public static string FindGame()
    {
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
            string folder = Path.Combine(drive.Name, "TapTap", "PC Games", "737471");
            if (File.Exists(Path.Combine(folder, "recat_Data", "resources.assets"))) return folder;
        }
        return "";
    }

    static string Resolve(string path)
    {
        path = path.Trim().Trim('"');
        if (path.Length == 0) throw new IOException("Select the game folder containing recat_Data.");
        path = Path.GetFullPath(path);
        if (File.Exists(path) && Path.GetFileName(path).Equals("resources.assets", StringComparison.OrdinalIgnoreCase)) return path;
        string direct = Path.Combine(path, "recat_Data", "resources.assets");
        if (File.Exists(direct)) return direct;
        throw new IOException("Game not found there. Select the folder containing recat_Data, or its resources.assets file.");
    }

    public static LanguageConfig Read(string path)
    {
        return new LanguageConfig(File.ReadAllBytes(Resolve(path)));
    }

    public static GameText Text(string path) { return new GameText(Resolve(path)); }

    public static string SetEnglish(string path, bool on)
    {
        string asset = Resolve(path);
        byte[] current = File.ReadAllBytes(asset);
        var config = new LanguageConfig(current);
        var text = new GameText(asset);
        if (on ? config.EnglishDefault && (text.Applied || !text.Exists) : !config.EnglishOn && !text.HasChanges)
            return "Already " + (on ? "on" : "off") + ". No files changed.";
        if (Process.GetProcessesByName("recat").Length != 0) throw new IOException("Close the game first, then try again.");

        if (on)
        {
            if (text.Exists) text.Apply();
            if (!config.EnglishDefault)
            {
                byte[] patched = config.With(true);
                if (!config.EnglishOn) SaveBackup(asset, current);
                Replace(asset, current, patched);
            }
            bool saved = SaveEnglishChoice(asset);
            if (!text.Exists) return "English is on, but the game has not downloaded its text yet. Start the game once, close it, then add the full translation here.";
            return saved
                ? "English is on, with the full translation. Start the game."
                : "English is on. If the game still opens in Chinese, open Settings (设置) > 功能 > 语言 and choose English.";
        }
        text.Undo();
        if (!config.EnglishOn) return "The game's original text was restored.";
        byte[] original = FindOriginal(asset, config);
        Replace(asset, current, original ?? config.With(false));
        return original != null
            ? "English is off. The original game file was restored."
            : "English is off. No matching backup was found, so English was removed from the language list instead.";
    }

    // The game remembers the player's language, and that wins over the default. A saved Chinese choice is
    // switched to English, as the in-game menu does. Returns false if the saved choice could not be updated.
    static bool SaveEnglishChoice(string asset)
    {
        string prefs = Path.Combine(Path.GetDirectoryName(asset), "Persistent", "Prefs", "global.json");
        try
        {
            if (!File.Exists(prefs)) return true; // Nothing saved yet, so the default applies.
            var utf8 = new UTF8Encoding(false, true);
            byte[] current = File.ReadAllBytes(prefs);
            string text = utf8.GetString(current);
            if (!text.Contains("\"CurrentLang\"")) return true;
            MatchCollection saved = SavedLanguage.Matches(text);
            if (saved.Count != 1) return false;
            Group value = saved[0].Groups["value"];
            if (value.Value == "English") return true;
            Replace(prefs, current, utf8.GetBytes(text.Remove(value.Index, value.Length).Insert(value.Index, "English")));
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (ArgumentException) { return false; }
    }

    static void SaveBackup(string asset, byte[] current)
    {
        string backup = asset + BackupSuffix;
        // A backup from an older game version is kept under a new name.
        if (File.Exists(backup) && !File.ReadAllBytes(backup).SequenceEqual(current))
            File.Move(backup, backup + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".old");
        if (!File.Exists(backup)) File.Copy(asset, backup, false);
        if (!File.ReadAllBytes(backup).SequenceEqual(current)) throw new IOException("Backup verification failed. The game was not changed.");
    }

    // Only a backup of this exact game version is used, so a game update is never overwritten.
    static byte[] FindOriginal(string asset, LanguageConfig current)
    {
        foreach (string file in Directory.GetFiles(Path.GetDirectoryName(asset), "resources.assets.*"))
        {
            if (!file.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                byte[] data = File.ReadAllBytes(file);
                var saved = new LanguageConfig(data);
                if (!saved.EnglishOn && saved.SameGameFile(current)) return data;
            }
            catch (InvalidDataException) { }
            catch (ArgumentException) { }
        }
        return null;
    }

    public static void Replace(string asset, byte[] expected, byte[] data)
    {
        string temp = asset + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            if (!File.ReadAllBytes(asset).SequenceEqual(expected)) throw new IOException("The game file changed while patching. Try again.");
            File.Replace(temp, asset, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        if (!File.ReadAllBytes(asset).SequenceEqual(data)) throw new IOException("Verification failed. Repair the game in TapTap.");
    }
}

class MainForm : Form
{
    readonly TextBox pathBox = new TextBox { Left = 18, Top = 40, Width = 480 };
    readonly Label state = new Label { Left = 18, Top = 78, Width = 582, Height = 28 };
    readonly Button turnOn = new Button { Text = "Turn English on", Left = 18, Top = 114, Width = 200, Height = 36 };
    readonly Button turnOff = new Button { Text = "Turn English off (Chinese only)", Left = 230, Top = 114, Width = 220, Height = 36 };
    readonly Label message = new Label { Left = 18, Top = 164, Width = 582, Height = 56 };

    public MainForm()
    {
        Text = "Ragnarok M: Eternal Love 2 English Patcher";
        Font = new Font("Segoe UI", 9f);
        state.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        ClientSize = new Size(620, 232);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        var label = new Label { Text = "Game folder", Left = 18, Top = 16, Width = 470 };
        var browse = new Button { Text = "Browse...", Left = 510, Top = 38, Width = 90, Height = 27 };
        browse.Click += delegate
        {
            using (var dialog = new OpenFileDialog { FileName = "resources.assets", Filter = "Unity asset (resources.assets)|resources.assets", Title = "Select recat_Data\\resources.assets" })
                if (dialog.ShowDialog(this) == DialogResult.OK) pathBox.Text = dialog.FileName;
        };
        turnOn.Click += delegate { Change(true); };
        turnOff.Click += delegate { Change(false); };
        Controls.AddRange(new Control[] { label, pathBox, browse, state, turnOn, turnOff, message });
        pathBox.Text = Patcher.FindGame();
        pathBox.TextChanged += delegate { ShowState(); };
        ShowState();
    }

    void ShowState()
    {
        turnOn.Enabled = turnOff.Enabled = false;
        try
        {
            LanguageConfig config = Patcher.Read(pathBox.Text);
            GameText text = Patcher.Text(pathBox.Text);
            bool full = text.Applied;
            state.Text = config.EnglishDefault ? (full ? "English is ON" : "English is ON, without the full translation") :
                config.EnglishOn ? "English is ON, but Chinese is the default" : "English is OFF (Chinese only)";
            state.ForeColor = config.EnglishOn ? Color.DarkGreen : Color.Firebrick;
            turnOn.Text = !config.EnglishOn ? "Turn English on" : !config.EnglishDefault ? "Make English the default" : "Add the full translation";
            turnOn.Enabled = !config.EnglishDefault || (!full && text.Exists);
            turnOff.Enabled = config.EnglishOn || text.HasChanges;
            message.Text = "Close the game before changing this.";
        }
        catch (Exception e)
        {
            state.Text = "Game not ready";
            state.ForeColor = Color.DimGray;
            message.Text = e.Message;
        }
    }

    void Change(bool on)
    {
        string result;
        Cursor = Cursors.WaitCursor;
        try { result = Patcher.SetEnglish(pathBox.Text, on); }
        catch (Exception e) { result = e.Message; }
        ShowState();
        Cursor = Cursors.Default;
        message.Text = result;
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0) return RunCommand(args);
        Application.EnableVisualStyles();
        Application.Run(new MainForm());
        return 0;
    }

    static string StatusText(LanguageConfig config, GameText text)
    {
        return config.EnglishDefault ? (text.Applied ? "on" : "on, without the full translation") : config.EnglishOn ? "on, Chinese is the default" : "off";
    }

    // Optional: RagnarokEnglishPatcher.exe status|on|off [game folder]
    static int RunCommand(string[] args)
    {
        try
        {
            string path = args.Length > 1 ? args[1] : Patcher.FindGame();
            if (args[0] == "status") Console.WriteLine(StatusText(Patcher.Read(path), Patcher.Text(path)));
            else if (args[0] == "on" || args[0] == "off") Console.WriteLine(Patcher.SetEnglish(path, args[0] == "on"));
            else throw new ArgumentException("Use: status, on or off, then the game folder.");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e.Message); return 1; }
    }
}
