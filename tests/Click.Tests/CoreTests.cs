using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using ClickPorColor.Core;
using Xunit;

public class ColorMatchTests
{
    private const int Yellow = 0xFFD700, Gray = 0xC0C0C0;

    [Theory]
    [InlineData("#FFD700", 0xFFD700)]
    [InlineData("ffd700", 0xFFD700)]
    [InlineData(" 255, 215, 0 ", 0xFFD700)]
    [InlineData("0 0 0", 0)]
    public void Lee_codigos_validos(string text, int expected)
    {
        Assert.True(ColorMatch.TryParse(text, out int rgb));
        Assert.Equal(expected, rgb);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("#FFF")]
    [InlineData("256,0,0")]
    [InlineData("-1,0,0")]
    [InlineData("amarillo")]
    [InlineData("#GGGGGG")]
    public void Rechaza_codigos_invalidos(string? text) => Assert.False(ColorMatch.TryParse(text, out _));

    [Fact]
    public void El_gris_no_se_confunde_con_el_amarillo()
    {
        foreach (int gray in new[] { 0x000000, 0x404040, 0x808080, Gray, 0xE0E0E0, 0xFFFFFF })
            Assert.Equal(0, ColorMatch.Fraction(new[] { gray }, 1, new[] { Yellow }, 15));
    }

    [Fact]
    public void La_tolerancia_acepta_tonos_parecidos()
    {
        int[] almost = { 0xFFDC20 };
        Assert.Equal(1, ColorMatch.Fraction(almost, 1, new[] { Yellow }, 15));
        Assert.Equal(0, ColorMatch.Fraction(almost, 1, new[] { Yellow }, 0));
        Assert.Equal(1, ColorMatch.Fraction(new[] { Yellow }, 1, new[] { Yellow }, 0));
        Assert.Equal(1, ColorMatch.Fraction(new[] { 0 }, 1, new[] { 0xFFFFFF }, 100));
    }

    [Fact]
    public void Ignora_el_canal_alfa() =>
        Assert.Equal(1, ColorMatch.Fraction(new[] { unchecked((int)0xFFFFD700) }, 1, new[] { Yellow }, 0));

    [Fact]
    public void Cuenta_la_parte_que_coincide_con_cualquiera_de_los_colores()
    {
        int[] pixels = { Yellow, Gray, 0x00FF00, Gray };
        Assert.Equal(0.25, ColorMatch.Fraction(pixels, 4, new[] { Yellow }, 5));
        Assert.Equal(0.5, ColorMatch.Fraction(pixels, 4, new[] { Yellow, 0x00FF00 }, 5));
        Assert.Equal(0, ColorMatch.Fraction(pixels, 4, new int[0], 5));
    }

    [Fact]
    public void En_zonas_enormes_la_muestra_sigue_siendo_fiel()
    {
        const int w = 1920, h = 1080;
        var pixels = new int[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = i % w < w / 4 ? Yellow : Gray;
        Assert.InRange(ColorMatch.Fraction(pixels, pixels.Length, new[] { Yellow }, 15), 0.24, 0.26);
    }
}

public class ClickPacerTests
{
    private const int Every = 5;

    /// <summary>Simula lecturas cada 5 ms de dos zonas. Devuelve cuándo hizo clic y en cuál (1 o 2).</summary>
    private static List<(int Time, int Zone)> Run(ClickPacer pacer, int until, Func<int, bool> zone1,
        Func<int, bool>? zone2 = null, Func<int, bool>? allowed = null)
    {
        var priority = new ZonePriority(2);
        var clicks = new List<(int, int)>();
        for (int t = 0; t <= until; t += Every)
        {
            int zone = priority.Observe(new[] { zone1(t), zone2 != null && zone2(t) });
            if (pacer.Step(t, zone, allowed == null || allowed(t))) clicks.Add((t, zone + 1));
        }
        return clicks;
    }

    private static IEnumerable<int> Times(List<(int Time, int Zone)> clicks) => clicks.Select(c => c.Time);

    // ----- Una sola zona -----

    [Fact]
    public void Respeta_el_intervalo()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 100 }, 1000, _ => true);
        Assert.Equal(new[] { 5, 105, 205, 305, 405, 505, 605, 705, 805, 905 }, Times(clicks));
    }

    [Fact]
    public void Sin_color_no_hace_nada() => Assert.Empty(Run(new ClickPacer(), 1000, _ => false));

    [Fact]
    public void Un_parpadeo_de_una_lectura_no_dispara() =>
        Assert.Empty(Run(new ClickPacer(), 1000, t => t % 50 == 0));

    [Fact]
    public void Se_para_en_cuanto_cambia_el_color_y_vuelve_cuando_regresa()
    {
        var clicks = Times(Run(new ClickPacer { IntervalMs = 50 }, 1000, t => t < 300 || t >= 700)).ToList();
        Assert.DoesNotContain(clicks, t => t >= 300 && t < 700);
        Assert.Contains(clicks, t => t < 300);
        Assert.Equal(705, clicks.First(t => t >= 700));
    }

    [Fact]
    public void Con_permiso_solo_hace_clic_mientras_se_mantiene_la_tecla()
    {
        var clicks = Times(Run(new ClickPacer { IntervalMs = 50 }, 1000, t => t < 600, null, t => t >= 200 && t < 800)).ToList();
        Assert.Equal(200, clicks.First());
        Assert.All(clicks, t => Assert.InRange(t, 200, 599));
    }

    [Fact]
    public void Espera_antes_del_primer_clic()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 100, InitialDelayMs = 300 }, 1000, _ => true);
        Assert.Equal(new[] { 305, 405 }, Times(clicks).Take(2));
    }

    [Fact]
    public void Respeta_el_limite_de_clics()
    {
        var pacer = new ClickPacer { IntervalMs = 10, MaxClicks = 7 };
        Assert.Equal(7, Run(pacer, 5000, t => t < 40, _ => true).Count);
        Assert.True(pacer.LimitReached);
    }

    [Fact]
    public void Tras_un_bloqueo_no_recupera_clics_en_rafaga()
    {
        var pacer = new ClickPacer { IntervalMs = 100 };
        Assert.True(pacer.Step(5, 0, true));
        Assert.True(pacer.Step(2000, 0, true));
        Assert.False(pacer.Step(2010, 0, true));
        Assert.False(pacer.Step(2049, 0, true));
    }

    [Fact]
    public void Una_pausa_no_adelanta_el_siguiente_clic()
    {
        var pacer = new ClickPacer { IntervalMs = 1000, InitialDelayMs = 200 };
        pacer.Step(0, 0, true);
        Assert.True(pacer.Step(200, 0, true));
        Assert.False(pacer.Step(400, 0, true, paused: true));
        Assert.False(pacer.Step(800, 0, true));
        Assert.True(pacer.Step(1200, 0, true));
        Assert.False(pacer.Step(4000, 0, true, paused: true));
        Assert.True(pacer.Step(5000, 0, true));
        Assert.False(pacer.Step(5900, 0, true));
    }

    // ----- Prioridad entre dos zonas -----

    [Fact]
    public void Con_las_dos_zonas_en_color_solo_pulsa_la_1()
    {
        var clicks = Run(new ClickPacer(), 1000, _ => true, _ => true);
        Assert.Equal(10, clicks.Count);
        Assert.All(clicks, c => Assert.Equal(1, c.Zone));
    }

    [Fact]
    public void Si_solo_la_2_tiene_color_pulsa_la_2()
    {
        var clicks = Run(new ClickPacer(), 1000, _ => false, _ => true);
        Assert.Equal(10, clicks.Count);
        Assert.All(clicks, c => Assert.Equal(2, c.Zone));
    }

    [Fact]
    public void Termina_la_1_sigue_con_la_2_y_vuelve_a_la_1_en_cuanto_recupera_el_color()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 50 }, 1500, t => t < 500 || t >= 1000, _ => true);
        Assert.All(clicks, c => Assert.Equal(c.Time >= 500 && c.Time < 1000 ? 2 : 1, c.Zone));
        Assert.Equal(505, clicks.First(c => c.Zone == 2).Time);
        Assert.Equal(1005, clicks.First(c => c.Time >= 1000).Time);
    }

    [Fact]
    public void Un_parpadeo_de_la_1_no_cuela_un_clic_en_la_2()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 10 }, 2000, t => t % 100 != 0, _ => true);
        Assert.NotEmpty(clicks);
        Assert.All(clicks, c => Assert.Equal(1, c.Zone));
    }

    [Fact]
    public void Nunca_pulsa_la_2_mientras_la_1_tiene_color_ni_pulsa_una_zona_sin_color()
    {
        var random = new Random(1234);
        bool[] one = new bool[20001], two = new bool[20001];
        for (int t = 1; t < one.Length; t++)
        {
            one[t] = random.Next(40) == 0 ? !one[t - 1] : one[t - 1];
            two[t] = random.Next(40) == 0 ? !two[t - 1] : two[t - 1];
        }
        var clicks = Run(new ClickPacer { IntervalMs = 10 }, 20000, t => one[t], t => two[t]);
        Assert.Contains(clicks, c => c.Zone == 1);
        Assert.Contains(clicks, c => c.Zone == 2);
        Assert.All(clicks, c => Assert.True(c.Zone == 1 ? one[c.Time] : two[c.Time] && !one[c.Time]));
    }
}

public class HandActivityTests
{
    private static readonly Point Rest = new Point(500, 500), Target = new Point(80, 230);

    [Fact]
    public void Cuenta_el_tiempo_desde_el_ultimo_movimiento()
    {
        var hand = new HandActivity(Rest, 0);
        for (int t = 20; t <= 1000; t += 20) hand.Observe(new Point(500 + t, 500), false, t);
        Assert.Equal(0, hand.StillMs(1000));
        hand.Observe(new Point(1500, 500), false, 1400);
        Assert.Equal(400, hand.StillMs(1400));
    }

    [Fact]
    public void Un_boton_pulsado_cuenta_aunque_no_se_mueva()
    {
        var hand = new HandActivity(Rest, 0);
        hand.Observe(Rest, true, 3000);
        hand.Observe(Rest, false, 3400);
        Assert.Equal(400, hand.StillMs(3400));
    }

    [Fact]
    public void El_temblor_de_un_pixel_no_cuenta_pero_un_movimiento_lento_si()
    {
        var hand = new HandActivity(Rest, 0);
        for (int t = 20; t <= 1000; t += 20) hand.Observe(new Point(500 + t / 20 % 2, 500), false, t);
        Assert.Equal(1000, hand.StillMs(1000));
        for (int t = 1020; t <= 2000; t += 20) hand.Observe(new Point(500 + (t - 1000) / 20, 500), false, t);
        Assert.InRange(hand.StillMs(2000), 0, 60);
    }

    [Fact]
    public void Los_movimientos_del_programa_no_cuentan()
    {
        var hand = new HandActivity(Rest, 0);
        hand.AfterClick(Target, Target, false, 1000);
        hand.Observe(Target, false, 1020);
        Assert.Equal(1020, hand.StillMs(1020));
        hand.AfterClick(Target, Target, true, 2000);
        Assert.Equal(0, hand.StillMs(2000));
    }

    [Fact]
    public void Si_el_cursor_tarda_en_volver_del_clic_no_se_confunde_con_la_mano()
    {
        var hand = new HandActivity(Rest, 0);
        hand.AfterClick(Target, Rest, false, 1000);
        hand.Observe(Target, false, 1020);
        Assert.Equal(Rest, hand.Position(Target));
        hand.Observe(Rest, false, 1100);
        Assert.Equal(1100, hand.StillMs(1100));

        // Si el usuario se ha movido, puede ir también al punto de clic: ya es cosa suya.
        hand.Observe(new Point(300, 400), false, 1380);
        hand.Observe(Target, false, 1400);
        Assert.Equal(0, hand.StillMs(1400));
        Assert.Equal(Target, hand.Position(Target));
    }

    [Fact]
    public void Un_salto_grande_durante_el_clic_no_es_de_la_mano()
    {
        Assert.Equal(new Size(30, -20), CursorReturn.HandMove(Target, new Point(110, 210)));
        Assert.Equal(Size.Empty, CursorReturn.HandMove(Target, new Point(960, 540)));
        Assert.Equal(Size.Empty, CursorReturn.HandMove(Target, Target));
    }
}

public class UpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
    private string Exe => Path.Combine(_dir, "Click.exe");

    public void Dispose() => Directory.Delete(_dir, true);

    // SHA-256 de "abc".
    private const string Hash = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    [Fact]
    public void Lee_la_version_y_comprueba_la_huella()
    {
        UpdateInfo info = UpdateInfo.Parse("1.10.0\r\n" + Hash.ToUpper() + "\r\n")!;
        Assert.True(info.IsNewerThan(new Version(1, 9, 9, 0)));
        Assert.False(info.IsNewerThan(new Version(1, 10, 0, 0)));
        Assert.False(info.IsNewerThan(new Version(2, 0)));
        Assert.True(info.Matches(new byte[] { 97, 98, 99 }));
        Assert.False(info.Matches(new byte[] { 97, 98 }));
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>404</html>")]
    [InlineData("1.3.0")]
    [InlineData("1.3.0\nabc")]
    public void Rechaza_un_archivo_de_version_raro(string text) => Assert.Null(UpdateInfo.Parse(text));

    [Fact]
    public void Cambia_el_exe_y_guarda_el_anterior()
    {
        File.WriteAllText(Exe, "viejo");
        File.WriteAllText(ExeSwap.OldPath(Exe), "resto de otra vez");
        ExeSwap.Install(Exe, new byte[] { 97, 98, 99 });
        Assert.Equal("abc", File.ReadAllText(Exe));
        Assert.Equal("viejo", File.ReadAllText(ExeSwap.OldPath(Exe)));
        ExeSwap.Undo(Exe);
        Assert.Equal("viejo", File.ReadAllText(Exe));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Si_no_puede_cambiarlo_el_exe_sigue_igual()
    {
        File.WriteAllText(Exe, "viejo");
        Directory.CreateDirectory(ExeSwap.OldPath(Exe)); // impide apartar el actual
        Assert.ThrowsAny<Exception>(() => ExeSwap.Install(Exe, new byte[] { 97 }));
        Assert.Equal("viejo", File.ReadAllText(Exe));
        Assert.Single(Directory.GetFiles(_dir));
    }
}

public class PanicCornerTests
{
    private static readonly Rectangle Desktop = new Rectangle(0, 0, 1920, 1080);
    private static readonly Point Target = new Point(800, 600);

    private static PanicCorner Create() => new PanicCorner(Desktop, new[] { Point.Empty }, Target);

    [Fact]
    public void Para_si_el_cursor_llega_a_la_esquina() => Assert.True(Create().Observe(new Point(0, 1), 0));

    [Fact]
    public void Para_si_la_mano_empuja_hacia_la_esquina_aunque_el_cursor_se_recoloque()
    {
        var corner = Create();
        int pushes = 0;
        do
        {
            corner.MovedByProgram(Target);
            pushes++;
        } while (!corner.Observe(new Point(Target.X - 60, Target.Y - 60), pushes * 100) && pushes < 100);
        Assert.Equal(14, pushes);
    }

    [Fact]
    public void El_gesto_cuenta_desde_donde_se_ve_el_cursor_no_desde_donde_se_inicio()
    {
        var corner = new PanicCorner(Desktop, new[] { Point.Empty }, new Point(1900, 1000));
        var near = new Point(100, 100);
        corner.MovedByProgram(near);
        Assert.False(corner.Observe(new Point(40, 40), 5000));
        corner.MovedByProgram(near);
        Assert.True(corner.Observe(new Point(40, 40), 5100));
    }

    [Fact]
    public void Los_movimientos_del_programa_y_los_de_ida_y_vuelta_no_paran()
    {
        var corner = Create();
        for (int i = 0; i < 1000; i++)
        {
            corner.MovedByProgram(Target);
            int d = i % 2 == 0 ? 50 : -50;
            Assert.False(corner.Observe(new Point(Target.X + d, Target.Y + d), i * 100));
        }
    }
}

public class SettingsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "perfiles.xml");

    public void Dispose()
    {
        string dir = Path.GetDirectoryName(_path)!;
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    [Fact]
    public void Sin_archivo_empieza_con_un_perfil() => Assert.Single(AppSettings.Load(_path).Profiles);

    [Fact]
    public void Guarda_y_recupera_varios_perfiles()
    {
        var settings = AppSettings.Load(_path);
        for (int i = 0; i < 12; i++)
            settings.Current.Zones.Add(new ZoneArea { X = -1200 + i, Width = 5, Height = 5, Tolerance = i, Colors = { ColorMatch.ToHex(i) } });
        settings.Current.Zones[1].Window = new WindowRef { Process = "juego", Title = "Ñandú & <co>" };
        settings.Profiles.Add(settings.Current.Copy("Otro"));
        settings.Profiles[1].Zones[0].Colors.Add("#00FF00");
        settings.CurrentProfile = "Otro";
        settings.Save(_path);
        settings.Save(_path);

        var loaded = AppSettings.Load(_path);
        Assert.Equal(2, loaded.Profiles.Count);
        Assert.Equal("Otro", loaded.Current.Name);
        Assert.Equal(new[] { "#000000" }, loaded.Profiles[0].Zones[0].Colors);
        Assert.Equal(new[] { "#000000", "#00FF00" }, loaded.Current.Zones[0].Colors);
        Assert.Equal(12, loaded.Current.Zones.Count);
        Assert.Equal((-1189, 11, "#00000B"), (loaded.Current.Zones[11].X, loaded.Current.Zones[11].Tolerance, loaded.Current.Zones[11].Colors[0]));
        Assert.Equal("Ñandú & <co>", loaded.Current.Zones[1].Window!.Title);
    }

    [Fact]
    public void Un_archivo_danado_no_impide_arrancar_y_se_conserva()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, "esto no es xml");
        Assert.Single(AppSettings.Load(_path).Profiles);
        Assert.True(File.Exists(_path + ".dañado"));
    }

    [Fact]
    public void Un_perfil_de_la_version_1_0_pasa_a_ser_la_zona_1()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, @"<?xml version=""1.0""?><AppSettings><Profiles><Profile><Name>Viejo</Name>
            <ZoneX>50</ZoneX><ZoneY>115</ZoneY><ZoneWidth>108</ZoneWidth><ZoneHeight>40</ZoneHeight>
            <Window><Process>diana</Process><ClassName>W</ClassName><Title>Diana</Title><X>20</X><Y>60</Y></Window>
            <FollowWindow>true</FollowWindow><Colors><string>#FFD700</string></Colors>
            <Target>FixedPoint</Target><HasPoint>true</HasPoint><PointX>140</PointX><PointY>240</PointY>
            </Profile></Profiles><CurrentProfile>Viejo</CurrentProfile></AppSettings>");

        AppSettings.Load(_path).Save(_path);
        Assert.DoesNotContain("<ZoneX>", File.ReadAllText(_path));

        Profile p = AppSettings.Load(_path).Current;
        ZoneArea z = Assert.Single(p.Zones);
        Assert.Equal((50, 115, 108, 40), (z.X, z.Y, z.Width, z.Height));
        Assert.Equal((true, 140, 240), (z.HasPoint, z.PointX, z.PointY));
        Assert.Equal("Diana", z.Window!.Title);
        Assert.True(p.FollowWindow);
        Assert.Equal(new[] { "#FFD700" }, z.Colors);
        Assert.True(p.ReturnMouse);
        Assert.Equal((500, 4000), (p.StillMs, p.KeyboardStillMs));
    }

    [Fact]
    public void Corrige_valores_imposibles()
    {
        var p = new Profile { IntervalMs = 0, Zones = { new ZoneArea { Tolerance = 900, MinPercent = 0, Colors = { "azul", "#FFD700" } } } };
        p.Normalize();
        ZoneArea z = p.Zones[0];
        Assert.Equal((10, 100, 1), (p.IntervalMs, z.Tolerance, z.MinPercent));
        Assert.Equal(new[] { "#FFD700" }, z.Colors);
    }

    [Fact]
    public void Las_dos_zonas_de_la_version_1_4_conservan_orden_punto_y_colores()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, @"<?xml version=""1.0""?><AppSettings><Profiles><Profile><Name>A</Name>
            <Zone1><X>40</X><Y>128</Y><Width>91</Width><Height>35</Height><HasPoint>true</HasPoint><PointX>80</PointX><PointY>230</PointY></Zone1>
            <Zone2><X>170</X><Y>128</Y><Width>91</Width><Height>35</Height><HasPoint>false</HasPoint></Zone2>
            <Colors><string>#FFD700</string><string>#FFAA00</string></Colors><Tolerance>22</Tolerance><MinPercent>40</MinPercent>
            </Profile><Profile><Name>B</Name><Zone1><Width>0</Width></Zone1><Zone2><Width>0</Width></Zone2>
            <Colors><string>#123456</string></Colors></Profile></Profiles><CurrentProfile>A</CurrentProfile></AppSettings>");

        AppSettings.Load(_path).Save(_path);
        string saved = File.ReadAllText(_path);
        Assert.DoesNotContain("<Zone1", saved);
        Assert.DoesNotContain("<Tolerance>-1", saved);

        AppSettings settings = AppSettings.Load(_path);
        Assert.Equal(new[] { 40, 170 }, settings.Current.Zones.Select(z => z.X));
        Assert.Equal((true, 80, 230), (settings.Current.Zones[0].HasPoint, settings.Current.Zones[0].PointX, settings.Current.Zones[0].PointY));
        Assert.All(settings.Current.Zones, z =>
        {
            Assert.Equal(new[] { "#FFD700", "#FFAA00" }, z.Colors);
            Assert.Equal((22, 40), (z.Tolerance, z.MinPercent));
        });
        // Había colores, pero ninguna zona: no se pierden.
        Assert.Equal(new[] { "#123456" }, Assert.Single(settings.Profiles[1].Zones).Colors);
    }
}

public class ClickTimingTests
{
    [Theory]
    [InlineData(100, false, 25)]
    [InlineData(1000, false, 40)]
    [InlineData(10, false, 2)]
    [InlineData(100, true, 16)]
    public void Las_fases_del_clic_caben_en_el_intervalo(int interval, bool twice, int expected)
    {
        int phase = ClickTiming.PhaseMs(interval, twice);
        Assert.Equal(expected, phase);
        Assert.True(phase * (twice ? 5 : 3) < interval);
    }
}

public class ManyZonesTests
{
    [Fact]
    public void Con_muchas_zonas_manda_la_primera_que_tenga_su_color()
    {
        var priority = new ZonePriority(20);
        int Look(params int[] with)
        {
            var present = new bool[20];
            foreach (int i in with) present[i] = true;
            priority.Observe(present);
            return priority.Observe(present);
        }
        Assert.Equal(7, Look(7, 13, 19));
        Assert.Equal(19, Look(19));
        Assert.Equal(0, Look(0, 19));
        Assert.Equal(ZonePriority.None, Look());
    }

    [Fact]
    public void Lee_de_una_vez_las_zonas_cercanas_y_aparte_las_lejanas()
    {
        var near = new[] { new Rectangle(100, 100, 40, 40), new Rectangle(500, 300, 40, 40) };
        Assert.Equal(new Rectangle(100, 100, 440, 240), ReadPlan.Together(near));
        var far = new[] { new Rectangle(0, 0, 40, 40), new Rectangle(1800, 1000, 40, 40) };
        Assert.Equal(Rectangle.Empty, ReadPlan.Together(far));
        Assert.Equal(new Rectangle(0, 0, 1840, 1040), ReadPlan.Together(Enumerable.Repeat(far, 5).SelectMany(r => r).ToArray()));
        Assert.Equal(Rectangle.Empty, ReadPlan.Together(new[] { new Rectangle(0, 0, 9, 9) }));
    }
}

public class MoveZoneTests
{
    [Theory]
    [InlineData(120, 110, 150, 90)] // dentro: el punto acompaña a la zona
    [InlineData(300, 400, 300, 400)] // fuera: es otro botón y se queda
    [InlineData(140, 110, 140, 110)] // justo en el borde derecho ya es fuera
    public void El_punto_acompana_a_la_zona_solo_si_esta_dentro(int x, int y, int expectedX, int expectedY)
    {
        var start = new ZoneArea { X = 100, Y = 100, Width = 40, Height = 20, HasPoint = true, PointX = x, PointY = y };
        ZoneArea zone = start.Copy();
        zone.MoveFrom(start, 5, 5);
        zone.MoveFrom(start, 30, -20); // cuenta desde el principio: no se acumula
        Assert.Equal((130, 80, 40, 20), (zone.X, zone.Y, zone.Width, zone.Height));
        Assert.Equal((expectedX, expectedY), (zone.PointX, zone.PointY));
    }

    [Fact]
    public void La_tecla_de_permiso_no_puede_mover_zonas_a_la_vez()
    {
        var settings = new AppSettings();
        var p = new Profile { HoldKey = DefaultKeys.Ctrl };
        Assert.Equal(DefaultKeys.Ctrl, settings.MoveKeyFor(p));
        p.Mode = ClickMode.HoldKey;
        Assert.Equal(0, settings.MoveKeyFor(p));
    }

    [Fact]
    public void Una_ventana_es_la_misma_aunque_se_guardara_en_otro_sitio()
    {
        var a = new WindowRef { Process = "juego", ClassName = "C", Title = "T", X = 1, Y = 2 };
        Assert.True(a.SameWindow(new WindowRef { Process = "juego", ClassName = "C", Title = "T", X = 50, Y = 60 }));
        Assert.False(a.SameWindow(new WindowRef { Process = "juego", ClassName = "C", Title = "Otra", X = 1, Y = 2 }));
        Assert.False(a.SameWindow(null));
    }
}

public class OffZoneTests
{
    [Fact]
    public void Una_zona_desactivada_conserva_todo_y_sigue_asi_al_volver_a_abrir()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
        try
        {
            var settings = new AppSettings();
            var zone = new ZoneArea { X = 5, Y = 6, Width = 7, Height = 8, HasPoint = true, PointX = 9, PointY = 10, Off = true };
            zone.Colors.Add("#FF0000");
            settings.Profiles.Add(new Profile { Zones = { zone, new ZoneArea { Width = 1, Height = 1 } } });
            settings.Save(path);
            Profile loaded = AppSettings.Load(path).Current;
            Assert.Equal(new[] { true, false }, loaded.Zones.Select(z => z.Off));
            Assert.Equal((5, 6, 7, 8, 9, 10), (loaded.Zones[0].X, loaded.Zones[0].Y, loaded.Zones[0].Width, loaded.Zones[0].Height, loaded.Zones[0].PointX, loaded.Zones[0].PointY));
            Assert.Equal(new[] { "#FF0000" }, loaded.Zones[0].Colors);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void La_tecla_de_desactivar_cede_ante_la_de_mover_y_la_de_permiso()
    {
        var settings = new AppSettings();
        var p = new Profile { HoldKey = DefaultKeys.Shift };
        Assert.Equal(DefaultKeys.Shift, settings.OffKeyFor(p));
        p.Mode = ClickMode.HoldKey;
        Assert.Equal(0, settings.OffKeyFor(p));
        p.Mode = ClickMode.Automatic;
        settings.MoveKey = DefaultKeys.Shift;
        Assert.Equal(0, settings.OffKeyFor(p));
        Assert.Equal(DefaultKeys.Shift, settings.MoveKeyFor(p));
    }
}

public class WindowReturnTests
{
    private static readonly IntPtr Chat = new IntPtr(1), Game = new IntPtr(2), Popup = new IntPtr(3);

    /// <summary>El usuario está en Chat y se hacen tres clics en Game, a los 0, 100 y 200 ms.</summary>
    private static WindowReturn AfterThreeClicks()
    {
        var w = new WindowReturn();
        for (int i = 0; i < 3; i++)
        {
            w.BeforeClick(i == 0 ? Chat : Game, Game);
            w.AfterClick(i * 100);
            Assert.False(w.IsDue(true, false, Game, i * 100 + 50)); // nunca entre clic y clic
        }
        return w;
    }

    [Fact]
    public void Devuelve_la_ventana_un_momento_despues_del_ultimo_clic()
    {
        WindowReturn w = AfterThreeClicks();
        Assert.False(w.IsDue(false, false, Game, 499));
        Assert.True(w.IsDue(false, false, Game, 500));
        Assert.Equal(Chat, w.Home);
        Assert.False(w.IsDue(false, false, Chat, 520)); // ya está delante
        Assert.Equal(IntPtr.Zero, w.Home);
        Assert.False(w.IsDue(false, false, Game, 5000)); // después, no se mete en nada
    }

    [Fact]
    public void Si_el_usuario_escribe_no_espera() => Assert.True(AfterThreeClicks().IsDue(false, true, Game, 210));

    [Fact]
    public void Si_el_usuario_elige_otra_ventana_se_respeta()
    {
        WindowReturn w = AfterThreeClicks();
        w.Forget();
        Assert.False(w.IsDue(false, false, Game, 900));
    }

    [Fact]
    public void Si_ya_estaba_en_la_ventana_del_clic_no_hace_nada()
    {
        var w = new WindowReturn();
        w.BeforeClick(Game, Game);
        w.AfterClick(0);
        Assert.False(w.IsDue(false, false, Popup, 400)); // lo que haya abierto el clic se queda delante
    }

    [Fact]
    public void Si_windows_no_deja_no_insiste_para_siempre()
    {
        WindowReturn w = AfterThreeClicks();
        Assert.True(w.IsDue(false, false, Game, 500));
        Assert.True(w.IsDue(false, false, Game, 1000));
        Assert.False(w.IsDue(false, false, Game, 1100));
        Assert.Equal(IntPtr.Zero, w.Home);
    }

    [Fact]
    public void Si_vuelve_el_color_antes_de_devolverla_recuerda_la_primera()
    {
        WindowReturn w = AfterThreeClicks();
        Assert.False(w.IsDue(false, false, Game, 300));
        w.BeforeClick(Game, Game);
        w.AfterClick(400);
        Assert.False(w.IsDue(false, false, Game, 600));
        Assert.True(w.IsDue(false, false, Game, 700));
        Assert.Equal(Chat, w.Home);
    }
}

public class ChosenWindowTests
{
    private static WindowRef Game(string title = "Juego") => new WindowRef { Process = "juego", ClassName = "Unity", Title = title };

    [Fact]
    public void Choosing_a_window_takes_the_mouse_out_of_the_profile()
    {
        var profile = new Profile { Target = ClickTarget.Cursor };
        profile.WorkIn(Game());
        Assert.True(profile.FollowWindow);
        Assert.Equal(ClickTarget.ZoneCenter, profile.Target);

        profile.WorkIn(null);
        Assert.Null(profile.Background);
    }

    [Fact]
    public void A_copy_of_the_profile_keeps_its_own_window()
    {
        var profile = new Profile();
        profile.WorkIn(Game());
        Profile copy = profile.Copy("otro");
        copy.Background!.Title = "cambiado";
        Assert.Equal("Juego", profile.Background!.Title);
    }

    [Fact]
    public void A_new_title_is_still_the_same_program()
    {
        Assert.True(Game("Nivel 1").SameProgram(Game("Nivel 2")));
        Assert.False(Game("Nivel 1").SameWindow(Game("Nivel 2")));
        Assert.False(Game().SameProgram(null));
    }

    [Fact]
    public void Two_windows_with_the_same_title_are_told_apart()
    {
        WindowRef first = Game(), second = Game();
        first.Handle = new IntPtr(1);
        second.Handle = new IntPtr(2);
        Assert.False(first.SameWindow(second));
        Assert.True(first.SameWindow(first.Copy()));
    }

    [Fact]
    public void The_chosen_window_is_saved()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "perfiles.xml");
        var settings = new AppSettings { Profiles = { new Profile() } };
        WindowRef game = Game();
        game.Handle = new IntPtr(5);
        settings.Profiles[0].WorkIn(game);
        settings.Save(path);
        WindowRef? loaded = AppSettings.Load(path).Current.Background;
        Directory.Delete(Path.GetDirectoryName(path)!, true);
        Assert.True(game.SameProgram(loaded));
        Assert.Equal(IntPtr.Zero, loaded!.Handle);
    }

    [Fact]
    public void Points_are_scaled_for_programs_that_windows_enlarges()
    {
        var map = new WindowMap(new Rectangle(150, 300, 1500, 900), new Rectangle(100, 200, 1000, 600));
        Assert.Equal(new Point(100, 200), map.ToOwn(new Point(150, 300)));
        Assert.Equal(new Point(600, 500), map.ToOwn(new Point(900, 750)));
        Assert.Equal(new Point(1099, 799), map.ToOwn(new Point(1649, 1199)));
        Assert.False(map.SameSize);
    }

    [Fact]
    public void In_the_background_the_window_only_comes_back_if_the_clicked_program_took_it()
    {
        var window = new WindowReturn();
        window.BeforeClick(new IntPtr(1), new IntPtr(2));
        window.AfterClick(1000);
        Assert.False(window.IsDueInBackground(false, 1010));
        Assert.True(window.IsDueInBackground(true, 1050));
        Assert.False(window.IsDueInBackground(true, 1050 + WindowReturn.GiveUpMs));
        Assert.Equal(IntPtr.Zero, window.Home);

        window.BeforeClick(new IntPtr(1), new IntPtr(2));
        window.AfterClick(3000);
        Assert.False(window.IsDueInBackground(false, 3000 + WindowReturn.QuietMs));
        Assert.False(window.IsDueInBackground(true, 3000 + WindowReturn.QuietMs + 10)); // ya no es cosa del clic
    }
}
