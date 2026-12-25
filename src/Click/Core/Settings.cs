using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace ClickPorColor.Core
{
    public enum ClickTarget { FixedPoint, ZoneCenter, Cursor }
    public enum ClickButton { Left, Right }
    public enum ClickMode { Automatic, HoldKey }

    /// <summary>Ventana a la que pertenece la zona y dónde estaba al elegirla.</summary>
    public class WindowRef
    {
        public string Process = "";
        public string ClassName = "";
        public string Title = "";
        public int X;
        public int Y;
    }

    public class Profile
    {
        public string Name = "Perfil 1";

        public int ZoneX, ZoneY, ZoneWidth, ZoneHeight;
        public WindowRef? Window;
        public bool FollowWindow;

        public List<string> Colors = new List<string>();
        public int Tolerance = 15;
        public int MinPercent = 50;

        public ClickTarget Target = ClickTarget.FixedPoint;
        public bool HasPoint;
        public int PointX, PointY;
        public ClickButton Button = ClickButton.Left;
        public bool DoubleClick;

        public ClickMode Mode = ClickMode.Automatic;
        public int HoldKey = DefaultKeys.F7;

        public int IntervalMs = 100;
        public int InitialDelayMs;
        public int MaxClicks;

        [XmlIgnore]
        public bool HasZone => ZoneWidth > 0 && ZoneHeight > 0;

        public Profile Copy(string name)
        {
            var copy = (Profile)MemberwiseClone();
            copy.Name = name;
            copy.Colors = new List<string>(Colors);
            if (Window != null)
            {
                copy.Window = new WindowRef
                {
                    Process = Window.Process, ClassName = Window.ClassName, Title = Window.Title,
                    X = Window.X, Y = Window.Y
                };
            }
            return copy;
        }

        /// <summary>Corrige valores imposibles (por ejemplo, de un archivo editado a mano).</summary>
        public void Normalize()
        {
            Tolerance = Clamp(Tolerance, 0, 100);
            MinPercent = Clamp(MinPercent, 1, 100);
            IntervalMs = Clamp(IntervalMs, Limits.MinInterval, Limits.MaxInterval);
            InitialDelayMs = Clamp(InitialDelayMs, 0, Limits.MaxInterval);
            MaxClicks = Clamp(MaxClicks, 0, Limits.MaxClicks);
            Colors = Colors.Where(c => ColorMatch.TryParse(c, out _)).Distinct().ToList();
        }

        private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
    }

    public static class Limits
    {
        public const int MinInterval = 10;
        public const int MaxInterval = 3600000;
        public const int MaxClicks = 1000000;
    }

    /// <summary>Códigos de tecla de Windows usados como valores por defecto.</summary>
    public static class DefaultKeys
    {
        public const int F6 = 0x75;
        public const int F7 = 0x76;
        public const int F8 = 0x77;
    }

    public class AppSettings
    {
        public List<Profile> Profiles = new List<Profile>();
        public string CurrentProfile = "";
        public int ToggleKey = DefaultKeys.F6;
        public int StopKey = DefaultKeys.F8;

        [XmlIgnore]
        public Profile Current =>
            Profiles.FirstOrDefault(p => p.Name == CurrentProfile) ?? Profiles[0];

        public static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Click", "perfiles.xml");

        public static AppSettings Load(string path)
        {
            AppSettings settings;
            try
            {
                using (var file = File.OpenRead(path))
                    settings = (AppSettings)new XmlSerializer(typeof(AppSettings)).Deserialize(file)!;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                settings = new AppSettings();
            }
            catch (InvalidOperationException)
            {
                // Archivo dañado: se aparta para no perderlo y se empieza de cero.
                try { File.Copy(path, path + ".dañado", true); } catch (IOException) { }
                settings = new AppSettings();
            }

            if (settings.Profiles.Count == 0) settings.Profiles.Add(new Profile());
            foreach (Profile p in settings.Profiles) p.Normalize();
            settings.CurrentProfile = settings.Current.Name;
            return settings;
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Primero a un archivo temporal: si se corta la luz, el bueno sigue entero.
            string temp = path + ".tmp";
            using (var file = File.Create(temp))
                new XmlSerializer(typeof(AppSettings)).Serialize(file, this);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
