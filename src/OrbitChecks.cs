using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OrbitDesktop
{
    internal static class Checks
    {
        private static void Expect(bool condition, string detail) { if (!condition) throw new Exception(detail); }
        private static void Click(MenuItem item) { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); }
        private static MenuItem Select(ItemCollection collection, string label)
        {
            return collection.OfType<MenuItem>().Single(m => (string)m.Header == label);
        }
        [STAThread]
        private static int Main()
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            string prefs=Path.Combine(folder,"orbit-check-settings.xml");
            if (File.Exists(prefs)) File.Delete(prefs);
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset))
            {
                var w = new Widget(prefs, signal, false);
                w.Window.Show();
                w.Window.UpdateLayout();
                Expect(!w.Window.ShowInTaskbar,"Taskbar icon enabled");
                var sampler=new Sampler();
                sampler.Read();
                Thread.Sleep(160);
                var live=sampler.Read();
                Expect(live.Ram >= 0 && live.Ram <= 100 && live.Battery <= 100 && !double.IsNaN(live.Upload),"Invalid live readings");
                w.Display(live);
                w.Window.UpdateLayout();
                Expect(w.Part<TextBlock>("RamValue").Text==live.Ram+"%","Live memory label did not update");
                var image=new RenderTargetBitmap(431,194,96,96,PixelFormats.Pbgra32);
                image.Render(w.Window.Content as Visual);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using (var file=File.Create(Path.Combine(folder,"orbit-native-preview.png"))) png.Save(file);
                var menu=w.Window.ContextMenu;
                menu.PlacementTarget=w.Window;
                menu.IsOpen=true;
                Expect(menu.IsOpen,"Menu failed to open");
                var palettes=Select(menu.Items,"Color theme");
                foreach (string theme in Preferences.Names)
                {
                    Click(Select(palettes.Items,theme));
                    Expect(w.Settings.CurrentTheme()==theme, "Palette selection failed");
                }
                var transparency=Select(menu.Items,"Transparency");
                foreach (MenuItem entry in transparency.Items)
                {
                    Click(entry);
                    Expect(w.Window.Opacity==(int)entry.Tag/100.0,"Window opacity mismatch");
                }
                Expect(Select(menu.Items,"Custom colors").Items.Count==5,"Missing custom color controls");
                menu.IsOpen=false;
                w.Settings.Palette[0]="#D484AB"; w.Settings.X=100; w.Settings.Y=100; w.Settings.Save(prefs);
                w.Window.Close();
                var again=new Widget(prefs,signal,false);
                again.Window.Show();
                Expect(again.Settings.CurrentTheme()=="Custom" && again.Settings.Palette[0]=="#D484AB" && again.Window.Opacity==.35 &&
                       again.Settings.X==100, "Custom appearance did not survive restart");
                Click(Select(again.Window.ContextMenu.Items,"Reset appearance"));
                Expect(again.Settings.CurrentTheme()=="Violet" && again.Window.Opacity==1, "Reset failed");
                foreach (int amount in new[] {-1,0,1,50,99,100})
                {
                    again.Display(new Readings {Battery=amount,Ram=amount});
                    Expect(again.Part<TextBlock>("BatteryValue").Text==(amount<0?"—":amount+"%"),"Battery display");
                    Expect(Widget.Arc(amount).IsEmpty()==(amount<=0),"Battery sweep");
                }
                Expect(Sampler.PowerLabel(1,8)=="CHARGING" && Sampler.PowerLabel(1,128)=="NO BATTERY","Power state");
                Expect(Sampler.Delta(1,100)==0 && Sampler.Delta(6000000000,5999999000)==1000,"Network counter reset or overflow");
                again.Window.Close();
                File.WriteAllText(prefs,"<broken");
                Expect(Preferences.Load(prefs).CurrentTheme()=="Violet","Malformed settings recovery");
                File.Delete(prefs);
                Console.WriteLine("Verified native render, menu, 4 palettes, 5 transparency levels, persistence, reset, metric endpoints and malformed settings recovery. Battery {0}%, RAM {1}%.",live.Battery,live.Ram);
            }
            app.Shutdown();
            return 0;
        }
    }
}
