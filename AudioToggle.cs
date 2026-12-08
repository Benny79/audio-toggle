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
    Label lblNow, lblNowDev, lblNext, lblPower, lblInfo, lblVersion;
    Panel dot; Color dotColor = Color.Gray;
    Button btn, btnUpdate;
    public event EventHandler ToggleClicked, UpdateClicked, SettingsClicked;
    static readonly Color Bg = Color.FromArgb(32, 32, 36), Dim = Color.FromArgb(150, 150, 160), Fg = Color.White;
    float scale = 1f;
    int S(int px) { return (int)Math.Round(px * scale); }

    static Label Lbl(string text, float size, FontStyle style, Color color) {
      Label l = new Label();
      l.Text = text; l.AutoSize = true; l.Margin = new Padding(0);
      l.Font = new Font("Segoe UI", size, style); l.ForeColor = color;
      return l;
    }
    Label Section(string text) {
      Label l = Lbl(text, 8f, FontStyle.Bold, Dim);
      l.Margin = new Padding(0, S(14), 0, S(3));
      return l;
    }
    Button Btn(string text, Color back) {
      Button b = new Button();
      b.Text = text; b.AutoSize = true; b.FlatStyle = FlatStyle.Flat;
      b.BackColor = back; b.ForeColor = Fg; b.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
      b.FlatAppearance.BorderSize = 0; b.Padding = new Padding(S(10), S(4), S(10), S(4));
      b.Cursor = Cursors.Hand;
      return b;
    }

    public StatusForm() {
      using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
      Text = "AudioToggle";
      FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
      StartPosition = FormStartPosition.CenterScreen;
      BackColor = Bg; Icon = SystemIcons.Information;
      AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
      int width = S(380);

      TableLayoutPanel root = new TableLayoutPanel();
      root.ColumnCount = 1; root.AutoSize = true; root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      root.Padding = new Padding(S(18), S(6), S(18), S(16));
      root.MinimumSize = new Size(width, 0);
      root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
      int inner = width - S(36);

      // Current output: coloured dot + name, device underneath
      root.Controls.Add(Section("CURRENT OUTPUT"));
      FlowLayoutPanel nowRow = new FlowLayoutPanel();
      nowRow.AutoSize = true; nowRow.WrapContents = false; nowRow.Margin = new Padding(0);
      dot = new Panel();
      dot.Size = new Size(S(14), S(14)); dot.Margin = new Padding(0, S(9), S(8), 0);
      dot.Paint += (s, e) => {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (SolidBrush br = new SolidBrush(dotColor)) e.Graphics.FillEllipse(br, 0, 0, dot.Width - 1, dot.Height - 1);
      };
      lblNow = Lbl("...", 15f, FontStyle.Bold, Fg);
      nowRow.Controls.Add(dot); nowRow.Controls.Add(lblNow);
      root.Controls.Add(nowRow);
      lblNowDev = Lbl("", 9f, FontStyle.Regular, Dim);
      lblNowDev.MaximumSize = new Size(inner, 0);
      root.Controls.Add(lblNowDev);

      // Switch target + button
      root.Controls.Add(Section("G1 SWITCHES TO"));
      lblNext = Lbl("...", 10f, FontStyle.Regular, Fg);
      lblNext.MaximumSize = new Size(inner, 0);
      root.Controls.Add(lblNext);
      btn = Btn("Switch", Color.FromArgb(0, 120, 215));
      btn.Dock = DockStyle.Fill; btn.Margin = new Padding(0, S(10), 0, 0);
      btn.Click += (s, e) => { if (ToggleClicked != null) ToggleClicked(this, EventArgs.Empty); };
      root.Controls.Add(btn);

      // Power
      root.Controls.Add(Section("HEADSET POWER"));
      lblPower = Lbl("Checking...", 10f, FontStyle.Regular, Fg);
      lblPower.MaximumSize = new Size(inner, 0);
      root.Controls.Add(lblPower);

      // Footer: info + version/update
      lblInfo = Lbl("", 8.5f, FontStyle.Regular, Dim);
      lblInfo.Margin = new Padding(0, S(16), 0, 0);
      root.Controls.Add(lblInfo);

      TableLayoutPanel foot = new TableLayoutPanel();
      foot.ColumnCount = 3; foot.AutoSize = true; foot.Dock = DockStyle.Fill; foot.Margin = new Padding(0, S(8), 0, 0);
      foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
      foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      lblVersion = Lbl("Version: checking...", 8.5f, FontStyle.Regular, Dim);
      lblVersion.Anchor = AnchorStyles.Left;
      lblVersion.MaximumSize = new Size(inner - S(190), 0);
      Button btnSettings = Btn("Settings", Color.FromArgb(60, 60, 68));
      btnSettings.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
      btnSettings.Anchor = AnchorStyles.Right; btnSettings.Margin = new Padding(S(8), 0, 0, 0);
      btnSettings.Click += (s, e) => { if (SettingsClicked != null) SettingsClicked(this, EventArgs.Empty); };
      btnUpdate = Btn("Check", Color.FromArgb(60, 60, 68));
      btnUpdate.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
      btnUpdate.Anchor = AnchorStyles.Right; btnUpdate.Margin = new Padding(S(8), 0, 0, 0);
      btnUpdate.Click += (s, e) => { if (UpdateClicked != null) UpdateClicked(this, EventArgs.Empty); };
      foot.Controls.Add(lblVersion, 0, 0); foot.Controls.Add(btnSettings, 1, 0); foot.Controls.Add(btnUpdate, 2, 0);
      root.Controls.Add(foot);

      Controls.Add(root);
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
      if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }   // close = hide, app keeps running
      base.OnFormClosing(e);
    }

    public void SetState(string now, string nowDevice, Color color, string next, bool canSwitch) {
      lblNow.Text = now; lblNowDev.Text = nowDevice;
      dotColor = color; dot.Invalidate();
      lblNext.Text = next; btn.Enabled = canSwitch;
      btn.Text = canSwitch ? "Switch to " + (now == "Headset" ? "Speakers" : "Headset") : "Switch";
    }
    public void SetPower(string text) { lblPower.Text = text; }
    public void SetInfo(string text) { lblInfo.Text = text; }
    public void SetVersion(string text, bool updateAvailable) {
      lblVersion.Text = text;
      btnUpdate.Text = updateAvailable ? "Update" : "Check";
      btnUpdate.BackColor = updateAvailable ? Color.FromArgb(16, 124, 16) : Color.FromArgb(60, 60, 68);
    }
  }

  public class SettingsForm : Form {
    public CheckBox Auto;
    public NumericUpDown OnDelay, OffDelay;
    static readonly Color Bg = Color.FromArgb(32, 32, 36), Dim = Color.FromArgb(150, 150, 160);

    static NumericUpDown Num(double v) {
      NumericUpDown n = new NumericUpDown();
      n.Minimum = 0; n.Maximum = 120; n.DecimalPlaces = 1; n.Increment = 0.5m;
      n.Value = (decimal)Math.Max(0, Math.Min(120, v)); n.Width = 70;
      n.BackColor = Color.FromArgb(48, 48, 54); n.ForeColor = Color.White;
      n.Anchor = AnchorStyles.Left;
      return n;
    }
    static Label L(string text, bool dim) {
      Label l = new Label(); l.Text = text; l.AutoSize = true; l.Anchor = AnchorStyles.Left;
      l.ForeColor = dim ? Dim : Color.White; if (dim) l.Font = new Font("Segoe UI", 8.5f);
      l.Margin = new Padding(0, 6, 12, 6);
      return l;
    }

    public SettingsForm(bool auto, double onDelay, double offDelay) {
      Text = "AudioToggle settings";
      FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
      StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
      BackColor = Bg; ForeColor = Color.White; Font = new Font("Segoe UI", 9.5f);
      AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;

      TableLayoutPanel t = new TableLayoutPanel();
      t.ColumnCount = 2; t.AutoSize = true; t.Padding = new Padding(18, 14, 18, 14);

      Auto = new CheckBox(); Auto.Text = "Switch automatically when the headset turns on or off";
      Auto.AutoSize = true; Auto.Checked = auto; Auto.Margin = new Padding(0, 0, 0, 10);
      t.Controls.Add(Auto, 0, 0); t.SetColumnSpan(Auto, 2);

      OnDelay = Num(onDelay); OffDelay = Num(offDelay);
      t.Controls.Add(L("Switch to headset after it turns on (seconds)", false), 0, 1); t.Controls.Add(OnDelay, 1, 1);
      t.Controls.Add(L("Switch to speakers after it turns off (seconds)", false), 0, 2); t.Controls.Add(OffDelay, 1, 2);
      Label hint = L("0 = as soon as it's noticed. Headset power is checked about once a second.", true);
      t.Controls.Add(hint, 0, 3); t.SetColumnSpan(hint, 2);

      FlowLayoutPanel buttons = new FlowLayoutPanel();
      buttons.FlowDirection = FlowDirection.RightToLeft; buttons.AutoSize = true; buttons.Dock = DockStyle.Fill;
      buttons.Margin = new Padding(0, 12, 0, 0);
      Button save = new Button(); save.Text = "Save"; save.DialogResult = DialogResult.OK; save.AutoSize = true;
      save.FlatStyle = FlatStyle.Flat; save.FlatAppearance.BorderSize = 0; save.BackColor = Color.FromArgb(0, 120, 215);
      Button cancel = new Button(); cancel.Text = "Cancel"; cancel.DialogResult = DialogResult.Cancel; cancel.AutoSize = true;
      cancel.FlatStyle = FlatStyle.Flat; cancel.FlatAppearance.BorderSize = 0; cancel.BackColor = Color.FromArgb(60, 60, 68);
      buttons.Controls.Add(save); buttons.Controls.Add(cancel);
      t.Controls.Add(buttons, 0, 4); t.SetColumnSpan(buttons, 2);

      AcceptButton = save; CancelButton = cancel;
      Controls.Add(t);
    }
  }

  public class Runner {
    public string HeadsetMatch, SpeakerMatch, DllPath, LogPath, HeadsetSound, SpeakerSound;
    public int[] HeadsetColor, SpeakerColor, OtherColor, BaseColor;
    public int[] TrayColor = new int[] { 0, 100, 0 };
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
    // ---- Tray icon: headphones / speaker glyph from Windows' icon font, tinted like G1 ----
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    Dictionary<string, Icon> icons = new Dictionary<string, Icon>();
    static string iconFont;

    static string IconFont() {
      if (iconFont != null) return iconFont;
      iconFont = "";
      using (System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection())
        foreach (string want in new string[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
          foreach (FontFamily f in fc.Families)
            if (f.Name == want) { iconFont = want; return iconFont; }
      return iconFont;
    }

    Icon IconFor(string label, Color color) {
      Icon ic;
      if (icons.TryGetValue(label, out ic)) return ic;
      string font = IconFont();
      if (font == "") return SystemIcons.Information;
      string glyph = label == "Headset" ? "\uE7F6" : label == "Speakers" ? "\uE7F5" : "\uE767";   // Headphone / Speakers / Volume
      int size = SystemInformation.SmallIconSize.Width;
      using (Bitmap bmp = new Bitmap(size, size))
      using (Graphics g = Graphics.FromImage(bmp))
      using (Font f = new Font(font, size * 0.78f, GraphicsUnit.Pixel))
      using (SolidBrush br = new SolidBrush(color))
      using (StringFormat sf = new StringFormat()) {
        g.Clear(Color.Transparent);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
        g.DrawString(glyph, f, br, new RectangleF(0, 0, size, size), sf);
        IntPtr h = bmp.GetHicon();
        ic = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
      }
      icons[label] = ic;
      return ic;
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
      Color tint = Col(TrayColor);   // same colour for every state; the glyph shows which device
      Icon icon = IconFor(label, tint);
      if (tray.Icon != icon) { tray.Icon = icon; if (form != null) form.Icon = icon; }
      if (cur != lastId) Log("Output is now: " + label);
      lastId = cur;

      if (form != null && form.Visible) {
        string curName = "";
        foreach (AudioDev d in Audio.ListOutputs()) if (d.Id == cur) curName = d.Name;
        string nextText = next == null ? "Nothing to switch to"
                        : (next == hs ? "Headset" : "Speakers") + "\n" + next.Name;
        form.SetState(label, curName, Col(c), nextText, next != null);
        form.SetInfo("Hotkey " + HotkeyText + "   |   G1 lighting " + (Led.Ok ? "on" : "off"));
      }
    }

    void ShowWindow() {
      if (form == null) {
        form = new StatusForm();
        if (tray.Icon != null) form.Icon = tray.Icon;
        form.ToggleClicked += (s, e) => { Log("Toggle from window"); Toggle(); };
        form.SettingsClicked += (s, e) => ShowSettings();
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
        powerBusy = false;
        try { if (ui.IsHandleCreated) ui.BeginInvoke((MethodInvoker)(() => OnPower(text))); } catch { }
      });
    }

    // ---- Auto-switch: follow the headset's power state (runs on the UI thread) ----
    public bool AutoSwitch = true;
    public int PowerPollSeconds = 1;
    public double OnDelay = 2, OffDelay = 4;   // seconds a new power state must hold before switching
    DateTime pendingSince;
    Control ui;                 // hidden control used to get back onto the UI thread
    int headsetState = -2;      // -2 = no reading yet, 0 = off, 1 = on
    int pendingState = -1;
    ToolStripMenuItem autoItem;

    static void SaveSetting(string path, string key, string value) {
      List<string> lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
      bool found = false;
      for (int i = 0; i < lines.Count; i++) {
        string t = lines[i].Trim();
        int eq = t.IndexOf('=');
        if (t.StartsWith("#") || eq <= 0) continue;
        if (t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { lines[i] = key + "=" + value; found = true; }
      }
      if (!found) lines.Add(key + "=" + value);
      File.WriteAllLines(path, lines.ToArray());
    }
    static string Num(double v) { return v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); }

    void ShowSettings() {
      using (SettingsForm f = new SettingsForm(AutoSwitch, OnDelay, OffDelay)) {
        DialogResult r = (form != null && form.Visible) ? f.ShowDialog(form) : f.ShowDialog();
        if (r != DialogResult.OK) return;
        AutoSwitch = f.Auto.Checked; OnDelay = (double)f.OnDelay.Value; OffDelay = (double)f.OffDelay.Value;
        if (autoItem != null) autoItem.Checked = AutoSwitch;
        try {
          SaveSetting(ConfigPath, "AutoSwitch", AutoSwitch ? "true" : "false");
          SaveSetting(ConfigPath, "HeadsetOnDelay", Num(OnDelay));
          SaveSetting(ConfigPath, "HeadsetOffDelay", Num(OffDelay));
        } catch (Exception ex) { Log("Saving settings failed: " + ex.Message); }
        Log("Settings: auto=" + AutoSwitch + " onDelay=" + Num(OnDelay) + "s offDelay=" + Num(OffDelay) + "s");
      }
    }

    void OnPower(string text) {
      if (text != powerText) Log("Power: " + text);
      powerText = text;
      if (form != null && form.Visible) form.SetPower(text);

      int st = text.StartsWith("On") ? 1 : text.StartsWith("Off") ? 0 : -1;
      // Some dongles stop reporting the headset entirely when it's off: once we've seen it on,
      // treat "not detected" as off too.
      if (st < 0 && text.StartsWith("Headset not detected") && headsetState >= 0) st = 0;
      if (st < 0) return;                                   // unknown: change nothing
      if (st != pendingState) { pendingState = st; pendingSince = DateTime.Now; }
      if (st == headsetState) return;
      double need = st == 1 ? OnDelay : OffDelay;
      if ((DateTime.Now - pendingSince).TotalSeconds < need) return;   // must hold for the configured time
      int prev = headsetState;
      headsetState = st;
      Log("Headset is now " + (st == 1 ? "ON" : "OFF") + (prev == -2 ? " (first reading)" : ""));
      if (!AutoSwitch) return;

      string cur = Audio.DefaultOutputId();
      AudioDev hs = Find(HeadsetMatch, null), sp = Find(SpeakerMatch, HeadsetMatch);
      if (st == 1 && prev != -2 && hs != null && cur != hs.Id) {
        Log("Auto-switch: headset turned on -> " + hs.Name);
        Audio.SetDefault(hs.Id); PlayCue(HeadsetSound);
      } else if (st == 0 && sp != null && (hs == null || cur == hs.Id)) {
        Log("Auto-switch: headset off -> " + sp.Name);
        Audio.SetDefault(sp.Id); PlayCue(SpeakerSound);
      }
      UpdateState();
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
      autoItem = new ToolStripMenuItem("Auto-switch with headset power");
      autoItem.CheckOnClick = true; autoItem.Checked = AutoSwitch;
      autoItem.CheckedChanged += (s, e) => {
        if (AutoSwitch == autoItem.Checked) return;
        AutoSwitch = autoItem.Checked; Log("Auto-switch " + (AutoSwitch ? "enabled" : "disabled"));
        try { SaveSetting(ConfigPath, "AutoSwitch", AutoSwitch ? "true" : "false"); } catch { }
      };
      menu.Items.Add(autoItem);
      menu.Items.Add("Settings...", null, (s, e) => ShowSettings());
      menu.Items.Add("Open settings", null, (s, e) => { try { Process.Start("notepad.exe", "\"" + ConfigPath + "\""); } catch { } });
      menu.Items.Add("Open log", null, (s, e) => { try { Process.Start("notepad.exe", "\"" + LogPath + "\""); } catch { } });
      menu.Items.Add("Restart (apply settings)", null, (s, e) => { RestartRequested = true; Application.ExitThread(); });
      menu.Items.Add("Exit", null, (s, e) => Application.ExitThread());
      tray.ContextMenuStrip = menu;
      tray.DoubleClick += (s, e) => ShowWindow();
      ui = new Control(); ui.CreateControl();
      IntPtr forceHandle = ui.Handle;   // make sure the handle exists on this thread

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
          int powerEvery = Math.Max(1, PowerPollSeconds * 1000 / PollMs);
          if ((AutoSwitch || (form != null && form.Visible)) && ticks % powerEvery == 0) RefreshPower();
        }
        catch (Exception ex) { Log("ERROR " + ex); }
      };
      UpdateState();
      RefreshPower();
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

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    public static void Main() {
      try { SetProcessDPIAware(); } catch { }   // crisp text on scaled displays
      Application.EnableVisualStyles();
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
        r.TrayColor    = Rgb(Get(cfg, "TrayColor", "0,100,0")) ?? new int[] { 0, 100, 0 };
        r.HeadsetSound = Get(cfg, "HeadsetSound", Path.Combine(media, "Speech On.wav"));
        r.SpeakerSound = Get(cfg, "SpeakerSound", Path.Combine(media, "Speech Off.wav"));
        r.DllPath      = Path.Combine(dir, "LogitechLedEnginesWrapper.dll");
        r.LogPath      = Path.Combine(dir, "AudioToggle.log");
        r.VersionPath  = Path.Combine(dir, "version.txt");
        r.UpdateScript = Path.Combine(dir, "Update.ps1");
        r.Repo         = Get(cfg, "UpdateRepo", "Benny79/audio-toggle");
        int poll; if (int.TryParse(Get(cfg, "PollMs", "1000"), out poll)) r.PollMs = poll;
        r.AutoSwitch = !Get(cfg, "AutoSwitch", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
        int pps; if (int.TryParse(Get(cfg, "PowerPollSeconds", "1"), out pps) && pps > 0) r.PowerPollSeconds = pps;
        System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
        double d;
        if (double.TryParse(Get(cfg, "HeadsetOnDelay", "2"), System.Globalization.NumberStyles.Float, inv, out d) && d >= 0) r.OnDelay = d;
        if (double.TryParse(Get(cfg, "HeadsetOffDelay", "4"), System.Globalization.NumberStyles.Float, inv, out d) && d >= 0) r.OffDelay = d;

        r.Run();

        if (r.RestartRequested) {
          mutex.ReleaseMutex();
          Process.Start(Path.Combine(dir, "AudioToggle.exe"));
        }
      }
    }
  }
}
