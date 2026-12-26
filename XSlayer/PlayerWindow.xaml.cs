using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace XSlayer;

public partial class PlayerWindow : Window
{
    private readonly ObservableCollection<MediaItem> items=[];
    private readonly Preferences prefs=Preferences.Read();
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(72) };
    private readonly string[] initialFiles;
    private Mpv? player;
    private MediaItem? current;
    private long entry;
    private bool loaded, seeking, updating, muted, full, video, modal, audioFailed;
    private WindowState priorState;
    private int ticks, sourceBits;
    private string? artist;
    private sealed record TrackSelection(string? Audio,string? Subtitle,string? ExternalSubtitle);
    private TrackSelection? restoreTracks;
    private double duration;
    [StructLayout(LayoutKind.Sequential)] private struct ScreenPoint { public int X,Y; }
    [DllImport("user32")] private static extern bool GetCursorPos(out ScreenPoint point);
    public PlayerWindow(string[] args)
    {
        initialFiles = args;
        InitializeComponent();
        InitializeLibrary();
        RepeatDisplay();
        Volume.Value = prefs.Volume;
        timer.Tick+=Tick; Loaded+=Ready; Closed+=ClosePlayer;
    }
    private void Ready(object sender,RoutedEventArgs e)
    {
        try
        {
            player=new Mpv(Video.Handle,prefs); Video.Visibility=Visibility.Hidden;
            RefreshView(); OutputSummary(); timer.Start(); ReadLibrary();
            if(initialFiles.Length>0) Import(initialFiles,true);
        }
        catch(Exception err) { Report("播放引擎启动失败",err.Message); }
    }
    private void ClosePlayer(object? sender,EventArgs e)
    {
        closing = true; timer.Stop(); Persist(); player?.Dispose(); player=null;
    }
    private void Persist()
    {
        prefs.Queue=items.Select(i=>i.Path).ToList(); prefs.LastFile=current?.Path??(QueueList.SelectedItem as MediaItem)?.Path;
        prefs.Favorites = favorites.ToList();
        prefs.Save();
    }
    private void Report(string title,string detail)
    {
        Status.Text=title; Details.Text=detail; Details.ToolTip=detail;
        FooterLine.Text=title+" · "+detail; FooterLine.ToolTip=FooterLine.Text;
    }
    private async void Import(IEnumerable<string> paths,bool play)
    {
        try
        {
            var found=await Task.Run(()=>{
                var result=new List<string>();
                var opts=new EnumerationOptions {RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System};
                foreach(var path in paths)
                {
                    if(Directory.Exists(path)) result.AddRange(Directory.EnumerateFiles(path,"*",opts).Where(MediaItem.Media).Order(StringComparer.OrdinalIgnoreCase));
                    else if(File.Exists(path)) result.Add(Path.GetFullPath(path));
                }
                return result;
            });
            if(!IsLoaded) return;
            var known=items.ToDictionary(x=>x.Path,StringComparer.OrdinalIgnoreCase);
            MediaItem? first=null;
            foreach(var path in found)
            {
                if(!known.TryGetValue(path,out var item)){item=AddItem(path);known.Add(path,item);}
                first??=item;
            }
            UpdateLibrary(); ReadLibrary();
            if(first==null){Report("未找到媒体","此位置没有可导入的音乐或视频。");return;}
            if(play || current==null) { favoritePlayback=false; Play(first); }
            Persist();
        }
        catch(Exception err) when(err is IOException or UnauthorizedAccessException or ArgumentException){Report("导入失败",err.Message);}
    }
    private void OpenFiles(object sender,RoutedEventArgs e) => PickFiles(true);
    private void AddFiles(object sender,RoutedEventArgs e) => PickFiles(false);
    private void PickFiles(bool play)
    {
        string patterns=string.Join(";",MediaItem.Audio.Concat(MediaItem.Movies).Order().Select(ext=>"*"+ext));
        var picker=new OpenFileDialog {Multiselect=true,Title="添加音乐或视频",Filter=$"音乐与视频|{patterns}|所有文件|*.*"};
        if(picker.ShowDialog(this)==true) Import(picker.FileNames,play || current==null || !loaded);
    }
    private void OpenFolder(object sender,RoutedEventArgs e)
    {
        var picker=new OpenFolderDialog {Title="添加媒体文件夹"}; if(picker.ShowDialog(this)==true)Import([picker.FolderName],false);
    }
    private void Dropped(object sender,DragEventArgs e)
    {
        if(e.Data.GetData(DataFormats.FileDrop) is string[] files) Import(files,true);
    }
    private void ResetDisplay()
    {
        loaded=false; video=false; audioFailed=false; duration=0; sourceBits=0; artist=null; Signal.Reset();
        updating=true; Seek.Value=0; Seek.Maximum=1; updating=false; Elapsed.Text=Duration.Text="0:00";
        Levels.Set(-72,-72); PeakText.Text="— dBFS"; HeroPlay.Content="▶  开始播放";
        OutputValue.Text="等待音频信号"; RefreshView(); PlayButton.Content="\uE768";
    }
    private void Play(MediaItem item,double start=0,bool paused=false,TrackSelection? tracks=null,bool remember=true)
    {
        if(player==null) return;
        if (prefs.Shuffle && current != null && current != item && remember) back.Push(current);
        shuffled.Add(item);
        ResetDisplay(); current=item; restoreTracks=tracks; Song.Text=item.Name; Song.ToolTip=item.Path; Details.Text=item.Extension;
        if (libraryView.Contains(item)) { QueueList.SelectedItem=item; QueueList.ScrollIntoView(item); }
        ShowItem(); Status.Text="正在载入";
        try
        {
            player.Set("pause",paused?"yes":"no");
            player.Command("loadfile",item.Path,"replace","-1","start="+start.ToString("0.###",CultureInfo.InvariantCulture));
            entry=(long)player.Number("playlist/0/id");
        }
        catch(Exception err){Report("无法打开",err.Message);}
    }
    private void FileLoaded()
    {
        if(player==null || current==null || !string.Equals(player.Get("path"),current.Path,StringComparison.OrdinalIgnoreCase))return;
        if(restoreTracks is { } tracks)
        {
            restoreTracks=null;
            if(tracks.Audio is { } aid)player.Set("aid",aid);
            if(tracks.ExternalSubtitle is { } file && File.Exists(file))
            {
                var existing=player.Json("track-list").EnumerateArray().FirstOrDefault(t=>
                    string.Equals(t.Field("external-filename"),file,StringComparison.OrdinalIgnoreCase));
                if(existing.Field("id") is { } id)player.Set("sid",id);
                else player.Command("sub-add",file,"select");
            }
            else if(tracks.Subtitle is { } sid && tracks.ExternalSubtitle==null)player.Set("sid",sid);
        }
        loaded=true; var v=player.Json("current-tracks/video");
        video=v.ValueKind==JsonValueKind.Object && !string.Equals(v.Field("albumart"),"True",StringComparison.OrdinalIgnoreCase) && !string.Equals(v.Field("image"),"True",StringComparison.OrdinalIgnoreCase);
        Song.Text=player.Get("metadata/by-key/title")??current.Name;
        duration=player.Number("duration"); Seek.Maximum=Math.Max(1,duration); Duration.Text=Fields.Clock(duration);
        current.SetDuration(duration);
        RefreshView(); ShowItem(); Metadata();
    }
    private void Tick(object? sender,EventArgs e)
    {
        if(player==null)return;
        if(full && GetCursorPos(out var screen))
        {
            var p=Root.PointFromScreen(new Point(screen.X,screen.Y));
            Transport.Visibility=p.Y>=Root.ActualHeight-90 && p.Y<=Root.ActualHeight && p.X>=0 && p.X<Root.ActualWidth
                ? Visibility.Visible : Visibility.Collapsed;
        }
        for(int i=0;i<128;i++)
        {
            var ev=player.Poll(); if(ev.Id==0)break;
            if(ev.Id==8)FileLoaded();
            if(ev.Id==7 && ev.Entry==entry)
            {
                if(ev.Reason==4){ResetDisplay();Report("播放失败",Mpv.Error(ev.Error)+" · 可在设置中切回默认设备和共享模式。");}
                if(ev.Reason==0){if(!Advance(1,true)){ResetDisplay();Status.Text="播放完毕";Details.Text=current?.Extension??"";}}
            }
        }
        SleepExpired();
        if(!loaded)return;
        bool paused=player.Get("pause")=="yes";
        PlayButton.Content=paused?"\uE768":"\uE769";
        HeroPlay.Content=paused?"▶  继续播放":"Ⅱ  暂停";
        Status.Text=audioFailed?"音频输出不可用":paused?"已暂停":"正在播放";
        if(!seeking)
        {
            updating=true; Seek.Value=player.Number("time-pos"); updating=false; Elapsed.Text=Fields.Clock(Seek.Value);
            UpdateLyrics(Seek.Value);
        }
        if(!paused)
        {
            var levels=player.Json("af-metadata/level");
            double Db(string key,double fallback) => double.TryParse(levels.Field("lavfi.astats."+key+".Peak_level"),CultureInfo.InvariantCulture,out double db)&&double.IsFinite(db)?db:fallback;
            var l=Db("1",-72); var r=Db("2",l);
            Levels.Set(l,r);
            double peak=Math.Max(l,r);
            PeakText.Text=peak<=-72?"−∞ dBFS":$"{peak:0.0} dBFS";
            if(!video && Signal.Visibility==Visibility.Visible) Signal.Sample(l,r,true);
        }
        else { Levels.Set(-72,-72); PeakText.Text="— dBFS"; }
        if(++ticks%12==0)Metadata();
    }
    private void Metadata()
    {
        if(player==null||!loaded)return;
        var source=player.Json("current-tracks/audio"); var output=player.Json("audio-out-params");
        List<string?> parts=[];
        if(video)parts.Add(player.Get("width")+" × "+player.Get("height"));
        string? codec=source.Field("codec");
        bool dsd=codec?.StartsWith("dsd_",StringComparison.Ordinal)==true;
        if(codec!=null)parts.Add(dsd?"DSD":codec.ToUpperInvariant());
        if(dsd)parts.Add("1-bit");else if(sourceBits>0)parts.Add(sourceBits+"-bit");
        if(int.TryParse(source.Field("demux-samplerate"),out var rate))
            parts.Add(dsd?$"{rate*8d/1000000:0.####} MHz":Fields.Khz(rate));
        if(player.Number("audio-bitrate") is >0 and var bitrate)parts.Add($"{bitrate/1000:0} kb/s");
        Details.Text=string.Join("  ·  ",parts.Where(s=>!string.IsNullOrWhiteSpace(s))); Details.ToolTip=Details.Text;
        FooterLine.Text = video ? Details.Text : artist ?? current?.Extension ?? "";
        audioFailed=source.ValueKind==JsonValueKind.Object && output.ValueKind!=JsonValueKind.Object && player.Get("audio-device")!=null && player.Get("current-ao")==null;
        if(int.TryParse(output.Field("samplerate"),out int hz))
        {
            string? fmt=output.Field("format");
            string label=fmt switch{"s16"=>"16-bit PCM","s32"=>"32-bit PCM","float"=>"32-bit Float","double"=>"64-bit Float","u8"=>"8-bit PCM",_=>fmt??"PCM"};
            OutputValue.Text=label+" / "+Fields.Khz(hz);
        }
        else OutputValue.Text=source.ValueKind==JsonValueKind.Object?"设备未就绪":"无音轨";
    }
    private void OutputSummary()
    {
        OutputMode.Text="WASAPI  ·  "+(prefs.Exclusive?"独占模式":"共享模式");
        if(prefs.Rate>0 || prefs.Format!="no")
            OutputMode.Text+="  ·  请求 "+string.Join(" / ",new[]{prefs.Format switch{"pcm24"=>"24-bit","s16"=>"16-bit","s32"=>"32-bit","float"=>"Float32",_=>null},prefs.Rate>0?Fields.Khz(prefs.Rate):null}.Where(v=>v!=null));
    }
    private void RefreshView()
    {
        Video.Visibility=video?Visibility.Visible:Visibility.Hidden; Art.Visibility=video?Visibility.Collapsed:Visibility.Visible;
        int mode=prefs.ArtworkMode ?? 0;
        ModeButton.Visibility=video?Visibility.Hidden:Visibility.Visible;
        ModeButton.Content=new[]{"封面视图  ›","唱盘视图  ›","电平轨迹  ›"}[mode];
        Signal.Scope=mode==2;
        Signal.Visibility=mode==0?Visibility.Collapsed:Visibility.Visible;
        HeroInfo.Visibility=mode==0?Visibility.Visible:Visibility.Collapsed;
        Signal.InvalidateVisual();
    }
    private void SwitchView(object sender,RoutedEventArgs e)
    {
        prefs.ArtworkMode=((prefs.ArtworkMode ?? 0)+1)%3; RefreshView();Persist();
    }
    private bool Advance(int delta,bool automatic=false)
    {
        var pool=favoritePlayback?items.Where(i=>i.Favorite).ToList():items.ToList();
        if(pool.Count==0)return false;
        if(automatic && prefs.Repeat==2 && current!=null && pool.Contains(current)){Play(current);return true;}
        if(prefs.Shuffle)
        {
            if(delta<0)
            {
                while(back.TryPop(out var previous))
                    if(pool.Contains(previous)){Play(previous,remember:false);return true;}
                return false;
            }
            var choices=pool.Where(i=>!shuffled.Contains(i) && i!=current).ToList();
            if(choices.Count==0)
            {
                if(automatic && prefs.Repeat==0)return false;
                shuffled.Clear();
                choices=pool.Where(i=>i!=current || pool.Count==1).ToList();
            }
            Play(choices[Random.Shared.Next(choices.Count)]);return true;
        }
        int index=current==null?-1:pool.IndexOf(current);
        int next=index+delta;
        if(automatic && next>=pool.Count && prefs.Repeat==0)return false;
        Play(pool[(next%pool.Count+pool.Count)%pool.Count]);return true;
    }
    private void PlayFromLibrary(MediaItem item)
    {
        favoritePlayback=onlyFavorites;
        if(prefs.Shuffle){shuffled.Clear();back.Clear();}
        Play(item);
    }
    private void ToggleClick(object sender,RoutedEventArgs e)
    {
        if(!loaded){if((QueueList.SelectedItem as MediaItem??QueueList.Items.Cast<MediaItem>().FirstOrDefault()) is { } i)PlayFromLibrary(i);else if(items.Count==0)OpenFiles(sender,e);return;}
        player?.Command("cycle","pause");
    }
    private void PlaySelection(object sender,MouseButtonEventArgs e){if(QueueList.SelectedItem is MediaItem i)PlayFromLibrary(i);}
    private void QueueKeys(object sender,KeyEventArgs e){if(e.Key==Key.Enter && QueueList.SelectedItem is MediaItem i){PlayFromLibrary(i);e.Handled=true;}if(e.Key==Key.Delete){RemoveSelected(sender,e);e.Handled=true;}}
    private void RemoveSelected(object sender,RoutedEventArgs e)
    {
        if(QueueList.SelectedItem is not MediaItem item)return;
        int index=items.IndexOf(item);items.Remove(item); favorites.Remove(item.Path); shuffled.Remove(item);
        if(current==item)
        {
            player?.Command("stop"); entry=-1; current=null; ResetDisplay(); Status.Text="待机";
            var next=items.Skip(index).Concat(items.Take(index)).FirstOrDefault(i=>!favoritePlayback || i.Favorite);
            if(next!=null) Play(next);
        }
        UpdateLibrary();ShowItem();Persist();
    }
    private void NextClick(object sender,RoutedEventArgs e)=>Advance(1);
    private void PreviousClick(object sender,RoutedEventArgs e)=>Advance(-1);
    private void RepeatClick(object sender,RoutedEventArgs e){prefs.Repeat=(prefs.Repeat+1)%3;RepeatDisplay();Persist();}
    private void RepeatDisplay()
    {
        string label=new[]{"顺序播放","列表循环","单曲循环"}[prefs.Repeat];
        RepeatButton.ToolTip=label+" · 切换"; RepeatButton.Content=prefs.Repeat==2?"\uE8ED":"\uE8EE";
        RepeatButton.Foreground=(System.Windows.Media.Brush)FindResource(prefs.Repeat>0?"Accent":"Muted");
        ShuffleButton.Foreground=(System.Windows.Media.Brush)FindResource(prefs.Shuffle?"Accent":"Muted");
        ShuffleButton.ToolTip=prefs.Shuffle?"关闭随机播放":"开启随机播放";
    }
    private void SeekDown(object sender,MouseButtonEventArgs e){seeking=true;}
    private void SeekUp(object sender,MouseButtonEventArgs e)=>CommitSeek();
    private void SeekLost(object sender,MouseEventArgs e)=>CommitSeek();
    private void CommitSeek(){if(!seeking)return;seeking=false;if(loaded)player?.Command("seek",Seek.Value.ToString(CultureInfo.InvariantCulture),"absolute+exact");}
    private void SeekChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(updating || !loaded)return;
        Elapsed.Text=Fields.Clock(Seek.Value);
        if(!seeking && Seek.IsKeyboardFocusWithin)player?.Command("seek",Seek.Value.ToString(CultureInfo.InvariantCulture),"absolute+exact");
    }
    private void VolumeChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        prefs.Volume=(int)Math.Round(e.NewValue);player?.Set("volume",prefs.Volume.ToString());Volume.ToolTip=prefs.Volume+"%";
    }
    private void MuteClick(object sender,RoutedEventArgs e){muted=!muted;player?.Set("mute",muted?"yes":"no");MuteButton.Content=muted?"\uE74F":"\uE767";}
    private void SettingsClick(object sender,RoutedEventArgs e)
    {
        modal=true;
        try
        {
            if(!PanelDialog.Output(this,prefs,player?.Json("audio-device-list")??default))return;
            var resume=loaded?current:null; var pos=player?.Number("time-pos")??0; bool pause=player?.Get("pause")=="yes";
            var tracks=resume==null?null:new TrackSelection(player?.Get("aid"),player?.Get("sid"),player?.Get("current-tracks/sub/external-filename"));
            timer.Stop(); player?.Dispose();player=null;ResetDisplay();
            player=new Mpv(Video.Handle,prefs);if(muted)player.Set("mute","yes");OutputSummary();Persist();timer.Start();
            if(resume!=null)Play(resume,pos,pause,tracks);
        }
        catch(Exception err){Report("输出设置失败",err.Message);}
        finally{modal=false;}
    }
    private void TracksClick(object sender,RoutedEventArgs e)
    {
        if(player==null||!loaded)return; modal=true;
        bool wasPaused=player.Get("pause")=="yes";
        try{player.Set("pause","yes");PanelDialog.Tracks(this,player);}
        catch(Exception err){Report("轨道设置失败",err.Message);}
        finally{modal=false;if(loaded && !wasPaused)player.Set("pause","no");}
    }
    private void FullClick(object sender,RoutedEventArgs e)
    {
        full=!full;
        if(full){priorState=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;}
        else{WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;ResizeMode=ResizeMode.CanResize;WindowState=priorState;}
        foreach(var part in new FrameworkElement[]{Header,Sidebar,Library})part.Visibility=full?Visibility.Collapsed:Visibility.Visible;
        SideColumn.Width=new GridLength(full?0:270);
        LibraryRow.Height=full?new GridLength(0):new GridLength(1,GridUnitType.Star);
        Body.Margin=full?new Thickness(0):new Thickness(22,16,22,12);
        Transport.Visibility=full?Visibility.Collapsed:Visibility.Visible; Keyboard.Focus(this);
    }
    private void Keys(object sender,KeyEventArgs e)
    {
        if(modal)return;
        if(e.Key==Key.F && Keyboard.Modifiers==ModifierKeys.Control && !full)
        { Search.Focus(); Search.SelectAll(); e.Handled=true; return; }
        if(Search.IsKeyboardFocusWithin)
        {
            if(e.Key==Key.Escape){Search.Clear();QueueList.Focus();e.Handled=true;}
            return;
        }
        if(e.Key==Key.F11 || (full && e.Key==Key.Escape)){FullClick(sender,e);e.Handled=true;}
        else if(e.Key==Key.Space){ToggleClick(sender,e);e.Handled=true;}
        else if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control){OpenFiles(sender,e);e.Handled=true;}
        else if(loaded && e.Key is Key.Left or Key.Right && !Volume.IsKeyboardFocusWithin && !Seek.IsKeyboardFocusWithin)
        {player?.Command("seek",e.Key==Key.Left?"-5":"5","relative");e.Handled=true;}
    }
    private void Minimize(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    private void Maximize(object sender,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    private void CloseWindow(object sender,RoutedEventArgs e)=>Close();
}
