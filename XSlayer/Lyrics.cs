using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;

namespace XSlayer;

internal record LyricLine(double Time, string Text);
internal static partial class Lrc
{
    [GeneratedRegex(@"\[(\d{1,4}):([0-5]\d)(?:[.:](\d{1,3}))?\]")]
    private static partial Regex Stamp();
    [GeneratedRegex(@"\[offset\s*:\s*([+-]?\d+)\]", RegexOptions.IgnoreCase)]
    private static partial Regex Offset();
    public static LyricLine[] Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 2_000_000) throw new InvalidDataException("歌词文件超过 2 MB。");
        string text;
        try
        {
            using var reader = new StreamReader(stream, new UTF8Encoding(false,true), true, 4096, true);
            text = reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            stream.Position = 0;
            using var reader = new StreamReader(stream, Encoding.GetEncoding("GB18030"));
            text = reader.ReadToEnd();
        }
        double.TryParse(Offset().Match(text).Groups[1].Value, CultureInfo.InvariantCulture, out var milliseconds);
        List<LyricLine> result = [];
        foreach (string line in text.Split('\n'))
        {
            var stamps = Stamp().Matches(line);
            if (stamps.Count == 0) continue;
            var last = stamps[^1];
            string words = line[(last.Index + last.Length)..].Trim();
            foreach (Match stamp in stamps)
            {
                double time = 60 * int.Parse(stamp.Groups[1].Value) + int.Parse(stamp.Groups[2].Value);
                if (stamp.Groups[3].Success) time += int.Parse(stamp.Groups[3].Value.PadRight(3,'0')) / 1000d;
                result.Add(new(time - milliseconds / 1000d, words));
            }
        }
        return result.OrderBy(line => line.Time).ToArray();
    }
}

public partial class PlayerWindow
{
    private readonly Dictionary<string,string> attachedLyrics = new(StringComparer.OrdinalIgnoreCase);
    private MediaItem? lyricItem;
    private int lyricRequest, lyricIndex = int.MinValue;
    private LyricLine[] lyrics = [];
    private async void LoadLyrics(MediaItem? item, string? manual = null)
    {
        if (lyricItem == item && manual == null) return;
        lyricItem = item;
        int request = ++lyricRequest;
        lyrics = []; lyricIndex = int.MinValue;
        LyricCurrent.Text = item == null ? "等待选择媒体" : "未载入歌词"; LyricNext.Text = "";
        AttachLyrics.IsEnabled = item != null;
        if (item == null) return;
        string path = manual ?? attachedLyrics.GetValueOrDefault(item.Path) ?? Path.ChangeExtension(item.Path, ".lrc");
        try
        {
            var lines = await Task.Run(() => File.Exists(path) ? Lrc.Read(path) : []);
            if (closing || request != lyricRequest) return;
            if (lines.Length == 0)
            {
                if (manual != null) LyricCurrent.Text = "未找到带时间戳的歌词";
                return;
            }
            if (manual != null) attachedLyrics[item.Path] = manual;
            lyrics = lines; UpdateLyrics(loaded ? player?.Number("time-pos") ?? 0 : 0);
        }
        catch (Exception err) when (err is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (!closing && request == lyricRequest) LyricCurrent.Text = "歌词读取失败";
        }
    }
    private void AttachLyricsClick(object sender, RoutedEventArgs e)
    {
        if (DisplayItem is not { } item) return;
        var picker = new OpenFileDialog { Filter = "同步歌词|*.lrc", Title = "为当前媒体载入歌词" };
        if (picker.ShowDialog(this) == true) LoadLyrics(item,picker.FileName);
    }
    private void UpdateLyrics(double time)
    {
        if (lyrics.Length == 0) return;
        int low = 0, high = lyrics.Length;
        while (low < high)
        {
            int middle = low + (high-low)/2;
            if (lyrics[middle].Time <= time) low = middle + 1; else high = middle;
        }
        int index = low - 1;
        if (index == lyricIndex) return;
        lyricIndex = index;
        LyricCurrent.Text = index >= 0 ? lyrics[index].Text : "前奏";
        LyricNext.Text = low < lyrics.Length ? lyrics[low].Text : "";
    }
}
