using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Contenido de version.txt, que acompaña a Click.exe en el repositorio:
    /// la versión en la primera línea y la huella SHA-256 del .exe en la segunda.
    /// </summary>
    public sealed class UpdateInfo
    {
        public readonly Version Version;
        public readonly string Sha256;

        private UpdateInfo(Version version, string sha256)
        {
            Version = version;
            Sha256 = sha256;
        }

        public static UpdateInfo? Parse(string text)
        {
            string[] lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            if (lines.Length < 2 || !Version.TryParse(lines[0], out Version? version)) return null;
            string hash = lines[1].ToLowerInvariant();
            if (hash.Length != 64 || hash.Any(c => !Uri.IsHexDigit(c))) return null;
            return new UpdateInfo(Short(version!), hash);
        }

        public bool IsNewerThan(Version current) => Version > Short(current);

        public bool Matches(byte[] file)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant() == Sha256;
        }

        /// <summary>1.3 y 1.3.0.0 son la misma versión que 1.3.0.</summary>
        public static Version Short(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    /// <summary>Cambia el .exe por otro. Windows no deja borrar un programa abierto, pero sí cambiarle el nombre.</summary>
    public static class ExeSwap
    {
        public static string OldPath(string exe) => exe + ".anterior";
        private static string NewPath(string exe) => exe + ".nuevo";

        /// <summary>Pone el contenido nuevo en su sitio. Si algo falla, el .exe de antes sigue donde estaba.</summary>
        public static void Install(string exe, byte[] content)
        {
            string fresh = NewPath(exe), old = OldPath(exe);
            try
            {
                File.WriteAllBytes(fresh, content);
                File.Delete(old);
                File.Move(exe, old);
                try
                {
                    File.Move(fresh, exe);
                }
                catch
                {
                    File.Move(old, exe);
                    throw;
                }
            }
            finally
            {
                if (File.Exists(fresh)) File.Delete(fresh);
            }
        }

        /// <summary>Vuelve a la versión anterior.</summary>
        public static void Undo(string exe)
        {
            File.Delete(exe);
            File.Move(OldPath(exe), exe);
        }
    }
}
