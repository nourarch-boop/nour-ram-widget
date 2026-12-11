using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace OrbitDesktop
{
    internal sealed class Preferences
    {
        internal static readonly string[] Names = { "Violet", "Lagoon", "Ember", "Rose" };
        internal static readonly string[][] Colors = {
            new[] { "#C5A1FF", "#9DE2C7", "#91C2FF", "#B5DBF6", "#2B2937" },
            new[] { "#6AE2D1", "#A3EDAF", "#8DD6FF", "#95DADB", "#17343C" },
            new[] { "#FFB974", "#E3D591", "#FF9D90", "#F7C897", "#392D2B" },
            new[] { "#F2A8D2", "#ACE3CC", "#CCB7FF", "#DFB7DE", "#392A3A" }
        };
        internal static readonly string[] Keys = { "Battery", "Download", "Upload", "Memory", "Surface" };
        internal string[] Palette = (string[])Colors[0].Clone();
        internal int Opacity = 100;
        internal int? X, Y;
        internal bool Pinned;
        internal static bool IsColor(string value)
        {
            int parsed;
            return value != null && value.Length == 7 && value[0] == '#' &&
                int.TryParse(value.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out parsed);
        }
        internal static Preferences Load(string path)
        {
            var result = new Preferences();
            if (!File.Exists(path)) return result;
            try
            {
                using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 8192 }))
                {
                    var root = XElement.Load(reader);
                    if (root.Name != "Orbit") return result;
                    for (int i = 0; i < Keys.Length; i++)
                    {
                        var color = (string)root.Attribute(Keys[i]);
                        if (IsColor(color)) result.Palette[i] = color.ToUpperInvariant();
                    }
                    int n;
                    if (int.TryParse((string)root.Attribute("Opacity"), out n)) result.Opacity = Math.Max(35, Math.Min(100,n));
                    if (int.TryParse((string)root.Attribute("X"), out n)) result.X = n;
                    if (int.TryParse((string)root.Attribute("Y"), out n)) result.Y = n;
                    bool.TryParse((string)root.Attribute("Pinned"), out result.Pinned);
                }
            }
            catch (XmlException) { }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return result;
        }
        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var root = new XElement("Orbit", new XAttribute("Opacity", Opacity), new XAttribute("Pinned", Pinned));
            if (X.HasValue && Y.HasValue) root.Add(new XAttribute("X", X.Value), new XAttribute("Y", Y.Value));
            for (int i = 0; i < Keys.Length; i++) root.Add(new XAttribute(Keys[i], Palette[i]));
            try
            {
                root.Save(tmp);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        internal string CurrentTheme()
        {
            for (int i = 0; i < Names.Length; i++) if (Palette.SequenceEqual(Colors[i])) return Names[i];
            return "Custom";
        }
    }
}
