// Hannibal Music for Windows: a photoreal turntable on the desktop that plays and controls whatever is playing
// (Spotify, Apple Music, browsers...) through Windows' own media controls.
// The window sits at the bottom of the window stack, right above the wallpaper, and is only as big as the turntable.
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace HannibalMusic;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var single = new Mutex(true, "HannibalMusic.SingleInstance", out bool first);
        if (!first) return;   // already running
        ApplicationConfiguration.Initialize();
        Application.Run(new PlayerForm());
    }
}

sealed class PlayerForm : Form
{
    const int W = 360, H = 301;                       // turntable size in logical pixels
    static readonly Color Key = Color.FromArgb(1, 1, 1); // see-through colour
    readonly WebView2 web = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 5000 };
    GlobalSystemMediaTransportControlsSessionManager? manager;
    GlobalSystemMediaTransportControlsSession? session;
    string lastArtKey = "", lastArt = "";
    string? engraving;
    string artMode = "color";   // album art: "color" (default) or "bw"
    bool ready;

    public PlayerForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Key;
        TransparencyKey = Key;
        TopMost = false;
        Text = "Hannibal Music";

        // optional settings: %APPDATA%\Hannibal Music\settings.json  {"left": 16, "top": 16, "engraving": "YOUR NAME", "albumArt": "color" | "bw"}
        double left = 16, top = 16;
        try
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Hannibal Music", "settings.json");
            if (File.Exists(f))
            {
                using var j = JsonDocument.Parse(File.ReadAllText(f));
                if (j.RootElement.TryGetProperty("left", out var l) && l.TryGetDouble(out var lv)) left = lv;
                if (j.RootElement.TryGetProperty("top", out var t) && t.TryGetDouble(out var tv)) top = tv;
                if (j.RootElement.TryGetProperty("engraving", out var en) && en.ValueKind == JsonValueKind.String)
                    engraving = Clean(en.GetString() ?? "");
                if (j.RootElement.TryGetProperty("albumArt", out var am) && am.ValueKind == JsonValueKind.String && am.GetString() == "bw")
                    artMode = "bw";
            }
        }
        catch { /* keep defaults */ }
        float s = DeviceDpi / 96f;
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Bounds = new Rectangle(wa.Left + (int)(left * s), wa.Top + (int)(top * s), (int)(W * s), (int)(H * s));

        web.Dock = DockStyle.Fill;
        web.DefaultBackgroundColor = Color.Transparent;
        Controls.Add(web);
        timer.Tick += async (_, _) => await Push();
    }

    // never take focus and never come in front of other windows
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 /* WS_EX_TOOLWINDOW */ | 0x08000000 /* WS_EX_NOACTIVATE */;
            return cp;
        }
    }
    protected override bool ShowWithoutActivation => true;

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    static readonly IntPtr HWND_BOTTOM = new(1);
    void SendToBottom() => SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE|NOMOVE|NOACTIVATE */);

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int WM_WINDOWPOSCHANGING = 0x0046, WM_ACTIVATE = 0x0006;
        if (m.Msg == WM_WINDOWPOSCHANGING && ready)
        {
            // keep the window pinned to the bottom of the stack
            var pos = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
            pos.hwndInsertAfter = HWND_BOTTOM;
            Marshal.StructureToPtr(pos, m.LParam, false);
        }
        else if (m.Msg == WM_ACTIVATE) SendToBottom();
    }
    [StructLayout(LayoutKind.Sequential)]
    struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        SendToBottom();
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hannibal Music", "WebView2");
        var env = await CoreWebView2Environment.CreateAsync(null, data);
        await web.EnsureCoreWebView2Async(env);
        var cw = web.CoreWebView2;
        cw.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;   // keep the page's memory small
        cw.Settings.AreDefaultContextMenusEnabled = false;
        cw.Settings.AreDevToolsEnabled = false;
        cw.Settings.IsStatusBarEnabled = false;
        cw.Settings.IsZoomControlEnabled = false;
        // the page talks to the app the same way it does on macOS (window.webkit.messageHandlers.cmd)
        await cw.AddScriptToExecuteOnDocumentCreatedAsync(
            "window.webkit={messageHandlers:{cmd:{postMessage:function(m){window.chrome.webview.postMessage(m);}}}};");
        await cw.AddScriptToExecuteOnDocumentCreatedAsync("window.VP_PLATFORM = \"windows\"; window.VP_ART_MODE = \"" + (artMode == "bw" ? "bw" : "color") + "\";");
        if (engraving != null)   // passed as a JSON string and shown with textContent, so any text is safe
            await cw.AddScriptToExecuteOnDocumentCreatedAsync("window.VP_ENGRAVING = " + JsonSerializer.Serialize(engraving) + ";");
        cw.SetVirtualHostNameToFolderMapping("player.hannibal", Path.Combine(AppContext.BaseDirectory, "VinylPlayer"), CoreWebView2HostResourceAccessKind.Deny);
        // stay on the bundled page: block any navigation or new window
        cw.NavigationStarting += (_, a) => { if (!a.Uri.StartsWith("https://player.hannibal/")) a.Cancel = true; };
        cw.NewWindowRequested += (_, a) => a.Handled = true;
        cw.WebMessageReceived += async (_, a) => await OnCommand(a.WebMessageAsJson);
        cw.NavigationCompleted += async (_, _) => { ready = true; await Push(); };
        web.Source = new Uri("https://player.hannibal/index.html");

        manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        manager.CurrentSessionChanged += (_, _) => BeginInvoke(async () => { Hook(); await Push(); });
        manager.SessionsChanged += (_, _) => BeginInvoke(async () => { Hook(); await Push(); });
        Hook();
        timer.Start();
    }

    // prefer Spotify, then whatever Windows says is playing now
    void Hook()
    {
        if (manager == null) return;
        var next = manager.GetSessions().FirstOrDefault(x => x.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
                   ?? manager.GetCurrentSession();
        if (next == session) return;
        if (session != null)
        {
            session.MediaPropertiesChanged -= OnChanged;
            session.PlaybackInfoChanged -= OnChanged;
        }
        session = next;
        if (session != null)
        {
            session.MediaPropertiesChanged += OnChanged;
            session.PlaybackInfoChanged += OnChanged;
        }
    }
    void OnChanged(GlobalSystemMediaTransportControlsSession s, object e) => BeginInvoke(async () => await Push());

    // same format as the macOS script: player<US>state<US>title<US>artist<US>album<US>art<US>position<US>duration<US>volume
    async Task Push()
    {
        if (!ready) return;
        string line;
        try { line = await Read(); }
        catch { line = Join("none", "stopped", "Not Playing", "", "", "", "", "", ""); }
        await web.CoreWebView2.ExecuteScriptAsync("window.update && window.update(" + JsonSerializer.Serialize(line) + ")");
    }

    async Task<string> Read()
    {
        if (session == null) { timer.Interval = 15000; return Join("none", "stopped", "Not Playing", "", "", "", "", "", ""); }
        var props = await session.TryGetMediaPropertiesAsync();
        var info = session.GetPlaybackInfo();
        var tl = session.GetTimelineProperties();
        bool playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        // Windows announces changes itself (events above); the timer is only a slow safety net
        timer.Interval = playing ? 5000 : 15000;
        var pos = tl.Position;
        if (playing) pos += DateTimeOffset.Now - tl.LastUpdatedTime;    // timeline is a snapshot
        var dur = tl.EndTime - tl.StartTime;
        if (dur > TimeSpan.Zero && pos > dur) pos = dur;

        var key = props.Title + "\u0001" + props.Artist + "\u0001" + props.AlbumTitle;
        if (key != lastArtKey)
        {
            lastArtKey = key;
            lastArt = props.Thumbnail != null ? await Thumb(props.Thumbnail) : "";
        }
        var player = session.SourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase) ? "spotify" : "music";
        Volume.Target = AppProcess(session.SourceAppUserModelId);
        int v = Volume.Get(); var vol = v < 0 ? "" : v.ToString();
        return Join(player, playing ? "playing" : "paused", props.Title ?? "", props.Artist ?? "", props.AlbumTitle ?? "", lastArt,
                    pos.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    dur.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), vol);
    }

    static async Task<string> Thumb(IRandomAccessStreamReference r)
    {
        try
        {
            using var stream = await r.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > 4_000_000) return "";
            var buf = new byte[stream.Size];
            using var reader = new DataReader(stream);
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(buf);
            var type = buf.Length > 3 && buf[0] == 0x89 && buf[1] == 0x50 ? "png" : "jpeg";
            return $"data:image/{type};base64,{Convert.ToBase64String(buf)}";
        }
        catch { return ""; }
    }

    // "Spotify.exe" / "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify" / "chrome" -> process name to look for
    static string AppProcess(string aumid)
    {
        if (aumid.Contains("spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        var n = aumid.Split('!')[0].Split('\\').Last();
        if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n[..^4];
        return n;
    }

    // plain text, no control characters, at most 24 characters (Arabic, English, numbers...)
    static string Clean(string s)
    {
        var kept = new string(s.Where(c => !char.IsControl(c) && System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(kept);
        var sb = new System.Text.StringBuilder(); int n = 0;
        while (e.MoveNext() && n++ < 24) sb.Append(e.GetTextElement());
        return sb.ToString();
    }

    // ---------- right-click menu ----------
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Hannibal Music";
    static bool StartsAtLogin()
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(RunName) is string;
    }
    static void SetStartAtLogin(bool on)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(RunName, "\"" + Environment.ProcessPath + "\""); else k.DeleteValue(RunName, false);
    }
    void ShowMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("Move", null, (_, _) => _ = web.CoreWebView2.ExecuteScriptAsync("window.setMoveMode && window.setMoveMode(true)"));
        m.Items.Add("Edit engraving…", null, (_, _) => EditEngraving());
        var art = new ToolStripMenuItem("Album art");
        foreach (var (title, mode) in new[] { ("Color", "color"), ("Black & white", "bw") })
        {
            var it = new ToolStripMenuItem(title) { Checked = artMode == mode };
            it.Click += (_, _) => SetArtMode(mode);
            art.DropDownItems.Add(it);
        }
        m.Items.Add(art);
        var login = new ToolStripMenuItem("Start at login") { Checked = StartsAtLogin() };
        login.Click += (_, _) => { try { SetStartAtLogin(!StartsAtLogin()); } catch { } };
        m.Items.Add(login);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Quit Hannibal Music", null, (_, _) => Application.Exit());
        m.Closed += (_, _) => BeginInvoke(() => m.Dispose());
        m.Show(Cursor.Position);
    }

    // after a move: remember where the player is (logical pixels from the work area's top-left corner)
    void SavePosition()
    {
        float sc = DeviceDpi / 96f; var wa = Screen.FromControl(this).WorkingArea;
        WriteSettings(new() { ["left"] = Math.Round((Left - wa.Left) / sc, 1), ["top"] = Math.Round((Top - wa.Top) / sc, 1) });
    }
    void SetArtMode(string mode)
    {
        artMode = mode == "bw" ? "bw" : "color";
        WriteSettings(new() { ["albumArt"] = artMode });
        _ = web.CoreWebView2.ExecuteScriptAsync("window.setArtMode && window.setArtMode(\"" + artMode + "\")");
    }

    static void WriteSettings(Dictionary<string, object?> changes)
    {
        try
        {
            var map = new Dictionary<string, object?>();
            if (File.Exists(SettingsPath))
                foreach (var p in JsonDocument.Parse(File.ReadAllText(SettingsPath)).RootElement.EnumerateObject())
                    map[p.Name] = p.Value.Clone();
            foreach (var c in changes) map[c.Key] = c.Value;
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* keep running even if the file can't be written */ }
    }

    static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Hannibal Music", "settings.json");

    // double-click on the engraving: a small text box, saved to settings.json so it survives restarts
    void EditEngraving()
    {
        using var dlg = new Form { Text = "Engraving", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                                   StartPosition = FormStartPosition.CenterScreen, TopMost = true, ClientSize = new Size(340, 120), ShowInTaskbar = true };
        var label = new Label { Text = "Text engraved on the turntable (up to 24 characters).\nLeave it empty to show nothing.", AutoSize = true, Location = new Point(12, 10) };
        var box = new TextBox { Text = engraving ?? "HANNIBAL MUSIC", Location = new Point(12, 48), Width = 316, MaxLength = 48 };
        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Location = new Point(172, 84), Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(253, 84), Width = 75 };
        dlg.Controls.AddRange(new Control[] { label, box, ok, cancel });
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        if (dlg.ShowDialog() != DialogResult.OK) return;
        var text = Clean(box.Text);
        engraving = text;
        WriteSettings(new() { ["engraving"] = text });
        _ = web.CoreWebView2.ExecuteScriptAsync("window.setEngraving && window.setEngraving(" + JsonSerializer.Serialize(text) + ")");
    }

    static string Join(params string[] f) => string.Join('\u001f', f.Select(x => x.Replace('\u001f', ' ')));

    // commands from the page: playpause / next / prev / seek (seconds) / volume (0-100)
    async Task OnCommand(string json)
    {
        try
        {
            using var j = JsonDocument.Parse(json);
            var cmd = j.RootElement.TryGetProperty("cmd", out var c) ? c.GetString() : null;
            double v = j.RootElement.TryGetProperty("value", out var val) && val.ValueKind == JsonValueKind.Number ? val.GetDouble() : 0;
            if (cmd == "engrave") { EditEngraving(); return; }
            if (cmd == "menu") { ShowMenu(); return; }
            if (cmd == "moveby")   // move mode: the page sends how far the mouse moved, in page pixels
            {
                double v2 = j.RootElement.TryGetProperty("value2", out var val2) && val2.ValueKind == JsonValueKind.Number ? val2.GetDouble() : 0;
                if (!double.IsFinite(v) || !double.IsFinite(v2) || Math.Abs(v) > 4000 || Math.Abs(v2) > 4000) return;
                float sc = DeviceDpi / 96f;
                Location = new Point(Left + (int)Math.Round(v * sc), Top + (int)Math.Round(v2 * sc));
                return;
            }
            if (cmd == "moveend") { SavePosition(); return; }
            switch (cmd)
            {
                case "playpause": if (session != null) await session.TryTogglePlayPauseAsync(); break;
                case "next": if (session != null) await session.TrySkipNextAsync(); break;
                case "prev": if (session != null) await session.TrySkipPreviousAsync(); break;
                case "seek":
                    if (session != null && double.IsFinite(v) && v >= 0 && v < 36000)
                        await session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(v).Ticks);
                    break;
                case "volume":
                    if (double.IsFinite(v) && v >= 0 && v <= 100) Volume.Set((float)(v / 100));
                    break;
                default: return;
            }
            await Task.Delay(250);
            await Push();
        }
        catch { /* ignore bad messages */ }
    }
}

// Per-app volume through Windows Core Audio: the slider changes only the player app's own volume
// (the same number you see for Spotify in Windows' Volume Mixer), never the whole system.
static class Volume
{
    static ISimpleAudioVolume? cached;
    static string cachedFor = "";
    static DateTime foundAt;
    public static string Target = "spotify";   // process name of the player app, without .exe

    // 0-100, or -1 when that app has no audio session yet (it has not played anything since it started)
    public static int Get()
    {
        var v = Find();
        if (v == null) return -1;
        try { Marshal.ThrowExceptionForHR(v.GetMasterVolume(out float f)); return (int)Math.Round(f * 100); }
        catch { cached = null; return -1; }
    }
    public static void Set(float f)
    {
        var v = Find();
        if (v == null) return;
        try { var g = Guid.Empty; Marshal.ThrowExceptionForHR(v.SetMasterVolume(Math.Clamp(f, 0, 1), ref g)); }
        catch { cached = null; }
    }

    // the session list is only walked again after a minute, or when the target app changes or fails
    static ISimpleAudioVolume? Find()
    {
        if (cached != null && cachedFor == Target && DateTime.UtcNow - foundAt < TimeSpan.FromMinutes(1)) return cached;
        cached = null; cachedFor = Target; foundAt = DateTime.UtcNow;
        var pids = new HashSet<int>();
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(Target)) { pids.Add(p.Id); p.Dispose(); }
        if (pids.Count == 0) return null;
        try
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            Marshal.ThrowExceptionForHR(en.GetDefaultAudioEndpoint(0 /* render */, 1 /* multimedia */, out var dev));
            var iid = typeof(IAudioSessionManager2).GUID;
            Marshal.ThrowExceptionForHR(dev.Activate(ref iid, 1 /* CLSCTX_INPROC_SERVER */, IntPtr.Zero, out var o));
            var mgr = (IAudioSessionManager2)o;
            Marshal.ThrowExceptionForHR(mgr.GetSessionEnumerator(out var list));
            Marshal.ThrowExceptionForHR(list.GetCount(out int n));
            for (int i = 0; i < n; i++)
            {
                if (list.GetSession(i, out var ctl) != 0 || ctl is not IAudioSessionControl2 c2) continue;
                if (c2.GetProcessId(out uint pid) == 0 && pids.Contains((int)pid) && ctl is ISimpleAudioVolume sv)
                    return cached = sv;
            }
        }
        catch { }
        return null;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        int GetAudioSessionControl(IntPtr guid, uint flags, out IntPtr ctl);   // IAudioSessionManager
        int GetSimpleAudioVolume(IntPtr guid, uint flags, out IntPtr vol);     // IAudioSessionManager
        int GetSessionEnumerator(out IAudioSessionEnumerator list);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        int GetCount(out int count);
        int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        // IAudioSessionControl
        int GetState(out int state);
        int GetDisplayName(out IntPtr name);
        int SetDisplayName(IntPtr name, ref Guid ctx);
        int GetIconPath(out IntPtr path);
        int SetIconPath(IntPtr path, ref Guid ctx);
        int GetGroupingParam(out Guid param);
        int SetGroupingParam(ref Guid param, ref Guid ctx);
        int RegisterAudioSessionNotification(IntPtr client);
        int UnregisterAudioSessionNotification(IntPtr client);
        // IAudioSessionControl2
        int GetSessionIdentifier(out IntPtr id);
        int GetSessionInstanceIdentifier(out IntPtr id);
        int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        int SetMasterVolume(float level, ref Guid ctx);
        int GetMasterVolume(out float level);
        int SetMute(int mute, ref Guid ctx);
        int GetMute(out int mute);
    }
}
