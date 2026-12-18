using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace CarpetaSaludMadrid;

internal sealed class CertificateAuthHandler : IAuthHandler
{
    public AuthResult Execute(AppConfig config, AppOptions options)
    {
        if (config.ListCertificates)
        {
            var certs = CertificateUtil.ListPersonalCertificates();
            CertificateUtil.PrintCertificates(certs);
            return new AuthResult(true, AuthMethod.Certificate, $"Se encontraron {certs.Count} certificado(s) en el almacén personal.");
        }

        X509Certificate2? cert = null;
        if (!string.IsNullOrWhiteSpace(config.PfxPath))
        {
            cert = CertificateUtil.LoadFromPfx(config.PfxPath!, config.PfxPassword);
            Logger.Info($"Certificado cargado desde PFX: {cert.Subject}");
        }
        else
        {
            cert = CertificateUtil.FindCertificate(config.CertificateThumbprint, config.CertificateSubjectContains);
            if (cert != null) Logger.Info($"Certificado seleccionado: {cert.Subject}");
        }

        if (cert != null)
        {
            var validation = CertificateUtil.Validate(cert);
            if (!validation.IsValid)
            {
                return new AuthResult(false, AuthMethod.Certificate, "El certificado no es válido para usarse.", validation.Reason, null, cert);
            }
            Logger.Info("Certificado válido. Comprobando acceso al endpoint...");
        }
        else
        {
            Logger.Warn("No se seleccionó certificado. Se abrirá el navegador para selección manual (si el navegador/OS lo soporta).");
        }

        if (options.DryRun)
        {
            return new AuthResult(true, AuthMethod.Certificate,
                "Dry-run: se validó la configuración y el certificado (si se proporcionó). No se abrió navegador.",
                cert != null ? $"Certificado: {cert.Subject}" : "Sin certificado concreto; se usaría selector del sistema/navegador.",
                null, cert);
        }

        // Probe endpoint with cert if available (best-effort)
        if (cert != null)
        {
            var probe = CertificateUtil.ProbeUrl(config.TargetUrl, cert, TimeSpan.FromSeconds(config.TimeoutSeconds));
            Logger.Info($"Sonda HTTP: {probe}");
        }

        string? opened = null;
        if (config.OpenBrowser)
        {
            opened = BrowserUtil.Open(config.TargetUrl);
        }

        return new AuthResult(true, AuthMethod.Certificate,
            "Flujo de certificado preparado. Complete la autenticación en el navegador/diálogo del sistema si se solicita.",
            "Soporta certificados en almacén del sistema (Windows/macOS) y PFX/P12 (FNMT, Camerfirma, etc.).",
            opened, cert);
    }
}

internal sealed class DnieAuthHandler : IAuthHandler
{
    public AuthResult Execute(AppConfig config, AppOptions options)
    {
        var target = config.TargetUrl;
        var notes = "DNIe requiere lector compatible y drivers/minidriver instalados. " +
                    "En Windows, el minidriver se instala normalmente via Windows Update al insertar la tarjeta. " +
                    "En macOS, instale el paquete oficial de DNIe y use un navegador compatible.";

        if (options.DryRun)
        {
            return new AuthResult(true, AuthMethod.Dnie, "Dry-run: flujo DNIe verificado.", notes);
        }

        string? opened = null;
        if (config.OpenBrowser)
        {
            opened = BrowserUtil.Open(target);
            // Also offer info URL hint in output
        }

        return new AuthResult(true, AuthMethod.Dnie,
            "Se abrió Carpeta de Salud. Seleccione acceso con certificado/DNIe en la sede y use su DNIe con PIN.",
            notes + $" Más info: {DnieInfoUrlInternal}", opened);
    }

    internal const string DnieInfoUrlInternal = "https://www.dnielectronico.es/PortalDNIe/";
}

internal sealed class ClavePinAuthHandler : IAuthHandler
{
    public AuthResult Execute(AppConfig config, AppOptions options)
    {
        // Cl@ve PIN is obtained via the Cl@ve PIN app or web; the actual login happens through Cl@ve gateway.
        // We open the target and also provide the Cl@ve PIN entry point.
        var clavePinUrl = "https://pinclave.clave.gob.es/";
        if (options.DryRun)
        {
            return new AuthResult(true, AuthMethod.ClavePin,
                "Dry-run: flujo Cl@ve PIN verificado.",
                $"Destino: {config.TargetUrl}. Portal Cl@ve PIN: {clavePinUrl}");
        }

        string? opened = null;
        if (config.OpenBrowser)
        {
            // Open the target (Carpeta de Salud) where user picks Cl@ve; also print PIN portal.
            opened = BrowserUtil.Open(config.TargetUrl);
        }

        return new AuthResult(true, AuthMethod.ClavePin,
            "Se abrió Carpeta de Salud. Elija 'Cl@ve' y luego la opción 'Cl@ve PIN' (código de un solo uso desde la app Cl@ve PIN).",
            $"Portal Cl@ve PIN (para obtener PIN): {clavePinUrl}", opened);
    }
}

internal sealed class ClavePermanenteAuthHandler : IAuthHandler
{
    public AuthResult Execute(AppConfig config, AppOptions options)
    {
        var claveUrl = "https://clave.gob.es/clave_Home/clave.html";
        if (options.DryRun)
        {
            return new AuthResult(true, AuthMethod.ClavePermanente,
                "Dry-run: flujo Cl@ve Permanente verificado.",
                $"Destino: {config.TargetUrl}. Portal Cl@ve: {claveUrl}");
        }

        string? opened = null;
        if (config.OpenBrowser)
        {
            opened = BrowserUtil.Open(config.TargetUrl);
        }

        return new AuthResult(true, AuthMethod.ClavePermanente,
            "Se abrió Carpeta de Salud. Elija 'Cl@ve' y luego 'Cl@ve Permanente' (usuario + contraseña, con 2FA si está activado).",
            $"Portal Cl@ve: {claveUrl}. Si no está registrado, puede darse de alta con certificado/DNIe, carta de invitación o presencialmente.", opened);
    }
}
