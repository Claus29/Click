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
    /// <summary>Simula lecturas cada 5 ms y devuelve los momentos en que hizo clic.</summary>
    private static List<int> Run(ClickPacer pacer, int until, Func<int, bool> color, Func<int, bool>? allowed = null)
    {
        var clicks = new List<int>();
        for (int t = 0; t <= until; t += 5)
            if (pacer.Step(t, color(t), allowed == null || allowed(t))) clicks.Add(t);
        return clicks;
    }

    [Fact]
    public void Respeta_el_intervalo()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 100 }, 1000, _ => true);
        Assert.Equal(new[] { 5, 105, 205, 305, 405, 505, 605, 705, 805, 905 }, clicks);
    }

    [Fact]
    public void Sin_color_no_hace_nada() => Assert.Empty(Run(new ClickPacer(), 1000, _ => false));

    [Fact]
    public void Un_parpadeo_de_una_lectura_no_dispara() =>
        Assert.Empty(Run(new ClickPacer(), 1000, t => t % 50 == 0));

    [Fact]
    public void Se_para_en_cuanto_cambia_el_color_y_vuelve_cuando_regresa()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 50 }, 1000, t => t < 300 || t >= 700);
        Assert.DoesNotContain(clicks, t => t >= 300 && t < 700);
        Assert.Contains(clicks, t => t < 300);
        Assert.Equal(705, clicks.First(t => t >= 700));
    }

    [Fact]
    public void Con_permiso_solo_hace_clic_mientras_se_mantiene_la_tecla()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 50 }, 1000, t => t < 600, t => t >= 200 && t < 800);
        Assert.Equal(200, clicks.First());
        Assert.All(clicks, t => Assert.InRange(t, 200, 599));
    }

    [Fact]
    public void Espera_antes_del_primer_clic()
    {
        var clicks = Run(new ClickPacer { IntervalMs = 100, InitialDelayMs = 300 }, 1000, _ => true);
        Assert.Equal(305, clicks.First());
        Assert.Equal(405, clicks[1]);
    }

    [Fact]
    public void Respeta_el_limite_de_clics()
    {
        var pacer = new ClickPacer { IntervalMs = 10, MaxClicks = 7 };
        Assert.Equal(7, Run(pacer, 5000, _ => true).Count);
        Assert.True(pacer.LimitReached);
    }

    [Fact]
    public void Tras_un_bloqueo_no_recupera_clics_en_rafaga()
    {
        var pacer = new ClickPacer { IntervalMs = 100 };
        pacer.Step(0, true, true);
        Assert.True(pacer.Step(5, true, true));
        Assert.True(pacer.Step(2000, true, true));
        Assert.False(pacer.Step(2010, true, true));
        Assert.False(pacer.Step(2049, true, true));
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
        settings.Current.Colors.Add("#FFD700");
        settings.Current.ZoneX = -1200;
        settings.Current.Window = new WindowRef { Process = "juego", Title = "Ñandú & <co>" };
        settings.Profiles.Add(settings.Current.Copy("Otro"));
        settings.Profiles[1].Colors.Add("#00FF00");
        settings.CurrentProfile = "Otro";
        settings.Save(_path);
        settings.Save(_path);

        var loaded = AppSettings.Load(_path);
        Assert.Equal(2, loaded.Profiles.Count);
        Assert.Equal("Otro", loaded.Current.Name);
        Assert.Equal(new[] { "#FFD700" }, loaded.Profiles[0].Colors);
        Assert.Equal(new[] { "#FFD700", "#00FF00" }, loaded.Profiles[1].Colors);
        Assert.Equal(-1200, loaded.Current.ZoneX);
        Assert.Equal("Ñandú & <co>", loaded.Current.Window!.Title);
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
    public void Corrige_valores_imposibles()
    {
        var p = new Profile { IntervalMs = 0, Tolerance = 900, MinPercent = 0, Colors = { "azul", "#FFD700" } };
        p.Normalize();
        Assert.Equal((10, 100, 1), (p.IntervalMs, p.Tolerance, p.MinPercent));
        Assert.Equal(new[] { "#FFD700" }, p.Colors);
    }
}
