using System;
using System.Collections.Generic;
using System.ComponentModel;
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

        public WindowRef Copy() => (WindowRef)MemberwiseClone();
    }

    /// <summary>Un recuadro vigilado y el punto donde se pulsa cuando tiene el color.</summary>
    public class ZoneArea
    {
        public int X, Y, Width, Height;
        public WindowRef? Window;
        public bool HasPoint;
        public int PointX, PointY;

        [XmlIgnore]
        public bool Exists => Width > 0 && Height > 0;

        public ZoneArea Copy()
        {
            var copy = (ZoneArea)MemberwiseClone();
            copy.Window = Window?.Copy();
            return copy;
        }
    }

    public class Profile
    {
        public string Name = "Perfil 1";

        /// <summary>La zona 1 manda sobre la 2. La 2 es opcional.</summary>
        public ZoneArea Zone1 = new ZoneArea();
        public ZoneArea Zone2 = new ZoneArea();
        public bool FollowWindow;

        public List<string> Colors = new List<string>();
        public int Tolerance = 15;
        public int MinPercent = 50;

        public ClickTarget Target = ClickTarget.FixedPoint;
        public ClickButton Button = ClickButton.Left;
        public bool DoubleClick;
        /// <summary>Después de cada clic, deja el ratón donde lo tenía el usuario.</summary>
        public bool ReturnMouse = true;
        /// <summary>Tiempo que el usuario debe llevar sin tocar el ratón antes de moverlo. 0 = no esperar.</summary>
        public int StillMs = 500;
        /// <summary>Tiempo que el usuario debe llevar sin tocar el teclado antes de un clic. 0 = no esperar.</summary>
        public int KeyboardStillMs = 4000;

        public ClickMode Mode = ClickMode.Automatic;
        public int HoldKey = DefaultKeys.F7;

        public int IntervalMs = 100;
        public int InitialDelayMs;
        public int MaxClicks;

        // Perfiles de la versión 1.0, con una sola zona: se leen y pasan a ser la zona 1.
        // Al valer lo mismo que su DefaultValue, no se vuelven a escribir.
        [DefaultValue(0)] public int ZoneX, ZoneY, ZoneWidth, ZoneHeight, PointX, PointY;
        [DefaultValue(false)] public bool HasPoint;
        public WindowRef? Window;

        /// <summary>Por orden de prioridad.</summary>
        [XmlIgnore]
        public ZoneArea[] Zones => new[] { Zone1, Zone2 };

        public Profile Copy(string name)
        {
            var copy = (Profile)MemberwiseClone();
            copy.Name = name;
            copy.Colors = new List<string>(Colors);
            copy.Zone1 = Zone1.Copy();
            copy.Zone2 = Zone2.Copy();
            return copy;
        }

        private void MigrateSingleZone()
        {
            if (!Zone1.Exists && ZoneWidth > 0 && ZoneHeight > 0)
            {
                Zone1 = new ZoneArea
                {
                    X = ZoneX, Y = ZoneY, Width = ZoneWidth, Height = ZoneHeight, Window = Window,
                    HasPoint = HasPoint, PointX = PointX, PointY = PointY
                };
            }
            ZoneX = ZoneY = ZoneWidth = ZoneHeight = PointX = PointY = 0;
            HasPoint = false;
            Window = null;
        }

        /// <summary>Corrige valores imposibles (por ejemplo, de un archivo editado a mano).</summary>
        public void Normalize()
        {
            MigrateSingleZone();
            Tolerance = Clamp(Tolerance, 0, 100);
            MinPercent = Clamp(MinPercent, 1, 100);
            IntervalMs = Clamp(IntervalMs, Limits.MinInterval, Limits.MaxInterval);
            InitialDelayMs = Clamp(InitialDelayMs, 0, Limits.MaxInterval);
            StillMs = Clamp(StillMs, 0, Limits.MaxStill);
            KeyboardStillMs = Clamp(KeyboardStillMs, 0, Limits.MaxStill);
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
        public const int MaxStill = 60000;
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
