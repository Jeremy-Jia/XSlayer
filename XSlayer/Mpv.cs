using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace XSlayer;

internal sealed class Mpv : IDisposable
{
    private const string Library = "libmpv-2.dll";
    private const UnmanagedType Utf8 = UnmanagedType.LPUTF8Str;
    [DllImport(Library)] private static extern nint mpv_create();
    [DllImport(Library)] private static extern int mpv_initialize(nint h);
    [DllImport(Library)] private static extern int mpv_set_option_string(nint h, [MarshalAs(Utf8)] string name, [MarshalAs(Utf8)] string value);
    [DllImport(Library)] private static extern int mpv_set_property_string(nint h, [MarshalAs(Utf8)] string name, [MarshalAs(Utf8)] string value);
    [DllImport(Library)] private static extern nint mpv_get_property_string(nint h, [MarshalAs(Utf8)] string name);
    [DllImport(Library)] private static extern int mpv_command(nint h, nint[] args);
    [DllImport(Library)] private static extern nint mpv_wait_event(nint h, double timeout);
    [DllImport(Library)] private static extern nint mpv_error_string(int error);
    [DllImport(Library)] private static extern void mpv_free(nint data);
    [DllImport(Library)] private static extern void mpv_terminate_destroy(nint h);

    // libmpv returns the current block's measured levels as filter metadata.
    private const string Meter = "@level:lavfi=[astats=metadata=1:reset=1:measure_perchannel=Peak_level+RMS_level:measure_overall=none]";
    private nint handle;
    public Mpv(nint window, Preferences settings)
    {
        handle = mpv_create();
        if (handle == 0) throw new InvalidOperationException("无法创建播放引擎");
        try
        {
            Option("config", "no"); Option("load-scripts", "no"); Option("ytdl", "no");
            Option("idle", "yes"); Option("terminal", "no"); Option("osc", "no");
            Option("input-default-bindings", "no"); Option("input-vo-keyboard", "no");
            Option("audio-display", "no"); Option("audio-client-name", "XSlayer");
            Option("wid", window.ToString()); Option("vo", "gpu-next,gpu,direct3d");
            Option("hwdec", "auto-safe"); Option("osd-level", "0");
            Option("ao", "wasapi"); Option("audio-fallback-to-null", "no");
            Option("audio-device", settings.Device); Option("audio-exclusive", settings.Exclusive ? "yes" : "no");
            Option("audio-samplerate", settings.Rate.ToString());
            if (settings.SampleFormat != "no") Option("audio-format", settings.SampleFormat);
            Option("af", Filters(settings, settings.Equalizer));
            Option("speed", settings.Speed.ToString(CultureInfo.InvariantCulture));
            Option("volume", settings.Volume.ToString(CultureInfo.InvariantCulture));
            Check(mpv_initialize(handle));
        }
        catch { Dispose(); throw; }
    }
    public static readonly int[] Frequencies = [80, 250, 1000, 4000, 12000];
    private static string Filters(Preferences settings, double[] gains)
    {
        var filters = new List<string>();
        if (gains.Any(g => g != 0))
        {
            // Allow headroom for overlapping boosts before returning to integer PCM.
            var eq = new List<string> { "volume=" + (-Math.Max(0, gains.Max())).ToString(CultureInfo.InvariantCulture) + "dB" };
            for (int i = 0; i < Frequencies.Length; i++)
                if (gains[i] != 0) eq.Add(FormattableString.Invariant($"equalizer=f={Frequencies[i]}:t=o:w=1:g={gains[i]}"));
            filters.Add("@tone:lavfi=[" + string.Join(",", eq) + "]");
        }
        if (settings.Filter24)
        {
            var resample = settings.Rate > 0 ? $"aresample={settings.Rate}," : "";
            const string pcm24 = "aeval=exprs='clip(round(val(ch)*8388608),-8388608,8388607)/8388608':c=same,aformat=sample_fmts=s32";
            filters.Add($"@pcm24:lavfi=[{resample}{pcm24}]");
        }
        filters.Add(Meter);
        return string.Join(",", filters);
    }
    public void ApplyEqualizer(Preferences settings, double[] gains) => Set("af", Filters(settings, gains));
    private void Option(string name, string value)
    {
        int error = mpv_set_option_string(handle, name, value);
        if (error < 0) throw new InvalidOperationException($"{name}={value} · {Error(error)}");
    }
    public static string Error(int code) => Marshal.PtrToStringUTF8(mpv_error_string(code)) ?? code.ToString();
    private static void Check(int code) { if (code < 0) throw new InvalidOperationException(Error(code)); }
    public void Set(string key, string value) => Check(mpv_set_property_string(handle, key, value));
    public string? Get(string key)
    {
        var ptr = mpv_get_property_string(handle, key);
        if (ptr == 0) return null;
        try { return Marshal.PtrToStringUTF8(ptr); } finally { mpv_free(ptr); }
    }
    public double Number(string key) => double.TryParse(Get(key), CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : 0;
    public JsonElement Json(string key) => Get(key) is { } raw ? JsonSerializer.Deserialize<JsonElement>(raw) : default;
    public void Command(params string[] args)
    {
        var pointers = new nint[args.Length + 1];
        try
        {
            for (int i = 0; i < args.Length; i++) pointers[i] = Marshal.StringToCoTaskMemUTF8(args[i]);
            Check(mpv_command(handle, pointers));
        }
        finally { foreach (var p in pointers) Marshal.FreeCoTaskMem(p); }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct EventHeader { public int Id, Error; public ulong Reply; public nint Data; }
    public (int Id, int Reason, int Error, long Entry) Poll()
    {
        var ev = Marshal.PtrToStructure<EventHeader>(mpv_wait_event(handle, 0));
        if (ev.Id == 7) return (ev.Id, Marshal.ReadInt32(ev.Data), Marshal.ReadInt32(ev.Data,4), Marshal.ReadInt64(ev.Data,8));
        return (ev.Id, 0, 0, 0);
    }
    public void Dispose()
    {
        if (handle != 0) { mpv_terminate_destroy(handle); handle = 0; }
    }
}
