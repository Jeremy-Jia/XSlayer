using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace XSlayer;

internal record Choice(string Key,string Title)
{
    public override string ToString() => Title;
}
internal sealed class PanelDialog : Window
{
    private readonly StackPanel form = new() {Margin=new Thickness(22,14,22,22)};
    private PanelDialog(Window owner,string title)
    {
        Owner=owner; Style=(Style)FindResource(typeof(Window)); Title=title; Width=440; SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.CenterOwner; ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false; Content=form;
        form.Children.Add(new TextBlock {Text=title,FontSize=22,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,4)});
    }
    private ComboBox Select(string label,List<Choice> choices,string key)
    {
        form.Children.Add(new TextBlock {Text=label,Margin=new Thickness(0,13,0,5)});
        var cb=new ComboBox {ItemsSource=choices,SelectedItem=choices.Find(c=>c.Key==key)??choices.First()};
        form.Children.Add(cb); return cb;
    }
    private void Note(string note) => form.Children.Add(new TextBlock {Text=note,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,4),Foreground=(Brush)FindResource("Muted"),FontSize=12});
    private void Actions(Action save)
    {
        var row=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        var cancel=new Button {Content="取消",IsCancel=true};
        var apply=new Button {Content="应用",IsDefault=true,Style=(Style)FindResource("Action"),Margin=new Thickness(8,0,0,0)};
        apply.Click+=(_,_)=>
        {
            try { save();DialogResult=true; }
            catch(InvalidOperationException error) { MessageBox.Show(this,error.Message,Title,MessageBoxButton.OK,MessageBoxImage.Information); }
        };
        row.Children.Add(cancel); row.Children.Add(apply); form.Children.Add(row);
    }
    private static string Value(ComboBox box) => ((Choice)box.SelectedItem).Key;
    private static readonly Dictionary<string,double[]> Presets = new()
    {
        ["直通"] = [0, 0, 0, 0, 0],
        ["低频增强"] = [5, 2, 0, 0, 0],
        ["人声突出"] = [-2, -1, 2, 3, 0],
        ["明亮"] = [-1, 0, 0, 2, 4]
    };
    public static string PresetName(double[] values) =>
        Presets.FirstOrDefault(pair => pair.Value.SequenceEqual(values)).Key ?? "自定义";

    public static void Equalizer(Window owner, double[] gains, Action<double[]> apply)
    {
        var dlg = new PanelDialog(owner,"五段均衡器");
        var working = (double[])gains.Clone();
        var graph = new GainPlot { Height = 78, Margin = new Thickness(0, 8, 0, 0) };
        graph.Set(working); dlg.form.Children.Add(graph);
        var presets = Presets.Keys.Append("自定义").Select(name => new Choice(name, name)).ToList();
        var picker = dlg.Select("预设", presets, PresetName(working));
        Slider[] sliders = new Slider[5];
        bool syncing = false;
        for (int i = 0; i < sliders.Length; i++)
        {
            int band = i;
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            int hz = Mpv.Frequencies[i];
            string label = hz < 1000 ? hz + " Hz" : hz / 1000 + " kHz";
            row.Children.Add(new TextBlock {Text=label,Width=58});
            var value = new TextBlock { Width=54, TextAlignment=TextAlignment.Right };
            void UpdateLabel() => value.Text = working[band].ToString("+0;-0;0") + " dB";
            UpdateLabel(); DockPanel.SetDock(value,Dock.Right); row.Children.Add(value);
            var slider = new Slider { Minimum=-12, Maximum=12, TickFrequency=1, IsSnapToTickEnabled=true, Value=working[i] };
            System.Windows.Automation.AutomationProperties.SetName(slider,label);
            slider.ValueChanged += (_, _) =>
            {
                working[band] = Math.Round(slider.Value); UpdateLabel(); graph.Set(working);
                if (syncing) return;
                syncing = true;
                picker.SelectedItem = presets.First(p => p.Key == PresetName(working));
                syncing = false;
            };
            sliders[i] = slider; row.Children.Add(slider); dlg.form.Children.Add(row);
        }
        picker.SelectionChanged += (_, _) =>
        {
            if (syncing || !Presets.TryGetValue(Value(picker), out var preset)) return;
            syncing = true;
            for (int i = 0; i < sliders.Length; i++) sliders[i].Value = preset[i];
            syncing = false;
        };
        dlg.Note("调节范围为 ±12 dB。提升频段时会自动预留增益余量，选择「直通」可关闭均衡处理。");
        dlg.Actions(() => apply(working));
        dlg.ShowDialog();
    }
    public static bool Output(Window owner,Preferences prefs,JsonElement devices)
    {
        var dlg=new PanelDialog(owner,"音频输出设置");
        List<Choice> outputs=[new("auto","Windows 默认输出设备")];
        if(devices.ValueKind==JsonValueKind.Array)
            foreach(var d in devices.EnumerateArray())
                if(d.Field("name") is { } name && name.StartsWith("wasapi/")) outputs.Add(new(name,d.Field("description")??name));
        var device=dlg.Select("播放设备",outputs,prefs.Device);
        var access=dlg.Select("WASAPI 模式",[new("shared","共享模式"),new("exclusive","独占模式")],prefs.Exclusive?"exclusive":"shared");
        var rate=dlg.Select("请求采样率",Preferences.Rates.Select(r=>new Choice(r.ToString(),r==0?"自动协商":Fields.Khz(r))).ToList(),prefs.Rate.ToString());
        var format=dlg.Select("请求采样格式",[new("no","自动协商"),new("s16","16-bit PCM"),new("pcm24","24-bit PCM（32 位容器）"),new("s32","32-bit PCM"),new("float","32-bit Float")],prefs.Format);
        dlg.Note("主界面显示 WASAPI 实际接收的格式。共享模式通常跟随 Windows 混音器，独占模式取决于设备支持。");
        dlg.Actions(()=>{prefs.Device=Value(device);prefs.Exclusive=Value(access)=="exclusive";prefs.Rate=int.Parse(Value(rate));prefs.Format=Value(format);});
        return dlg.ShowDialog()==true;
    }
    public static void Tracks(Window owner,Mpv player)
    {
        var dlg=new PanelDialog(owner,"音轨与字幕");
        List<Choice> audio=[],subs=[new("no","关闭字幕")];
        string? file=null;
        var tracks=player.Json("track-list");
        if(tracks.ValueKind==JsonValueKind.Array)
        foreach(var t in tracks.EnumerateArray())
        {
            var type=t.Field("type"); if(type!="audio" && type!="sub") continue;
            var id=t.Field("id")!;
            string label=string.Join(" · ",new[]{(type=="audio"?"音轨 ":"字幕 ")+id,t.Field("title"),t.Field("lang"),t.Field("codec")}.Where(s=>!string.IsNullOrWhiteSpace(s)));
            (type=="audio"?audio:subs).Add(new(id,label));
        }
        var a=audio.Count>0?dlg.Select("音轨",audio,player.Get("aid")??""):null;
        var s=dlg.Select("字幕轨道",subs,player.Get("sid")??"no");
        var add=new Button {Content="加载本地字幕…",Margin=new Thickness(0,12,0,0),HorizontalAlignment=HorizontalAlignment.Left};
        add.Click+=(_,_)=>{
            var picker=new OpenFileDialog {Filter="字幕|*.srt;*.ass;*.ssa;*.vtt;*.sub;*.sup|所有文件|*.*"};
            if(picker.ShowDialog(dlg)==true){file=picker.FileName;add.Content=System.IO.Path.GetFileName(file);s.IsEnabled=false;}
        };
        dlg.form.Children.Add(add);
        dlg.Actions(()=>{if(a!=null)player.Set("aid",Value(a));if(file!=null)player.Command("sub-add",file,"select");else player.Set("sid",Value(s));});
        dlg.ShowDialog();
    }
}
