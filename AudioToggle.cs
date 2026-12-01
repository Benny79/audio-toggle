using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Text.RegularExpressions;

namespace AudioToggle {
  [StructLayout(LayoutKind.Sequential)] public struct PROPERTYKEY { public Guid fmtid; public int pid; }
  [StructLayout(LayoutKind.Sequential)] public struct PROPVARIANT { public ushort vt; public ushort r1; public ushort r2; public ushort r3; public IntPtr p; public IntPtr p2; }

  [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IPropertyStore {
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int GetAt(int i, out PROPERTYKEY key);
    [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
  }
  [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMMDevice {
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, out IntPtr iface);
    [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetState(out int state);
  }
  [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMMDeviceCollection {
    [PreserveSig] int GetCount(out int count);
    [PreserveSig] int Item(int i, out IMMDevice dev);
  }
  [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IMMDeviceEnumerator {
    [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devs);
    [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev);
  }
  [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator {}

  [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IPolicyConfig {
    [PreserveSig] int GetMixFormat(IntPtr a, IntPtr b);
    [PreserveSig] int GetDeviceFormat(IntPtr a, int b, IntPtr c);
    [PreserveSig] int ResetDeviceFormat(IntPtr a);
    [PreserveSig] int SetDeviceFormat(IntPtr a, IntPtr b, IntPtr c);
    [PreserveSig] int GetProcessingPeriod(IntPtr a, int b, IntPtr c, IntPtr d);
    [PreserveSig] int SetProcessingPeriod(IntPtr a, IntPtr b);
    [PreserveSig] int GetShareMode(IntPtr a, IntPtr b);
    [PreserveSig] int SetShareMode(IntPtr a, IntPtr b);
    [PreserveSig] int GetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
    [PreserveSig] int SetPropertyValue(IntPtr a, IntPtr b, IntPtr c);
    [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    [PreserveSig] int SetEndpointVisibility(IntPtr a, int b);
  }
  [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient {}

  public class AudioDev { public string Id; public string Name; }

  public static class Audio {
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

    public static List<AudioDev> ListOutputs() {
      List<AudioDev> list = new List<AudioDev>();
      IMMDeviceEnumerator e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
      IMMDeviceCollection c;
      if (e.EnumAudioEndpoints(0, 1, out c) != 0) return list;   // eRender, DEVICE_STATE_ACTIVE
      int n; c.GetCount(out n);
      for (int i = 0; i < n; i++) {
        IMMDevice d; if (c.Item(i, out d) != 0) continue;
        string id; d.GetId(out id);
        string name = id;
        IPropertyStore s;
        if (d.OpenPropertyStore(0, out s) == 0) {
          PROPERTYKEY k = new PROPERTYKEY();
          k.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); k.pid = 14;   // PKEY_Device_FriendlyName
          PROPVARIANT v;
          if (s.GetValue(ref k, out v) == 0) {
            if (v.vt == 31) name = Marshal.PtrToStringUni(v.p);
            PropVariantClear(ref v);
          }
        }
        AudioDev a = new AudioDev(); a.Id = id; a.Name = name; list.Add(a);
      }
      return list;
    }

    public static string DefaultOutputId() {
      IMMDeviceEnumerator e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
      IMMDevice d;
      if (e.GetDefaultAudioEndpoint(0, 0, out d) != 0 || d == null) return null;
      string id; d.GetId(out id); return id;
    }

    public static void SetDefault(string id) {
      IPolicyConfig p = (IPolicyConfig)new PolicyConfigClient();
      for (int role = 0; role < 3; role++) p.SetDefaultEndpoint(id, role);   // console, multimedia, communications
    }
  }

  public static class Led {
    const string DLL = "LogitechLedEnginesWrapper.dll";
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string path);
    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedInitWithName(string name);
    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedSetTargetDevice(int target);
    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedSetLighting(int r, int g, int b);
    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] static extern bool LogiLedSetLightingForKeyWithKeyName(int key, int r, int g, int b);
    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)] static extern void LogiLedShutdown();

    public static bool Ok;
    public static bool Init(string dllPath) {
      if (LoadLibrary(dllPath) == IntPtr.Zero) return false;
      Ok = LogiLedInitWithName("AudioToggle");
      if (Ok) { System.Threading.Thread.Sleep(500); LogiLedSetTargetDevice(4); }   // LOGI_DEVICETYPE_PERKEY_RGB
      return Ok;
    }
    public static void SetAll(int r, int g, int b) { if (Ok) LogiLedSetLighting(r, g, b); }
    public static void SetG1(int r, int g, int b) { if (Ok) LogiLedSetLightingForKeyWithKeyName(0xFFF1, r, g, b); }  // G_1
    public static void Shutdown() { if (Ok) { LogiLedShutdown(); Ok = false; } }
  }

  public class HotkeyWindow : NativeWindow, IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    public event EventHandler Pressed;
    public HotkeyWindow(uint mods, uint vk) {
      CreateHandle(new CreateParams());
      if (!RegisterHotKey(Handle, 1, mods | 0x4000, vk))   // MOD_NOREPEAT
        throw new Exception("RegisterHotKey failed - is that key combo already used by another app?");
    }
    protected override void WndProc(ref Message m) {
      if (m.Msg == 0x0312 && Pressed != null) Pressed(this, EventArgs.Empty);   // WM_HOTKEY
      base.WndProc(ref m);
    }
    public void Dispose() { UnregisterHotKey(Handle, 1); DestroyHandle(); }
  }

  public class StatusForm : Form {
    Label dot, lblNow, lblNowDev, lblNext, lblPower, lblInfo, lblVersion;
    Button btn, btnUpdate;
    public event EventHandler ToggleClicked, UpdateClicked;

    static Label Lbl(string text, int x, int y, float size, FontStyle style, Color color) {
      Label l = new Label();
      l.Text = text; l.Location = new Point(x, y); l.AutoSize = true;
      l.Font = new Font("Segoe UI", size, style); l.ForeColor = color;
      return l;
    }

    public StatusForm() {
      Text = "AudioToggle";
      FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
      StartPosition = FormStartPosition.CenterScreen;
      ClientSize = new Size(380, 276);
      BackColor = Color.FromArgb(32, 32, 36);
      Icon = SystemIcons.Information;
      Color dim = Color.FromArgb(150, 150, 160), fg = Color.White;

      Controls.Add(Lbl("CURRENT OUTPUT", 18, 14, 8f, FontStyle.Bold, dim));
      dot = Lbl("●", 14, 32, 18f, FontStyle.Regular, Color.Gray);
      lblNow = Lbl("...", 44, 36, 14f, FontStyle.Bold, fg);
      lblNowDev = Lbl("", 46, 64, 8.5f, FontStyle.Regular, dim);
      Controls.Add(dot); Controls.Add(lblNow); Controls.Add(lblNowDev);

      Controls.Add(Lbl("G1 SWITCHES TO", 18, 96, 8f, FontStyle.Bold, dim));
      lblNext = Lbl("...", 18, 114, 10f, FontStyle.Regular, fg);
      Controls.Add(lblNext);

      Controls.Add(Lbl("HEADSET POWER", 18, 146, 8f, FontStyle.Bold, dim));
      lblPower = Lbl("Checking...", 18, 164, 10f, FontStyle.Regular, fg);
      Controls.Add(lblPower);

      lblInfo = Lbl("", 18, 202, 8f, FontStyle.Regular, dim);
      Controls.Add(lblInfo);

      btn = new Button();
      btn.Text = "Switch"; btn.Location = new Point(250, 100); btn.Size = new Size(112, 44);
      btn.FlatStyle = FlatStyle.Flat; btn.BackColor = Color.FromArgb(0, 120, 215); btn.ForeColor = fg;
      btn.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
      btn.FlatAppearance.BorderSize = 0;
      btn.Click += (s, e) => { if (ToggleClicked != null) ToggleClicked(this, EventArgs.Empty); };
      Controls.Add(btn);

      lblVersion = Lbl("Version: checking...", 18, 240, 8f, FontStyle.Regular, dim);
      Controls.Add(lblVersion);
      btnUpdate = new Button();
      btnUpdate.Text = "Check"; btnUpdate.Location = new Point(270, 232); btnUpdate.Size = new Size(92, 30);
      btnUpdate.FlatStyle = FlatStyle.Flat; btnUpdate.BackColor = Color.FromArgb(60, 60, 68); btnUpdate.ForeColor = fg;
      btnUpdate.FlatAppearance.BorderSize = 0;
      btnUpdate.Click += (s, e) => { if (UpdateClicked != null) UpdateClicked(this, EventArgs.Empty); };
      Controls.Add(btnUpdate);
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
      if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }   // close = hide, app keeps running
      base.OnFormClosing(e);
    }

    public void SetState(string now, string nowDevice, Color color, string next, bool canSwitch) {
      lblNow.Text = now; lblNowDev.Text = nowDevice; dot.ForeColor = color;
      lblNext.Text = next; btn.Enabled = canSwitch;
    }
    public void SetPower(string text) { lblPower.Text = text; }
    public void SetInfo(string text) { lblInfo.Text = text; }
    public void SetVersion(string text, bool updateAvailable) {
      lblVersion.Text = text;
      btnUpdate.Text = updateAvailable ? "Update" : "Check";
      btnUpdate.BackColor = updateAvailable ? Color.FromArgb(16, 124, 16) : Color.FromArgb(60, 60, 68);
    }
  }

  public class Runner {
    public string HeadsetMatch, SpeakerMatch, DllPath, LogPath, HeadsetSound, SpeakerSound;
    public int[] HeadsetColor, SpeakerColor, OtherColor, BaseColor;
    public uint Mods, Vk;
    public int PollMs = 1500;
    public string ConfigPath, HotkeyText, Repo, VersionPath, UpdateScript;
    volatile bool checking; volatile bool updateAvailable;
    StatusForm form;
    volatile bool powerBusy;
    string powerText = "Checking...";
    public bool RestartRequested;
    NotifyIcon tray; string lastId; int ticks;

    void Log(string s) {
      try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss ") + s + Environment.NewLine); } catch { }
    }
    AudioDev Find(string match, string exclude) {
      foreach (AudioDev d in Audio.ListOutputs())
        if (d.Name.IndexOf(match, StringComparison.OrdinalIgnoreCase) >= 0 &&
            (exclude == null || d.Name.IndexOf(exclude, StringComparison.OrdinalIgnoreCase) < 0)) return d;
      return null;
    }
    static Color Col(int[] c) { return Color.FromArgb(c[0] * 255 / 100, c[1] * 255 / 100, c[2] * 255 / 100); }

    void UpdateState() {
      string cur = Audio.DefaultOutputId();
      AudioDev hs = Find(HeadsetMatch, null), sp = Find(SpeakerMatch, HeadsetMatch);
      int[] c; string label; AudioDev next;
      if (hs != null && cur == hs.Id) { c = HeadsetColor; label = "Headset"; next = sp; }
      else if (sp != null && cur == sp.Id) { c = SpeakerColor; label = "Speakers"; next = hs; }
      else { c = OtherColor; label = "Other"; next = hs ?? sp; }
      if (BaseColor != null && BaseColor.Length == 3) Led.SetAll(BaseColor[0], BaseColor[1], BaseColor[2]);
      Led.SetG1(c[0], c[1], c[2]);
      tray.Text = "Audio: " + label;
      if (cur != lastId) Log("Output is now: " + label);
      lastId = cur;

      if (form != null && form.Visible) {
        string curName = "";
        foreach (AudioDev d in Audio.ListOutputs()) if (d.Id == cur) curName = d.Name;
        string nextText = next == null ? "Nothing to switch to"
                        : (next == hs ? "Headset" : "Speakers") + "  -  " + next.Name;
        form.SetState(label, curName, Col(c), nextText, next != null);
        form.SetInfo("Hotkey " + HotkeyText + "   |   G1 lighting " + (Led.Ok ? "on" : "off"));
      }
    }

    void ShowWindow() {
      if (form == null) {
        form = new StatusForm();
        form.ToggleClicked += (s, e) => { Log("Toggle from window"); Toggle(); };
        form.UpdateClicked += (s, e) => { if (updateAvailable) RunUpdate(); else { form.SetVersion("Checking for updates...", false); CheckForUpdate(); } };
      }
      form.Show(); form.WindowState = FormWindowState.Normal; form.Activate();
      form.SetPower(powerText);
      lastId = null; UpdateState();
      RefreshPower();
      CheckForUpdate();
    }

    // ---- Updates: compare version.txt with the latest commit on GitHub ----
    string LocalVersion() { try { return File.ReadAllText(VersionPath).Trim(); } catch { return null; } }

    void CheckForUpdate() {
      if (checking || string.IsNullOrEmpty(Repo)) return;
      checking = true;
      ThreadPool.QueueUserWorkItem(_ => {
        string latest = null, err = null;
        try {
          ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
          using (WebClient wc = new WebClient()) {
            wc.Headers.Add("User-Agent", "AudioToggle");
            wc.Headers.Add("Accept", "application/vnd.github.sha");
            latest = wc.DownloadString("https://api.github.com/repos/" + Repo + "/commits/main").Trim();
          }
        } catch (Exception ex) { err = ex.Message; }
        string local = LocalVersion();
        string shortLocal = string.IsNullOrEmpty(local) ? "unknown" : local.Substring(0, Math.Min(7, local.Length));
        bool avail = false; string text;
        if (latest == null || latest.Length < 7) text = "Version " + shortLocal + "  |  update check failed";
        else if (local == latest) text = "Version " + shortLocal + "  |  up to date";
        else { avail = true; text = "Version " + shortLocal + "  |  update available (" + latest.Substring(0, 7) + ")"; }
        Log("Update check: local=" + shortLocal + " latest=" + (latest ?? ("ERROR " + err)));
        updateAvailable = avail; checking = false;
        try {
          if (form != null && form.IsHandleCreated)
            form.BeginInvoke((MethodInvoker)(() => form.SetVersion(text, avail)));
        } catch { }
      });
    }

    void RunUpdate() {
      if (!File.Exists(UpdateScript)) { MessageBox.Show("Update.ps1 wasn't found next to the app.", "AudioToggle"); return; }
      Log("Starting update");
      // Update.ps1 downloads the latest code, then Install.ps1 stops this app, rebuilds and restarts it
      Process.Start("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + UpdateScript + "\"");
    }

    // Headset power via HeadsetControl (https://github.com/Sapd/HeadsetControl), if available
    void RefreshPower() {
      if (powerBusy) return;
      powerBusy = true;
      ThreadPool.QueueUserWorkItem(_ => {
        string text = QueryPower();
        powerText = text; powerBusy = false;
        try {
          if (form != null && form.IsHandleCreated)
            form.BeginInvoke((MethodInvoker)(() => form.SetPower(text)));
        } catch { }
      });
    }
    static string QueryPower() {
      string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "headsetcontrol.exe");
      if (!File.Exists(exe)) exe = "headsetcontrol";
      try {
        ProcessStartInfo psi = new ProcessStartInfo(exe, "-b");
        psi.UseShellExecute = false; psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        using (Process p = Process.Start(psi)) {
          string err = "";
          p.ErrorDataReceived += (s, e) => { if (e.Data != null) err += e.Data + "\n"; };
          p.BeginErrorReadLine();
          string o = p.StandardOutput.ReadToEnd();
          if (!p.WaitForExit(4000)) { try { p.Kill(); } catch { } return "No answer from HeadsetControl"; }
          return ParsePower(o + "\n" + err);
        }
      }
      catch (System.ComponentModel.Win32Exception) { return "Not available (add headsetcontrol.exe next to the app)"; }
      catch (Exception ex) { return "Error: " + ex.Message; }
    }
    static string ParsePower(string o) {
      string u = o.ToUpperInvariant();
      Match m = Regex.Match(o, @"(\d{1,3})\s*%");
      string pct = m.Success ? m.Groups[1].Value + "%" : null;
      if (u.Contains("NO SUPPORTED") || u.Contains("NO DEVICE")) return "Headset not detected by HeadsetControl";
      if (u.Contains("UNAVAILABLE")) return "Off / out of range";
      if (u.Contains("CHARGING") && !u.Contains("NOT CHARGING")) return "On  -  charging" + (pct != null ? " (" + pct + ")" : "");
      if (pct != null) return "On  -  battery " + pct;
      return "Unknown";
    }

    void Toggle() {
      string cur = Audio.DefaultOutputId();
      AudioDev hs = Find(HeadsetMatch, null), sp = Find(SpeakerMatch, HeadsetMatch);
      AudioDev target = (hs != null && cur == hs.Id) ? sp : hs;
      if (target == null) target = sp ?? hs;
      Log("Toggle: headset=" + (hs != null ? hs.Name : "NOT FOUND") + ", speakers=" + (sp != null ? sp.Name : "NOT FOUND") +
          " -> " + (target != null ? target.Name : "nothing"));
      if (target != null) {
        Audio.SetDefault(target.Id);
        PlayCue(target == hs ? HeadsetSound : SpeakerSound);
      }
      UpdateState();
    }
    void PlayCue(string path) {
      if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
      try {
        System.Threading.Thread.Sleep(150);   // give Windows a moment so the cue plays on the new device
        new System.Media.SoundPlayer(path).Play();
      } catch (Exception ex) { Log("Sound failed: " + ex.Message); }
    }
    public void Run() {
      try { Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); } catch { }
      Application.ThreadException += (s, e) => Log("ERROR " + e.Exception);
      Log("---- start ----");
      foreach (AudioDev d in Audio.ListOutputs()) Log("Device: " + d.Name);

      tray = new NotifyIcon();
      tray.Icon = System.Drawing.SystemIcons.Information;
      tray.Visible = true;
      ContextMenuStrip menu = new ContextMenuStrip();
      menu.Items.Add("Open window", null, (s, e) => ShowWindow());
      menu.Items.Add("Check for updates", null, (s, e) => ShowWindow());
      menu.Items.Add("Toggle now", null, (s, e) => { Log("Toggle from tray"); Toggle(); });
      menu.Items.Add("Open settings", null, (s, e) => { try { Process.Start("notepad.exe", "\"" + ConfigPath + "\""); } catch { } });
      menu.Items.Add("Open log", null, (s, e) => { try { Process.Start("notepad.exe", "\"" + LogPath + "\""); } catch { } });
      menu.Items.Add("Restart (apply settings)", null, (s, e) => { RestartRequested = true; Application.ExitThread(); });
      menu.Items.Add("Exit", null, (s, e) => Application.ExitThread());
      tray.ContextMenuStrip = menu;
      tray.DoubleClick += (s, e) => ShowWindow();

      bool led = File.Exists(DllPath) && Led.Init(DllPath);
      Log("LED SDK init: " + led);
      if (!File.Exists(DllPath)) tray.ShowBalloonTip(5000, "AudioToggle", "LogitechLedEnginesWrapper.dll not found next to the app - G1 won't light up.", ToolTipIcon.Warning);

      HotkeyWindow hk;
      try { hk = new HotkeyWindow(Mods, Vk); Log("Hotkey registered"); }
      catch (Exception ex) {
        Log("Hotkey FAILED: " + ex.Message);
        tray.ShowBalloonTip(5000, "AudioToggle", ex.Message, ToolTipIcon.Error);
        System.Threading.Thread.Sleep(5000); tray.Dispose(); Led.Shutdown(); return;
      }
      hk.Pressed += (s, e) => { Log("Hotkey pressed"); try { Toggle(); } catch (Exception ex) { Log("ERROR " + ex); } };

      System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
      t.Interval = PollMs;
      t.Tick += (s, e) => {
        try {
          ticks++;
          // G HUB may start after us at login: keep retrying the lighting SDK until it answers
          if (!Led.Ok && ticks % 7 == 0 && File.Exists(DllPath) && Led.Init(DllPath)) { Log("LED SDK init (retry): True"); lastId = null; }
          if (Audio.DefaultOutputId() != lastId || ticks % 10 == 0) UpdateState();
          if (form != null && form.Visible && ticks % 7 == 0) RefreshPower();
        }
        catch (Exception ex) { Log("ERROR " + ex); }
      };
      UpdateState();
      t.Start();
      Application.Run();

      t.Stop(); hk.Dispose(); Led.Shutdown();
      if (form != null) form.Dispose();
      tray.Visible = false; tray.Dispose();
      Log("---- exit ----");
    }
  }

  public static class Program {
    static Dictionary<string, string> LoadConfig(string path) {
      Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      if (!File.Exists(path)) return d;
      foreach (string raw in File.ReadAllLines(path)) {
        string line = raw.Trim();
        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
        int i = line.IndexOf('=');
        if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
      }
      return d;
    }
    static string Get(Dictionary<string, string> d, string key, string def) {
      string v; return d.TryGetValue(key, out v) ? v : def;
    }
    static int[] Rgb(string v) {
      if (string.IsNullOrEmpty(v)) return null;
      string[] p = v.Split(',');
      if (p.Length != 3) return null;
      return new int[] { int.Parse(p[0].Trim()), int.Parse(p[1].Trim()), int.Parse(p[2].Trim()) };
    }
    static uint Mods(string v) {
      uint m = 0;
      foreach (string part in v.Split('+')) {
        string p = part.Trim().ToLowerInvariant();
        if (p == "alt") m |= 0x1; else if (p == "ctrl" || p == "control") m |= 0x2;
        else if (p == "shift") m |= 0x4; else if (p == "win") m |= 0x8;
      }
      return m;
    }

    [STAThread]
    public static void Main() {
      bool created;
      using (Mutex mutex = new Mutex(true, "Global\\BenAudioToggle", out created)) {
        if (!created) return;   // already running
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string cfgPath = Path.Combine(dir, "AudioToggle.ini");
        Dictionary<string, string> cfg = LoadConfig(cfgPath);
        string media = Path.Combine(Environment.GetEnvironmentVariable("WINDIR") ?? "C:\\Windows", "Media");

        Runner r = new Runner();
        r.ConfigPath   = cfgPath;
        r.HeadsetMatch = Get(cfg, "HeadsetMatch", "PRO X 2");
        r.SpeakerMatch = Get(cfg, "SpeakerMatch", "High Definition Audio Device");
        r.Mods         = Mods(Get(cfg, "HotkeyModifiers", "Ctrl+Alt+Shift"));
        r.Vk           = (uint)(Keys)Enum.Parse(typeof(Keys), Get(cfg, "HotkeyKey", "F9"), true);
        r.HotkeyText   = Get(cfg, "HotkeyModifiers", "Ctrl+Alt+Shift") + "+" + Get(cfg, "HotkeyKey", "F9");
        r.HeadsetColor = Rgb(Get(cfg, "HeadsetColor", "0,100,0")) ?? new int[] { 0, 100, 0 };
        r.SpeakerColor = Rgb(Get(cfg, "SpeakerColor", "100,0,0")) ?? new int[] { 100, 0, 0 };
        r.OtherColor   = Rgb(Get(cfg, "OtherColor", "100,50,0")) ?? new int[] { 100, 50, 0 };
        r.BaseColor    = Rgb(Get(cfg, "BaseColor", ""));
        r.HeadsetSound = Get(cfg, "HeadsetSound", Path.Combine(media, "Speech On.wav"));
        r.SpeakerSound = Get(cfg, "SpeakerSound", Path.Combine(media, "Speech Off.wav"));
        r.DllPath      = Path.Combine(dir, "LogitechLedEnginesWrapper.dll");
        r.LogPath      = Path.Combine(dir, "AudioToggle.log");
        r.VersionPath  = Path.Combine(dir, "version.txt");
        r.UpdateScript = Path.Combine(dir, "Update.ps1");
        r.Repo         = Get(cfg, "UpdateRepo", "Benny79/audio-toggle");
        int poll; if (int.TryParse(Get(cfg, "PollMs", "1500"), out poll)) r.PollMs = poll;

        r.Run();

        if (r.RestartRequested) {
          mutex.ReleaseMutex();
          Process.Start(Path.Combine(dir, "AudioToggle.exe"));
        }
      }
    }
  }
}
