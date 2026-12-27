using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClickPorColor.Core;

namespace ClickPorColor
{
    /// <summary>Fallo con un mensaje que se puede enseñar tal cual.</summary>
    internal sealed class UpdateException : Exception
    {
        public UpdateException(string message, Exception? inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Busca en GitHub una versión más nueva y la instala. Lee version.txt y Click.exe
    /// de la rama principal del repositorio, que tiene que ser público.
    /// </summary>
    internal sealed class Updater
    {
        /// <summary>Con este argumento, la copia nueva espera a que se cierre la vieja.</summary>
        public const string UpdatedArgument = "--actualizado";

        private static readonly Assembly Self = typeof(Updater).Assembly;

        // La dirección se fija al compilar (UpdateUrl en Click.csproj).
        private static readonly string Url = Self.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "UpdateUrl").Value!;

        private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

        public static Version Current => UpdateInfo.Short(Self.GetName().Version!);

        public Updater()
        {
            // GitHub exige un nombre de programa; no se envía nada del usuario.
            _http.DefaultRequestHeaders.Add("User-Agent", "Click-por-color");
            _http.DefaultRequestHeaders.Add("Accept", "application/vnd.github.raw+json");
        }

        /// <summary>La versión nueva, o null si ya se tiene la última.</summary>
        public async Task<UpdateInfo?> CheckAsync()
        {
            byte[] text = await DownloadAsync("version.txt").ConfigureAwait(false);
            UpdateInfo info = UpdateInfo.Parse(System.Text.Encoding.UTF8.GetString(text))
                ?? throw new UpdateException("GitHub ha respondido algo que no se entiende. Prueba más tarde.");
            return info.IsNewerThan(Current) ? info : null;
        }

        /// <summary>Descarga la última versión, la comprueba y la pone en el sitio de esta.</summary>
        public async Task InstallAsync()
        {
            // Se vuelve a mirar: puede haber salido otra desde que se encendió el botón.
            UpdateInfo info = await CheckAsync().ConfigureAwait(false) ?? throw new UpdateException("Ya tienes la última versión.");
            byte[] exe = await DownloadAsync("Click.exe").ConfigureAwait(false);
            if (!info.Matches(exe))
                throw new UpdateException("La descarga no ha llegado bien, así que no se ha instalado. Prueba otra vez en unos minutos.");
            try
            {
                ExeSwap.Install(Application.ExecutablePath, exe);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new UpdateException("Windows no deja cambiar el archivo en esta carpeta:\n" + Path.GetDirectoryName(Application.ExecutablePath) +
                    "\n\nMueve Click.exe a otra, como Documentos, y prueba otra vez.", e);
            }
        }

        /// <summary>Abre la versión recién instalada. Quien llama tiene que cerrar esta.</summary>
        public static void StartNewVersion()
        {
            string exe = Application.ExecutablePath;
            try
            {
                using (Process.Start(new ProcessStartInfo(exe, UpdatedArgument) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { }
            }
            catch (Exception e)
            {
                ExeSwap.Undo(exe);
                throw new UpdateException("La versión nueva no se ha podido abrir, así que se queda la que tenías.", e);
            }
        }

        /// <summary>Borra la copia de la versión anterior. Si aún está cerrándose, insiste un poco.</summary>
        public static async Task DeleteOldVersionAsync()
        {
            string old = ExeSwap.OldPath(Application.ExecutablePath);
            for (int i = 0; i < 20 && File.Exists(old); i++)
            {
                try
                {
                    File.Delete(old);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    await Task.Delay(500).ConfigureAwait(false);
                }
            }
        }

        private async Task<byte[]> DownloadAsync(string file)
        {
            try
            {
                using (HttpResponseMessage response = await _http.GetAsync(Url + file).ConfigureAwait(false))
                {
                    if (response.StatusCode == HttpStatusCode.NotFound)
                        throw new UpdateException("No se encuentran las actualizaciones en GitHub. Comprueba que el repositorio es público.");
                    if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                        throw new UpdateException("GitHub ha recibido demasiadas consultas desde tu conexión. Prueba dentro de una hora.");
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException)
            {
                throw new UpdateException("No se ha podido conectar con GitHub. Comprueba tu conexión a internet.", e);
            }
        }
    }
}
