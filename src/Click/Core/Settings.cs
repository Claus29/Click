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
        /// <summary>La ventana exacta, mientras siga abierta. Distingue dos con el mismo título. No se guarda.</summary>
        [XmlIgnore] public IntPtr Handle;

        public WindowRef Copy() => (WindowRef)MemberwiseClone();

        /// <summary>Si las dos describen la misma ventana, aunque se guardaran en sitios distintos.</summary>
        public bool SameWindow(WindowRef? other) =>
            SameProgram(other) && Title == other!.Title && Handle == other.Handle;

        /// <summary>Si son ventanas del mismo tipo y programa. El título no cuenta: en un navegador cambia con la página.</summary>
        public bool SameProgram(WindowRef? other) =>
            other != null && Process == other.Process && ClassName == other.ClassName;
    }

    /// <summary>Un recuadro vigilado, los colores que se buscan en él y el punto donde se pulsa cuando aparecen.</summary>
    public class ZoneArea
    {
        public int X, Y, Width, Height;
        public WindowRef? Window;
        public bool HasPoint;
        public int PointX, PointY;

        public List<string> Colors = new List<string>();
        public int Tolerance = 15;
        public int MinPercent = 50;
        /// <summary>Desactivada por el usuario: sigue en su sitio, pero su color no cuenta.</summary>
        [DefaultValue(false)] public bool Off;

        [XmlIgnore]
        public bool Exists => Width > 0 && Height > 0;

        /// <summary>
        /// Coloca la zona a cierta distancia de donde estaba en start. El punto de clic la acompaña si está
        /// dentro de ella; si está fuera (otro botón), se queda en su sitio.
        /// </summary>
        public void MoveFrom(ZoneArea start, int dx, int dy)
        {
            bool inside = start.PointX >= start.X && start.PointX < start.X + start.Width
                && start.PointY >= start.Y && start.PointY < start.Y + start.Height;
            X = start.X + dx;
            Y = start.Y + dy;
            PointX = start.PointX + (inside ? dx : 0);
            PointY = start.PointY + (inside ? dy : 0);
        }

        public ZoneArea Copy()
        {
            var copy = (ZoneArea)MemberwiseClone();
            copy.Window = Window?.Copy();
            copy.Colors = new List<string>(Colors);
            return copy;
        }

        public void Normalize()
        {
            Tolerance = Limits.Clamp(Tolerance, 0, 100);
            MinPercent = Limits.Clamp(MinPercent, 1, 100);
            Colors = Colors.Where(c => ColorMatch.TryParse(c, out _)).Distinct().ToList();
        }
    }

    public class Profile
    {
        public string Name = "Perfil 1";

        /// <summary>Todas las que se quieran, por orden de prioridad: cada una manda sobre las siguientes.</summary>
        public List<ZoneArea> Zones = new List<ZoneArea>();
        public bool FollowWindow;
        /// <summary>Ventana elegida: se lee y se pulsa dentro de ella sin usar el ratón, aunque otra la tape. null = toda la pantalla.</summary>
        public WindowRef? Background;

        public ClickTarget Target = ClickTarget.FixedPoint;
        public ClickButton Button = ClickButton.Left;
        public bool DoubleClick;
        /// <summary>Después de cada clic, deja el ratón donde lo tenía el usuario.</summary>
        public bool ReturnMouse = true;
        /// <summary>Al acabar los clics, vuelve a poner delante la ventana que usaba el usuario.</summary>
        public bool ReturnWindow = true;
        /// <summary>Tiempo que el usuario debe llevar sin tocar el ratón antes de moverlo. 0 = no esperar.</summary>
        public int StillMs = 500;
        /// <summary>Tiempo que el usuario debe llevar sin tocar el teclado antes de un clic. 0 = no esperar.</summary>
        public int KeyboardStillMs = 4000;

        public ClickMode Mode = ClickMode.Automatic;
        public int HoldKey = DefaultKeys.F7;

        public int IntervalMs = 100;
        public int InitialDelayMs;
        public int MaxClicks;

        // Perfiles hasta la versión 1.4, con dos zonas y los mismos colores para las dos: se leen y pasan a Zones.
        // Lo que está vacío o vale lo mismo que su DefaultValue no se vuelve a escribir.
        public ZoneArea? Zone1, Zone2;
        public List<string>? Colors;
        [DefaultValue(-1)] public int Tolerance = -1, MinPercent = -1;

        // Perfiles de la versión 1.0, con una sola zona.
        [DefaultValue(0)] public int ZoneX, ZoneY, ZoneWidth, ZoneHeight, PointX, PointY;
        [DefaultValue(false)] public bool HasPoint;
        public WindowRef? Window;

        public Profile Copy(string name)
        {
            var copy = (Profile)MemberwiseClone();
            copy.Name = name;
            copy.Zones = Zones.Select(z => z.Copy()).ToList();
            copy.Background = Background?.Copy();
            return copy;
        }

        private void MigrateOldZones()
        {
            ZoneArea first = Zone1 ?? new ZoneArea();
            if (!first.Exists && ZoneWidth > 0 && ZoneHeight > 0)
            {
                first = new ZoneArea
                {
                    X = ZoneX, Y = ZoneY, Width = ZoneWidth, Height = ZoneHeight, Window = Window,
                    HasPoint = HasPoint, PointX = PointX, PointY = PointY
                };
            }
            ZoneX = ZoneY = ZoneWidth = ZoneHeight = PointX = PointY = 0;
            HasPoint = false;
            Window = null;

            var old = new[] { first, Zone2 ?? new ZoneArea() }.Where(z => z.Exists).ToList();
            // Si ya había colores pero ninguna zona, se conservan en una por elegir.
            if (old.Count == 0 && Zones.Count == 0 && Colors?.Count > 0) old.Add(first);
            foreach (ZoneArea zone in old)
            {
                if (Colors != null) zone.Colors = new List<string>(Colors);
                if (Tolerance >= 0) zone.Tolerance = Tolerance;
                if (MinPercent >= 0) zone.MinPercent = MinPercent;
                Zones.Add(zone);
            }
            Zone1 = Zone2 = null;
            Colors = null;
            Tolerance = MinPercent = -1;
        }

        /// <summary>Elige la única ventana donde se trabaja, o null para usar toda la pantalla con el ratón.</summary>
        public void WorkIn(WindowRef? window)
        {
            Background = window;
            if (window == null) return;
            FollowWindow = true;
            if (Target == ClickTarget.Cursor) Target = ClickTarget.ZoneCenter; // el ratón no interviene
        }

        /// <summary>Corrige valores imposibles (por ejemplo, de un archivo editado a mano).</summary>
        public void Normalize()
        {
            MigrateOldZones();
            foreach (ZoneArea zone in Zones) zone.Normalize();
            WorkIn(Background);
            IntervalMs = Limits.Clamp(IntervalMs, Limits.MinInterval, Limits.MaxInterval);
            InitialDelayMs = Limits.Clamp(InitialDelayMs, 0, Limits.MaxInterval);
            StillMs = Limits.Clamp(StillMs, 0, Limits.MaxStill);
            KeyboardStillMs = Limits.Clamp(KeyboardStillMs, 0, Limits.MaxStill);
            MaxClicks = Limits.Clamp(MaxClicks, 0, Limits.MaxClicks);
        }
    }

    public static class Limits
    {
        public const int MinInterval = 10;
        public const int MaxInterval = 3600000;
        public const int MaxClicks = 1000000;
        public const int MaxStill = 60000;

        public static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
    }

    /// <summary>Códigos de tecla de Windows usados como valores por defecto.</summary>
    public static class DefaultKeys
    {
        public const int Shift = 0x10;
        public const int Ctrl = 0x11;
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
        /// <summary>Con esta tecla pulsada se mueven las zonas con el ratón. 0 = ninguna.</summary>
        public int MoveKey = DefaultKeys.Ctrl;

        /// <summary>Con esta tecla pulsada, un clic desactiva una zona o la vuelve a activar. 0 = ninguna.</summary>
        public int OffKey = DefaultKeys.Shift;

        private static bool IsPermission(Profile p, int key) => p.Mode == ClickMode.HoldKey && p.HoldKey == key;

        /// <summary>La tecla de mover, o 0 si este perfil ya la usa como tecla de permiso.</summary>
        public int MoveKeyFor(Profile p) => IsPermission(p, MoveKey) ? 0 : MoveKey;

        /// <summary>La tecla de desactivar, o 0 si ya sirve para mover o como tecla de permiso.</summary>
        public int OffKeyFor(Profile p) => OffKey == MoveKey || IsPermission(p, OffKey) ? 0 : OffKey;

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
