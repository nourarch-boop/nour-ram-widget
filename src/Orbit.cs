using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using WPath = System.Windows.Shapes.Path;
using Path = System.IO.Path;

[assembly: AssemblyTitle("Nour RAM Widget")]
[assembly: AssemblyDescription("Desktop battery, network and memory monitor")]
[assembly: AssemblyProduct("Nour RAM Widget")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace OrbitDesktop
{
    internal static class Program
    {
        internal static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Orbit Desktop Widget");
        internal static void Log(string file, string message)
        {
            try
            {
                Directory.CreateDirectory(Data);
                File.WriteAllText(Path.Combine(Data, file), DateTimeOffset.Now.ToString("o") + " " + message);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        [STAThread]
        private static int Main()
        {
            try
            {
                using (var instance = new Mutex(false, @"Local\Nour.RAMWidget.1"))
                using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Nour.RAMWidget.Show.1"))
                {
                    bool first;
                    try { first = instance.WaitOne(0); } catch (AbandonedMutexException) { first = true; }
                    if (!first) { show.Set(); return 0; }
                    try
                    {
                        var app = new Application();
                        var widget = new Widget(Path.Combine(Data, "settings.xml"), show);
                        return app.Run(widget.Window);
                    }
                    finally { instance.ReleaseMutex(); }
                }
            }
            catch (Exception ex)
            {
                Log("last-error.txt", ex.ToString());
                MessageBox.Show("Nour RAM Widget could not open. " + ex.Message, "Nour RAM Widget", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }

    internal sealed class Widget
    {
        internal readonly Window Window;
        internal readonly Preferences Settings;
        private readonly string settingsPath;
        private readonly Sampler sampler = new Sampler();
        private readonly EventWaitHandle showEvent;
        private readonly DispatcherTimer checkShow = new DispatcherTimer();
        private System.Threading.Timer sampleTimer;
        private int sampling;
        private volatile bool closed;
        private int lastBattery = -2;
        private ContextMenu menu;
        private IntPtr hwnd;
        private readonly bool diagnostics;

        [StructLayout(LayoutKind.Sequential)]
        private struct Bounds { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Bounds bounds);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        private sealed class Owner : Forms.IWin32Window { public IntPtr Handle { get; set; } }
        internal Widget(string settingsPath, EventWaitHandle showEvent, bool diagnostics = true)
        {
            this.settingsPath = settingsPath;
            this.showEvent = showEvent;
            this.diagnostics = diagnostics;
            Settings = Preferences.Load(settingsPath);
            using (var stream = typeof(Widget).Assembly.GetManifestResourceStream("Orbit.xaml"))
                Window = (Window)XamlReader.Load(stream);
            Part<WPath>("Ticks").Data = Ticks();
            Part<WPath>("Track").Data = Arc(100);
            Paint();
            Display(new Readings());
            BuildMenu();
            Window.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (Mouse.LeftButton != MouseButtonState.Pressed) return;
                Window.DragMove();
                CapturePosition();
                Save();
            };
            Window.SourceInitialized += delegate { hwnd = new WindowInteropHelper(Window).Handle; Place(); };
            Window.ContentRendered += delegate
            {
                BringForward();
                if (sampleTimer == null) sampleTimer = new System.Threading.Timer(Poll, null, 0, 1500);
            };
            checkShow.Interval = TimeSpan.FromMilliseconds(500);
            checkShow.Tick += delegate { if (this.showEvent.WaitOne(0)) { Place(); BringForward(); } };
            checkShow.Start();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
            Window.Closed += delegate
            {
                closed = true;
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                checkShow.Stop();
                if (sampleTimer != null) sampleTimer.Dispose();
            };
        }
        internal T Part<T>(string name) where T : class { return (T)Window.FindName(name); }
        private static Point OnDial(double radius, double angle)
        {
            double a = angle * Math.PI / 180;
            return new Point(100 + radius*Math.Cos(a), 97 + radius*Math.Sin(a));
        }
        internal static Geometry Arc(int percent)
        {
            if (percent <= 0) return Geometry.Empty;
            var geometry = new StreamGeometry();
            double sweep = Math.Min(100, percent) * 2.7;
            using (var pen = geometry.Open())
            {
                pen.BeginFigure(OnDial(62,135), false, false);
                pen.ArcTo(OnDial(62,135+sweep), new Size(62,62), 0, sweep>180, SweepDirection.Clockwise, true, false);
            }
            geometry.Freeze();
            return geometry;
        }
        private static Geometry Ticks()
        {
            var ticks = new StreamGeometry();
            using (var pen = ticks.Open())
                for (int i=0; i<=54; i++)
                {
                    pen.BeginFigure(OnDial(i%5 == 0 ? 73 : 76, 135+i*5), false, false);
                    pen.LineTo(OnDial(79,135+i*5),true,false);
                }
            ticks.Freeze();
            return ticks;
        }
        private static Color Mix(Color a, Color b, double proportion)
        {
            return Color.FromRgb((byte)(a.R+(b.R-a.R)*proportion), (byte)(a.G+(b.G-a.G)*proportion), (byte)(a.B+(b.B-a.B)*proportion));
        }
        private static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        private static SolidColorBrush Brush(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
        private void Paint()
        {
            var p = Settings.Palette;
            var surface = ColorOf(p[4]);
            bool light = surface.R*0.2126 + surface.G*0.7152 + surface.B*0.0722 > 155;
            var ink = light ? ColorOf("#161420") : ColorOf("#FAF6FF");
            var muted = Brush(Mix(ink,surface,.23));
            var track = Brush(Mix(surface,ink,.16));
            var shell = Part<Border>("Shell");
            shell.Background = new LinearGradientBrush(Mix(surface,Colors.White,.045), Mix(surface,Colors.Black,.23), 38);
            shell.BorderBrush = Brush(Mix(surface,ink,.20));
            var dial = Part<Ellipse>("Dial");
            dial.Fill = Brush(Mix(surface,Colors.Black,.13));
            dial.Stroke = track;
            foreach (UIElement child in ((Canvas)dial.Parent).Children)
            {
                var label = child as TextBlock;
                if (label != null) label.Foreground = label.FontSize >= 16 ? Brush(ink) : muted;
                var rule = child as Rectangle;
                if (rule != null) rule.Fill = track;
            }
            Part<WPath>("Ticks").Stroke = Brush(Mix(surface,ink,.51));
            Part<WPath>("Track").Stroke = track;
            Part<WPath>("BatteryArc").Stroke = Brush(ColorOf(p[0]));
            Part<WPath>("DownArrow").Stroke = Brush(ColorOf(p[1]));
            Part<WPath>("UpArrow").Stroke = Brush(ColorOf(p[2]));
            Part<TextBlock>("RamValue").Foreground = Part<Rectangle>("RamBar").Fill = Brush(ColorOf(p[3]));
            Window.Opacity = Settings.Opacity / 100.0;
            Window.Topmost = Settings.Pinned;
        }
        private void Save()
        {
            try { Settings.Save(settingsPath); }
            catch (IOException ex) { ReportSaveError(ex); }
            catch (UnauthorizedAccessException ex) { ReportSaveError(ex); }
        }
        private void ReportSaveError(Exception ex)
        {
            Program.Log("last-error.txt", ex.ToString());
            MessageBox.Show(Window, "Nour RAM Widget could not save your preferences. " + ex.Message, "Nour RAM Widget");
        }
        private void Changed() { Paint(); Save(); }
        private static MenuItem Item(string label, Action action)
        {
            var item = new MenuItem { Header = label };
            if (action != null) item.Click += delegate { action(); };
            return item;
        }
        private void BuildMenu()
        {
            menu = new ContextMenu();
            var transparency = Item("Transparency", null);
            foreach (int n in new[] {0, 15, 30, 45, 65})
            {
                int percent = n;
                var entry = Item(n == 0 ? "0% (solid)" : n+"%", delegate { Settings.Opacity = 100-percent; Changed(); });
                entry.Tag = 100-n;
                transparency.Items.Add(entry);
            }
            menu.Items.Add(transparency);
            var palettes = Item("Color theme", null);
            for (int i=0; i<Preferences.Names.Length; i++)
            {
                int index = i;
                palettes.Items.Add(Item(Preferences.Names[i], delegate { Settings.Palette = (string[])Preferences.Colors[index].Clone(); Changed(); }));
            }
            menu.Items.Add(palettes);
            var custom = Item("Custom colors", null);
            string[] labels = {"Battery ring", "Download arrow", "Upload arrow", "RAM meter", "Background"};
            for (int i=0; i<labels.Length; i++)
            {
                int index=i;
                custom.Items.Add(Item(labels[i]+"…", delegate { ChooseColor(index); }));
            }
            menu.Items.Add(custom);
            menu.Items.Add(new Separator());
            var pin = Item("Always on top", delegate { Settings.Pinned = !Settings.Pinned; Changed(); });
            menu.Items.Add(pin);
            menu.Items.Add(Item("Reset appearance", delegate {
                Settings.Palette = (string[])Preferences.Colors[0].Clone(); Settings.Opacity=100; Changed();
            }));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Exit Nour RAM Widget", delegate { Window.Close(); }));
            menu.Opened += delegate
            {
                foreach (MenuItem entry in transparency.Items) entry.IsChecked = Settings.Opacity == (int)entry.Tag;
                foreach (MenuItem entry in palettes.Items) entry.IsChecked = (string)entry.Header == Settings.CurrentTheme();
                pin.IsChecked = Settings.Pinned;
            };
            Window.ContextMenu = menu;
        }
        private void ChooseColor(int index)
        {
            using (var dialog = new Forms.ColorDialog { FullOpen=true, Color=System.Drawing.ColorTranslator.FromHtml(Settings.Palette[index]) })
            {
                if (dialog.ShowDialog(new Owner { Handle=hwnd }) != Forms.DialogResult.OK) return;
                var c = dialog.Color;
                Settings.Palette[index] = string.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);
                Changed();
            }
        }
        private void BringForward()
        {
            Window.Topmost=true;
            Window.Activate();
            Window.Topmost=Settings.Pinned;
        }
        private void CapturePosition()
        {
            Bounds b;
            if (GetWindowRect(hwnd,out b)) { Settings.X=b.Left; Settings.Y=b.Top; }
        }
        private void DisplayChanged(object sender, EventArgs e)
        {
            if (!Window.Dispatcher.HasShutdownStarted) Window.Dispatcher.BeginInvoke(new Action(Place));
        }
        private void Place()
        {
            Bounds b;
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd,out b)) return;
            var screen = Settings.X.HasValue && Settings.Y.HasValue
                ? Forms.Screen.FromPoint(new System.Drawing.Point(Settings.X.Value,Settings.Y.Value)) : Forms.Screen.PrimaryScreen;
            var area = screen.WorkingArea;
            int w = Math.Max(1,b.Right-b.Left), h = Math.Max(1,b.Bottom-b.Top);
            int x = Math.Max(area.Left, Math.Min(Settings.X ?? area.Right-w-24,area.Right-w));
            int y = Math.Max(area.Top, Math.Min(Settings.Y ?? area.Top+24,area.Bottom-h));
            SetWindowPos(hwnd,IntPtr.Zero,x,y,0,0,0x15);
        }
        private static string Speed(double rate) { return double.IsNaN(rate) ? "— MB/s" : rate.ToString("N2",CultureInfo.CurrentCulture)+" MB/s"; }
        internal void Display(Readings r)
        {
            Part<TextBlock>("Download").Text=Speed(r.Download);
            Part<TextBlock>("Upload").Text=Speed(r.Upload);
            Part<TextBlock>("BatteryValue").Text=r.Battery < 0 ? "—" : r.Battery+"%";
            Part<TextBlock>("PowerLabel").Text=r.Power;
            if (r.Battery != lastBattery) { Part<WPath>("BatteryArc").Data=Arc(r.Battery); lastBattery=r.Battery; }
            Part<TextBlock>("RamValue").Text=r.Ram < 0 ? "—" : r.Ram+"%";
            Part<Rectangle>("RamBar").Width=Math.Max(0,r.Ram)*1.86;
        }
        private bool reported;
        private void Poll(object ignored)
        {
            if (closed || Interlocked.Exchange(ref sampling, 1) != 0) return;
            try
            {
                var r=sampler.Read();
                if (!closed && !Window.Dispatcher.HasShutdownStarted)
                    Window.Dispatcher.BeginInvoke(new Action(delegate {
                        if (closed) return;
                        Display(r);
                        if (!reported && diagnostics)
                        {
                            reported=true;
                            Program.Log("last-start.txt", "Rendered Nour RAM Widget. Battery "+Part<TextBlock>("BatteryValue").Text+
                                ", RAM "+Part<TextBlock>("RamValue").Text+", taskbar "+Window.ShowInTaskbar+", theme "+Settings.CurrentTheme()+".");
                        }
                    }));
            }
            catch (Exception e) { if (!closed) Program.Log("last-error.txt",e.ToString()); }
            finally { Interlocked.Exchange(ref sampling,0); }
        }
    }
}
