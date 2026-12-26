using System.IO;
using System.Text.Json;

namespace XSlayer;

internal sealed class Preferences
{
    public string Device { get; set; } = "auto";
    public bool Exclusive { get; set; }
    public int Rate { get; set; }
    public string Format { get; set; } = "no";
    public int Volume { get; set; } = 65;
    public int Repeat { get; set; }
    public bool Scope { get; set; }
    public int? ArtworkMode { get; set; }
    public bool Shuffle { get; set; }
    public List<string> Favorites { get; set; } = [];
    public double[] Equalizer { get; set; } = new double[5];
    public double Speed { get; set; } = 1;
    public List<string> Queue { get; set; } = [];
    public string? LastFile { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public bool Filter24 => Format == "pcm24";
    [System.Text.Json.Serialization.JsonIgnore] public string SampleFormat => Filter24 ? "s32" : Format;
    public static readonly int[] Rates = [0,44100,48000,88200,96000,176400,192000,352800,384000];
    public static readonly string[] Formats = ["no","s16","pcm24","s32","float"];
    private static string SettingsFile => Path.Combine(Environment.GetEnvironmentVariable("XSLAYER_PROFILE_DIR") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XSlayer"), "settings.json");
    public static Preferences Read()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(SettingsFile)) ?? new();
            if (!Rates.Contains(s.Rate)) s.Rate = 0;
            if (!Formats.Contains(s.Format)) s.Format = "no";
            if (s.Device is null || !s.Device.StartsWith("wasapi/")) s.Device = "auto";
            s.Volume = Math.Clamp(s.Volume,0,100); s.Repeat = Math.Clamp(s.Repeat,0,2);
            s.Queue ??= [];
            s.Favorites ??= [];
            if (s.Equalizer?.Length != 5) s.Equalizer = new double[5];
            for (int i = 0; i < s.Equalizer.Length; i++) s.Equalizer[i] = Math.Clamp(s.Equalizer[i], -12, 12);
            s.ArtworkMode = Math.Clamp(s.ArtworkMode ?? (s.Scope ? 2 : 0), 0, 2);
            if (!PlaybackSpeeds.Contains(s.Speed)) s.Speed = 1;
            return s;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }
    public void Save()
    {
        string tmp = SettingsFile + "." + Environment.ProcessId + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
            File.WriteAllText(tmp, JsonSerializer.Serialize(this)); File.Move(tmp, SettingsFile, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    public static readonly double[] PlaybackSpeeds = [0.5, 0.75, 1, 1.25, 1.5, 2];
}
internal sealed partial class MediaItem(string path) : System.ComponentModel.INotifyPropertyChanged
{
    public string Path { get; } = path;
    public string Name => Title ?? System.IO.Path.GetFileNameWithoutExtension(Path);
    public string Extension => System.IO.Path.GetExtension(Path).TrimStart('.').ToUpperInvariant();
    public string Icon => Movies.Contains(System.IO.Path.GetExtension(Path)) ? "\uE714" : "\uE8D6";
    public static readonly HashSet<string> Movies = new(".mp4 .mkv .mov .webm .avi .m4v .mpg .mpeg .ts .m2ts .mts .wmv .flv .vob .ogv .mxf .3gp .asf".Split(' '),StringComparer.OrdinalIgnoreCase);
    public static readonly HashSet<string> Audio = new(".flac .wav .wave .aif .aiff .aifc .alac .m4a .aac .mp3 .opus .ogg .oga .wv .ape .dsf .dff .wma .caf .mka .ac3 .dts .tak .tta .mp2 .dsd .w64 .rf64 .bwf .aob .amr .mpc .weba .spx".Split(' '),StringComparer.OrdinalIgnoreCase);
    public static bool Media(string path) => Audio.Contains(System.IO.Path.GetExtension(path)) || Movies.Contains(System.IO.Path.GetExtension(path));
}
internal static class Fields
{
    public static string? Field(this JsonElement obj,string key) => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key,out var v) ? v.ToString() : null;
    public static string Khz(int rate) => $"{rate / 1000d:0.###} kHz";
    public static string Clock(double sec) => TimeSpan.FromSeconds(Math.Max(0,sec)).ToString(sec >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
}
