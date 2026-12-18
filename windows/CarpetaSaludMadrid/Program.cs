using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CarpetaSaludMadrid;

internal static class Program
{
    private const string DefaultBaseUrl = "https://carpetasalud.comunidad.madrid";
    private const string ClavePermanenteUrl = "https://clave.gob.es/clave_Home/clave.html";
    private const string ClavePinUrl = "https://pinclave.clave.gob.es/";
    private const string DnieInfoUrl = "https://www.dnielectronico.es/PortalDNIe/";

    private static int Main(string[] args)
    {
        try
        {
            var options = AppOptions.Parse(args);
            if (options.ShowHelp)
            {
                Console.WriteLine(AppOptions.HelpText);
                return 0;
            }

            var config = AppConfig.Load(options.ConfigPath);
            options.ApplyOverrides(config);

            Logger.Info("Carpeta de Salud Madrid - Gestor de acceso");
            Logger.Info($"Método: {config.AuthMethod}");
            Logger.Info($"URL destino: {config.TargetUrl}");
            Logger.Info($"Modo: {(options.DryRun ? "simulación (dry-run)" : "ejecución")}");

            ValidateConfig(config);

            var handler = AuthHandlerFactory.Create(config.AuthMethod);
            var result = handler.Execute(config, options);

            PrintResult(result);
            return result.Success ? 0 : 2;
        }
        catch (AppException ex)
        {
            Logger.Error(ex.Message);
            return 1;
        }
        catch (Exception ex)
        {
            Logger.Error("Error inesperado: " + ex.Message);
            Logger.Debug(ex.ToString());
            return 99;
        }
    }

    private static void ValidateConfig(AppConfig config)
    {
        if (!Uri.TryCreate(config.TargetUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new AppException($"URL destino no válida: {config.TargetUrl}");
        }

        if (config.AuthMethod == AuthMethod.Certificate)
        {
            if (string.IsNullOrWhiteSpace(config.CertificateThumbprint) &&
                string.IsNullOrWhiteSpace(config.CertificateSubjectContains) &&
                string.IsNullOrWhiteSpace(config.PfxPath))
            {
                Logger.Warn("No se especificó certificado concreto. Se mostrará un selector o se usará el almacén del sistema.");
            }

            if (!string.IsNullOrWhiteSpace(config.PfxPath) && !File.Exists(config.PfxPath))
            {
                throw new AppException($"No se encuentra el fichero PFX: {config.PfxPath}");
            }
        }

        if (config.AuthMethod == AuthMethod.Dnie && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Logger.Warn("El acceso directo con DNIe en este script está optimizado para Windows. Se abrirá la página oficial de soporte DNIe.");
        }
    }

    private static void PrintResult(AuthResult result)
    {
        Console.WriteLine();
        Console.WriteLine("=== RESULTADO ===");
        Console.WriteLine($"Éxito: {(result.Success ? "Sí" : "No")}");
        Console.WriteLine($"Método: {result.Method}");
        Console.WriteLine($"Mensaje: {result.Message}");
        if (!string.IsNullOrWhiteSpace(result.Details))
            Console.WriteLine($"Detalle: {result.Details}");
        if (!string.IsNullOrWhiteSpace(result.OpenedUrl))
            Console.WriteLine($"URL abierta: {result.OpenedUrl}");
        if (result.Certificate != null)
        {
            Console.WriteLine($"Certificado: {result.Certificate.Subject}");
            Console.WriteLine($"Emisor: {result.Certificate.Issuer}");
            Console.WriteLine($"Huella: {result.Certificate.Thumbprint}");
            Console.WriteLine($"Válido hasta: {result.Certificate.NotAfter:yyyy-MM-dd HH:mm:ss}");
        }
    }
}

internal enum AuthMethod
{
    Certificate,   // Certificado digital (FNMT, Camerfirma, etc.)
    Dnie,          // DNI electrónico
    ClavePin,      // Cl@ve PIN
    ClavePermanente // Cl@ve Permanente
}

internal sealed class AppConfig
{
    public AuthMethod AuthMethod { get; set; } = AuthMethod.Certificate;
    public string TargetUrl { get; set; } = "https://carpetasalud.comunidad.madrid";
    public string? CertificateThumbprint { get; set; }
    public string? CertificateSubjectContains { get; set; }
    public string? PfxPath { get; set; }
    public string? PfxPassword { get; set; }
    public bool OpenBrowser { get; set; } = true;
    public bool ListCertificates { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
    public Dictionary<string, string> ExtraHeaders { get; set; } = new();

    public static AppConfig Load(string? path)
    {
        var configPath = path ?? Path.Combine(AppContext.BaseDirectory, "config.json");
        if (!File.Exists(configPath))
        {
            // also try current directory
            var cwdPath = Path.Combine(Directory.GetCurrentDirectory(), "config.json");
            if (File.Exists(cwdPath)) configPath = cwdPath;
            else return new AppConfig();
        }

        var json = File.ReadAllText(configPath);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var config = JsonSerializer.Deserialize<AppConfig>(json, options);
        Logger.Info($"Configuración cargada: {configPath}");
        return config ?? new AppConfig();
    }

    public void Save(string path)
    {
        var options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
        File.WriteAllText(path, JsonSerializer.Serialize(this, options));
    }
}

internal sealed class AppOptions
{
    public string? ConfigPath { get; set; }
    public bool DryRun { get; set; }
    public bool ShowHelp { get; set; }
    public bool ListCerts { get; set; }
    public AuthMethod? MethodOverride { get; set; }
    public string? UrlOverride { get; set; }
    public string? ThumbprintOverride { get; set; }
    public string? SubjectOverride { get; set; }
    public string? PfxOverride { get; set; }
    public string? PfxPasswordOverride { get; set; }
    public bool NoBrowser { get; set; }

    public static string HelpText => @"
CarpetaSaludMadrid - Acceso a Carpeta de Salud (Comunidad de Madrid)

Uso:
  CarpetaSaludMadrid [opciones]

Opciones:
  --config <ruta>           Ruta a config.json
  --method <método>         certificate | dnie | clavepin | clavepermanente
  --url <url>               URL destino (por defecto: https://carpetasalud.comunidad.madrid)
  --thumbprint <huella>     Huella SHA1 del certificado (Windows store)
  --subject <texto>         Filtra certificado por texto en Subject
  --pfx <ruta>              Ruta a fichero .pfx/.p12 (FNMT/Camerfirma exportado)
  --pfx-password <pass>     Contraseña del PFX
  --list-certs              Lista certificados disponibles y sale
  --no-browser              No abrir navegador
  --dry-run                 Simula la operación sin abrir navegador ni hacer login real
  --help                    Muestra esta ayuda

Ejemplos:
  CarpetaSaludMadrid --method certificate --list-certs
  CarpetaSaludMadrid --method certificate --subject ""FNMT"" 
  CarpetaSaludMadrid --method certificate --pfx mi_certificado.p12 --pfx-password 1234
  CarpetaSaludMadrid --method dnie
  CarpetaSaludMadrid --method clavepin
  CarpetaSaludMadrid --method clavepermanente
  CarpetaSaludMadrid --config config.json --dry-run
";

    public static AppOptions Parse(string[] args)
    {
        var o = new AppOptions();
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i].ToLowerInvariant();
            switch (a)
            {
                case "--help":
                case "-h":
                case "/?":
                    o.ShowHelp = true; break;
                case "--dry-run":
                    o.DryRun = true; break;
                case "--list-certs":
                    o.ListCerts = true; break;
                case "--no-browser":
                    o.NoBrowser = true; break;
                case "--config":
                    o.ConfigPath = Next(args, ref i, "--config"); break;
                case "--method":
                    o.MethodOverride = ParseMethod(Next(args, ref i, "--method")); break;
                case "--url":
                    o.UrlOverride = Next(args, ref i, "--url"); break;
                case "--thumbprint":
                    o.ThumbprintOverride = Next(args, ref i, "--thumbprint"); break;
                case "--subject":
                    o.SubjectOverride = Next(args, ref i, "--subject"); break;
                case "--pfx":
                    o.PfxOverride = Next(args, ref i, "--pfx"); break;
                case "--pfx-password":
                    o.PfxPasswordOverride = Next(args, ref i, "--pfx-password"); break;
                default:
                    throw new AppException($"Argumento no reconocido: {args[i]}. Usa --help.");
            }
        }
        return o;
    }

    private static string Next(string[] args, ref int i, string name)
    {
        if (i + 1 >= args.Length) throw new AppException($"Falta valor para {name}");
        i++;
        return args[i];
    }

    private static AuthMethod ParseMethod(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "certificate" or "cert" or "certificado" => AuthMethod.Certificate,
            "dnie" or "dni" or "dnielectronico" => AuthMethod.Dnie,
            "clavepin" or "clave-pin" or "pin" => AuthMethod.ClavePin,
            "clavepermanente" or "clave-permanente" or "permanente" => AuthMethod.ClavePermanente,
            _ => throw new AppException($"Método no válido: {value}. Usa certificate|dnie|clavepin|clavepermanente")
        };
    }

    public void ApplyOverrides(AppConfig config)
    {
        if (MethodOverride.HasValue) config.AuthMethod = MethodOverride.Value;
        if (!string.IsNullOrWhiteSpace(UrlOverride)) config.TargetUrl = UrlOverride!;
        if (!string.IsNullOrWhiteSpace(ThumbprintOverride)) config.CertificateThumbprint = ThumbprintOverride;
        if (!string.IsNullOrWhiteSpace(SubjectOverride)) config.CertificateSubjectContains = SubjectOverride;
        if (!string.IsNullOrWhiteSpace(PfxOverride)) config.PfxPath = PfxOverride;
        if (PfxPasswordOverride != null) config.PfxPassword = PfxPasswordOverride;
        if (NoBrowser) config.OpenBrowser = false;
        if (ListCerts) config.ListCertificates = true;
    }
}

internal sealed record AuthResult(bool Success, AuthMethod Method, string Message, string? Details = null, string? OpenedUrl = null, X509Certificate2? Certificate = null);

internal interface IAuthHandler
{
    AuthResult Execute(AppConfig config, AppOptions options);
}

internal static class AuthHandlerFactory
{
    public static IAuthHandler Create(AuthMethod method) => method switch
    {
        AuthMethod.Certificate => new CertificateAuthHandler(),
        AuthMethod.Dnie => new DnieAuthHandler(),
        AuthMethod.ClavePin => new ClavePinAuthHandler(),
        AuthMethod.ClavePermanente => new ClavePermanenteAuthHandler(),
        _ => throw new AppException("Método no soportado")
    };
}
