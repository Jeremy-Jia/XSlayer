using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;

namespace XSlayer;

internal sealed partial class MediaItem
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public string? Title { get; private set; }
    public string? Artist { get; private set; }
    public string? Album { get; private set; }
    public int Bits { get; private set; }
    public string DurationLabel { get; private set; } = "—";
    public BitmapSource? Thumbnail { get; private set; }
    public string Byline => string.Join("  ·  ", new[] { Artist, Album }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public bool Favorite { get; private set; }
    public string Heart => Favorite ? "\uEB52" : "\uEB51";
    public string FavoriteAction => Favorite ? "移出收藏" : "加入收藏";
    public string TileColor => Movies.Contains(System.IO.Path.GetExtension(Path)) ? "#39454F" :
        Extension switch { "FLAC" => "#334E3C", "WAV" => "#414232", "MP3" => "#4D3941", _ => "#373D44" };

    public void SetFavorite(bool value)
    {
        Favorite = value;
        PropertyChanged?.Invoke(this, new(nameof(Heart)));
        PropertyChanged?.Invoke(this, new(nameof(FavoriteAction)));
    }

    internal record Tags(string? Title, string? Artist, string? Album, int Bits, double Duration, BitmapSource? Thumb);

    public Tags ReadTags()
    {
        try
        {
            using var file = TagLib.File.Create(Path);
            return new(file.Tag.Title, file.Tag.FirstPerformer, file.Tag.Album,
                file.Properties.BitsPerSample, file.Properties.Duration.TotalSeconds, LoadImage(file, 88));
        }
        catch (Exception) { return new(null, null, null, 0, 0, null); }
    }

    public BitmapSource? ReadCover()
    {
        try
        {
            using var file = TagLib.File.Create(Path);
            return LoadImage(file, 800);
        }
        catch (Exception) { return null; }
    }

    private static BitmapSource? LoadImage(TagLib.File file, int width)
    {
        var pictures = file.Tag.Pictures;
        var picture = pictures.FirstOrDefault(p => p.Type == TagLib.PictureType.FrontCover) ?? pictures.FirstOrDefault();
        if (picture == null || picture.Data.Count > 24 * 1024 * 1024) return null;
        try
        {
            using var stream = new MemoryStream(picture.Data.Data, writable: false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = width;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception) { return null; }
    }

    public void Apply(Tags tags)
    {
        Title = string.IsNullOrWhiteSpace(tags.Title) ? null : tags.Title;
        Artist = tags.Artist;
        Album = tags.Album;
        Bits = tags.Bits;
        Thumbnail = tags.Thumb;
        if(tags.Duration > 0) DurationLabel = Fields.Clock(tags.Duration);
        PropertyChanged?.Invoke(this, new(string.Empty));
    }
    public void SetDuration(double seconds)
    {
        if(seconds <= 0) return;
        DurationLabel = Fields.Clock(seconds);
        PropertyChanged?.Invoke(this, new(nameof(DurationLabel)));
    }
}
