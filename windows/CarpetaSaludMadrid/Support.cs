using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace CarpetaSaludMadrid;

internal sealed class AppException : Exception
{
    public AppException(string message) : base(message) { }
}

internal static class Logger
{
    private static readonly object _lock = new();
    public static bool DebugEnabled { get; set; } =
        string.Equals(Environment.GetEnvironmentVariable("CARPETA_SALUD_DEBUG"), "1", StringComparison.Ordinal);

    public static void Info(string msg) => Write("INFO", msg, ConsoleColor.Cyan);
    public static void Warn(string msg) => Write("WARN", msg, ConsoleColor.Yellow);
    public static void Error(string msg) => Write("ERROR", msg, ConsoleColor.Red);
    public static void Debug(string msg) { if (DebugEnabled) Write("DEBUG", msg, ConsoleColor.DarkGray); }

    private static void Write(string level, string msg, ConsoleColor color)
    {
        lock (_lock)
        {
            var prev = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{level}] {msg}");
            Console.ForegroundColor = prev;
        }
    }
}

internal static class BrowserUtil
{
    public static string Open(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new AppException($"URL no válida: {url}");

        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
            else
            {
                // Linux / others
                Process.Start("xdg-open", url);
            }
            Logger.Info($"Navegador abierto: {url}");
            return url;
        }
        catch (Exception ex)
        {
            throw new AppException($"No se pudo abrir el navegador para {url}: {ex.Message}");
        }
    }
}

internal sealed record CertValidation(bool IsValid, string Reason);

internal static class CertificateUtil
{
    public static List<X509Certificate2> ListPersonalCertificates()
    {
        var list = new List<X509Certificate2>();
        try
        {
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            foreach (var cert in store.Certificates)
            {
                list.Add(cert);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"No se pudo abrir el almacén de certificados del usuario: {ex.Message}");
        }
        return list.OrderByDescending(c => c.NotAfter).ToList();
    }

    public static void PrintCertificates(List<X509Certificate2> certs)
    {
        if (certs.Count == 0)
        {
            Console.WriteLine("No se encontraron certificados en el almacén personal del usuario.");
            return;
        }
        Console.WriteLine();
        Console.WriteLine("=== CERTIFICADOS DISPONIBLES (CurrentUser/My) ===");
        for (int i = 0; i < certs.Count; i++)
        {
            var c = certs[i];
            var status = c.NotAfter < DateTime.Now ? "CADUCADO" : (c.NotBefore > DateTime.Now ? "NO VÁLIDO AÚN" : "VÁLIDO");
            Console.WriteLine($"[{i + 1}] {status}");
            Console.WriteLine($"    Subject : {c.Subject}");
            Console.WriteLine($"    Issuer  : {c.Issuer}");
            Console.WriteLine($"    Thumb   : {c.Thumbprint}");
            Console.WriteLine($"    Desde   : {c.NotBefore:yyyy-MM-dd}");
            Console.WriteLine($"    Hasta   : {c.NotAfter:yyyy-MM-dd}");
            Console.WriteLine($"    Tiene clave privada: {(c.HasPrivateKey ? "Sí" : "No")}");
        }
    }

    public static X509Certificate2? FindCertificate(string? thumbprint, string? subjectContains)
    {
        var certs = ListPersonalCertificates();
        if (certs.Count == 0) return null;

        if (!string.IsNullOrWhiteSpace(thumbprint))
        {
            var normalized = NormalizeThumbprint(thumbprint!);
            var match = certs.FirstOrDefault(c => NormalizeThumbprint(c.Thumbprint) == normalized);
            if (match == null) throw new AppException($"No se encontró certificado con huella: {thumbprint}");
            return match;
        }

        if (!string.IsNullOrWhiteSpace(subjectContains))
        {
            var needle = subjectContains!.Trim();
            var matches = certs.Where(c => c.Subject.Contains(needle, StringComparison.OrdinalIgnoreCase)
                                        || c.Issuer.Contains(needle, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
                throw new AppException($"No se encontró certificado cuyo Subject/Issuer contenga: {needle}");
            if (matches.Count == 1) return matches[0];

            // prefer valid ones with private key
            var best = matches.FirstOrDefault(c => c.NotAfter >= DateTime.Now && c.HasPrivateKey)
                       ?? matches.FirstOrDefault(c => c.NotAfter >= DateTime.Now)
                       ?? matches[0];
            Logger.Warn($"Se encontraron {matches.Count} certificados coincidentes; se usa: {best.Subject} ({best.Thumbprint})");
            return best;
        }

        // No filter: pick first valid with private key
        return certs.FirstOrDefault(c => c.NotAfter >= DateTime.Now && c.NotBefore <= DateTime.Now && c.HasPrivateKey)
               ?? certs.FirstOrDefault(c => c.NotAfter >= DateTime.Now && c.NotBefore <= DateTime.Now)
               ?? certs.FirstOrDefault();
    }

    public static X509Certificate2 LoadFromPfx(string path, string? password)
    {
        try
        {
            // X509CertificateLoader is preferred in .NET 9+; fall back compatible
            return X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.DefaultKeySet);
        }
        catch (Exception ex)
        {
            throw new AppException($"No se pudo cargar el PFX '{path}': {ex.Message}");
        }
    }

    public static CertValidation Validate(X509Certificate2 cert)
    {
        if (cert.NotAfter < DateTime.Now)
            return new CertValidation(false, $"Certificado caducado el {cert.NotAfter:yyyy-MM-dd}.");
        if (cert.NotBefore > DateTime.Now)
            return new CertValidation(false, $"Certificado aún no válido (válido desde {cert.NotBefore:yyyy-MM-dd}).");
        if (!cert.HasPrivateKey)
            return new CertValidation(false, "El certificado no tiene clave privada asociada. Para autenticación se necesita clave privada.");
        return new CertValidation(true, "OK");
    }

    public static string ProbeUrl(string url, X509Certificate2 cert, TimeSpan timeout)
    {
        try
        {
            var handler = new HttpClientHandler();
            handler.ClientCertificates.Add(cert);
            // Do not override system validation; just make a best-effort probe.
            using var client = new HttpClient(handler) { Timeout = timeout };
            using var req = new HttpRequestMessage(HttpMethod.Head, url);
            var resp = client.Send(req);
            return $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}";
        }
        catch (Exception ex)
        {
            return $"No se pudo comprobar (puede ser normal si requiere sesión/navegador): {ex.Message}";
        }
    }

    private static string NormalizeThumbprint(string t) =>
        new string(t.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}
