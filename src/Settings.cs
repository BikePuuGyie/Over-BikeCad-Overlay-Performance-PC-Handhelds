using System;
using System.IO;
using System.Text.Json;

namespace OverBikeCad
{
    public class Settings
    {
        public int Size { get; set; } = 0;              // 0 = 1x, 1 = 1.5x, 2 = 0.5x
        public bool Graph { get; set; }
        public System.Collections.Generic.Dictionary<string,Settings> Profiles { get; set; } = new();
        [System.Text.Json.Serialization.JsonIgnore] public Settings Parent { get; set; }
        public Settings ForGame(string name)
        {
            if (!Profiles.TryGetValue(name, out var profile))
                Profiles[name] = profile = new Settings { Size=Size, Target=Target, Compact=Compact, Graph=Graph, Corner=Corner, Left=Left, Top=Top };
            profile.Parent = this;
            profile.Visible = Visible;
            profile.AutoHide = AutoHide;
            return profile;
        }

        public bool Compact { get; set; } = false;      // false = Full, true = Compact (F5)
        public string Corner { get; set; } = "TopLeft"; // TopLeft, TopRight, BottomLeft, BottomRight, Custom
        public double Left { get; set; } = 16;
        public double Top { get; set; } = 16;
        public bool Visible { get; set; } = true;
        public bool AutoHide { get; set; }
        public int Target { get; set; }

        public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OverBikeCad");
        static string FilePath => Path.Combine(Dir, "settings.json");

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
                    if (s.Size < 0 || s.Size > 2) s.Size = 0;
                    if (s.Target is < 0 or > 1000) s.Target = 0;
                    return s;
                }
            }
            catch { }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                if (Parent != null)
                {
                    Parent.Visible=Visible;
                    Parent.AutoHide=AutoHide;
                    Parent.Save();
                    return;
                }
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}
