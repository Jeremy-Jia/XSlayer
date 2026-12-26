using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace XSlayer;

public partial class PlayerWindow
{
    private readonly Queue<MediaItem> unread = new();
    private readonly HashSet<string> favorites = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<MediaItem> shuffled = new();
    private readonly Stack<MediaItem> back = new();
    private ICollectionView libraryView = null!;
    private MediaItem? coverFor;
    private bool reading, onlyFavorites, favoritePlayback, closing;
    private DateTimeOffset? sleepUntil;
    private MediaItem? DisplayItem => current ?? QueueList.SelectedItem as MediaItem;
    private static readonly int[] SleepMinutes = [0, 15, 30, 60, 90];

    private void InitializeLibrary()
    {
        favorites.UnionWith(prefs.Favorites);
        libraryView = CollectionViewSource.GetDefaultView(items);
        libraryView.Filter = VisibleItem;
        QueueList.ItemsSource = libraryView;
        foreach (var path in prefs.Queue.Where(System.IO.File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)) AddItem(path);
        QueueList.SelectedItem = items.FirstOrDefault(i => i.Path == prefs.LastFile) ?? items.FirstOrDefault();
        QueueList.SelectionChanged += (_,_) => { if (current == null) ShowItem(); };
        SpeedBox.ItemsSource = Preferences.PlaybackSpeeds.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture) + "×");
        SpeedBox.SelectedIndex = Array.IndexOf(Preferences.PlaybackSpeeds, prefs.Speed);
        TimerBox.ItemsSource = SleepMinutes.Select(v => v == 0 ? "关闭" : v + " 分钟");
        TimerBox.SelectedIndex = 0;
        UpdateEq(); UpdateLibrary(); ShowItem();
    }
    private MediaItem AddItem(string path)
    {
        var item = new MediaItem(path);
        item.SetFavorite(favorites.Contains(path));
        items.Add(item);
        unread.Enqueue(item);
        return item;
    }
    private async void ReadLibrary()
    {
        if (reading) return;
        reading = true;
        try
        {
            while (!closing && unread.TryDequeue(out var item))
            {
                var tags = await Task.Run(item.ReadTags);
                if (closing) return;
                item.Apply(tags);
                if (Search.Text.Length > 0) UpdateLibrary();
                if (DisplayItem == item) { ShowItem(); if (loaded) Metadata(); }
            }
        }
        finally { reading = false; }
    }
    private bool VisibleItem(object obj)
    {
        if (obj is not MediaItem item || (onlyFavorites && !item.Favorite)) return false;
        string query = Search.Text.Trim();
        return query.Length == 0 || new[] { item.Name, item.Artist, item.Album, System.IO.Path.GetFileName(item.Path) }
            .Any(s => s?.Contains(query, StringComparison.OrdinalIgnoreCase) == true);
    }
    private void UpdateLibrary()
    {
        libraryView.Refresh();
        int count = QueueList.Items.Count;
        QueueCount.Text = items.Count.ToString();
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        Empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = Search.Text.Length > 0 ? "没有匹配的媒体" : onlyFavorites ? "还没有收藏" : "媒体库为空";
        EmptyHint.Text = Search.Text.Length > 0 ? "试试歌名、艺人或专辑名" : onlyFavorites ? "点按歌曲右侧的心形即可收藏" : "打开文件，或将文件夹拖到窗口中";
        AllTab.Background = (Brush)FindResource(onlyFavorites ? "Panel" : "Selected");
        FavoriteTab.Background = (Brush)FindResource(onlyFavorites ? "Selected" : "Panel");
        AllTab.Foreground = (Brush)FindResource(onlyFavorites ? "Muted" : "Text");
        FavoriteTab.Foreground = (Brush)FindResource(onlyFavorites ? "Text" : "Muted");
    }
    private void SearchChanged(object sender, TextChangedEventArgs e) { if (libraryView != null) UpdateLibrary(); }
    private void AllClick(object sender, RoutedEventArgs e) { onlyFavorites = false; UpdateLibrary(); }
    private void FavoritesClick(object sender, RoutedEventArgs e) { onlyFavorites = true; UpdateLibrary(); }
    private void FavoriteClick(object sender, RoutedEventArgs e)
    {
        var item = (sender as Button)?.Tag as MediaItem ?? DisplayItem;
        if (item == null) return;
        item.SetFavorite(!item.Favorite);
        if (item.Favorite) favorites.Add(item.Path); else favorites.Remove(item.Path);
        UpdateLibrary(); ShowItem(); Persist();
        e.Handled = true;
    }
    private void ShowItem()
    {
        var item = DisplayItem;
        HeroHeart.IsEnabled = item != null;
        HeroHeart.Content = item?.Heart ?? "\uEB51";
        HeroHeart.ToolTip = item?.FavoriteAction ?? "收藏当前媒体";
        HeroHeart.Foreground = (Brush)FindResource(item?.Favorite == true ? "Accent" : "Text");
        HeroArtist.Text = item == null ? "选择音乐或视频，开始播放" : item.Byline.Length > 0 ? item.Byline : item.Extension + "  ·  本地文件";
        if (item?.Title != null || !loaded) Song.Text = item?.Name ?? "播放室";
        FooterTitle.Text = item == null ? "尚未选择媒体" : Song.Text;
        FooterLine.Text = item?.Artist ?? (item == null ? "本地媒体" : item.Extension);
        if (!loaded) Details.Text = item != null && item.DurationLabel != "—" ? item.DurationLabel : "";
        if (item != null && current == item) { artist = item.Artist; sourceBits = item.Bits; }
        ShowCover(item);
        LoadLyrics(item);
    }
    private async void ShowCover(MediaItem? item)
    {
        if (coverFor != item || item == null || item.Thumbnail == null)
        {
            EmbeddedArt.Visibility = Visibility.Collapsed;
            CoverWash.Source = CoverImage.Source = null;
        }
        if (coverFor == item && CoverImage.Source != null) return;
        coverFor = item;
        if (item?.Thumbnail == null) return;
        CoverImage.Source = CoverWash.Source = item.Thumbnail;
        EmbeddedArt.Visibility = Visibility.Visible;
        var image = await Task.Run(item.ReadCover);
        if (!closing && coverFor == item && image != null) CoverImage.Source = CoverWash.Source = image;
    }
    private void HeroResized(object sender, SizeChangedEventArgs e)
    {
        HeroGrid.Clip = new RectangleGeometry(new Rect(e.NewSize), full ? 0 : 16, full ? 0 : 16);
    }
    private void ShuffleClick(object sender, RoutedEventArgs e)
    {
        prefs.Shuffle = !prefs.Shuffle; shuffled.Clear(); back.Clear();
        if (current != null) shuffled.Add(current);
        RepeatDisplay(); Persist();
    }
    private void UpdateEq()
    {
        EqPlot.Set(prefs.Equalizer);
        EqName.Text = PanelDialog.PresetName(prefs.Equalizer);
    }
    private void EqualizerClick(object sender, RoutedEventArgs e)
    {
        PanelDialog.Equalizer(this, prefs.Equalizer, gains =>
        {
            player?.ApplyEqualizer(prefs, gains);
            prefs.Equalizer = (double[])gains.Clone();
            UpdateEq(); Persist();
        });
    }
    private void SpeedChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SpeedBox.SelectedIndex < 0) return;
        prefs.Speed = Preferences.PlaybackSpeeds[SpeedBox.SelectedIndex];
        player?.Set("speed", prefs.Speed.ToString(CultureInfo.InvariantCulture));
        if (IsLoaded) Persist();
    }
    private void TimerChanged(object sender, SelectionChangedEventArgs e)
    {
        int minutes = TimerBox.SelectedIndex < 0 ? 0 : SleepMinutes[TimerBox.SelectedIndex];
        sleepUntil = minutes == 0 ? null : DateTimeOffset.UtcNow.AddMinutes(minutes);
        TimerLabel.Text = "睡眠定时";
    }
    private bool SleepExpired()
    {
        if (sleepUntil is not { } end) return false;
        var remaining = end - DateTimeOffset.UtcNow;
        if (remaining > TimeSpan.Zero)
        {
            TimerLabel.Text = "剩余 " + Fields.Clock(Math.Ceiling(remaining.TotalSeconds));
            return false;
        }
        TimerBox.SelectedIndex = 0;
        player?.Set("pause", "yes");
        return true;
    }
}
