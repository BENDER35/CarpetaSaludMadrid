import Foundation
#if canImport(UIKit)
import UIKit
#endif
#if canImport(AppKit)
import AppKit
#endif

/// Métodos de acceso soportados para Carpeta de Salud (Comunidad de Madrid).
public enum AuthMethod: String, CaseIterable, Codable, Sendable {
    case certificate = "certificate"       // Certificado digital (FNMT, Camerfirma, etc.)
    case dnie = "dnie"                     // DNI electrónico
    case clavePin = "clavepin"             // Cl@ve PIN
    case clavePermanente = "clavepermanente" // Cl@ve Permanente

    public var displayName: String {
        switch self {
        case .certificate: return "Certificado digital (FNMT / Camerfirma)"
        case .dnie: return "DNI electrónico (DNIe)"
        case .clavePin: return "Cl@ve PIN"
        case .clavePermanente: return "Cl@ve Permanente"
        }
    }
}

public struct CarpetaSaludConfig: Codable, Sendable {
    public var authMethod: AuthMethod
    public var targetURL: String
    public var certificateSubjectContains: String?

    public static let defaultTarget = "https://carpetasalud.comunidad.madrid"
    public static let clavePortal = "https://clave.gob.es/clave_Home/clave.html"
    public static let clavePinPortal = "https://pinclave.clave.gob.es/"
    public static let dnieInfo = "https://www.dnielectronico.es/PortalDNIe/"

    public init(authMethod: AuthMethod = .certificate,
                targetURL: String = CarpetaSaludConfig.defaultTarget,
                certificateSubjectContains: String? = nil) {
        self.authMethod = authMethod
        self.targetURL = targetURL
        self.certificateSubjectContains = certificateSubjectContains
    }
}

public struct AuthResult: Sendable {
    public let success: Bool
    public let method: AuthMethod
    public let message: String
    public let details: String
    public let openedURL: String?

    public init(success: Bool, method: AuthMethod, message: String, details: String = "", openedURL: String? = nil) {
        self.success = success
        self.method = method
        self.message = message
        self.details = details
        self.openedURL = openedURL
    }
}

/// Núcleo de lógica de acceso. La apertura real de URL se delega a un opener inyectable
/// para facilitar pruebas y reutilización (iOS / macOS).
public final class CarpetaSaludManager: @unchecked Sendable {
    public typealias URLOpener = (URL) -> Bool

    private let config: CarpetaSaludConfig
    private let opener: URLOpener
    private let dryRun: Bool

    public init(config: CarpetaSaludConfig, dryRun: Bool = false, opener: @escaping URLOpener = CarpetaSaludManager.defaultOpener) {
        self.config = config
        self.dryRun = dryRun
        self.opener = opener
    }

    public static func defaultOpener(_ url: URL) -> Bool {
        #if canImport(UIKit)
        DispatchQueue.main.async {
            UIApplication.shared.open(url, options: [:], completionHandler: nil)
        }
        return true
        #elseif canImport(AppKit)
        return NSWorkspace.shared.open(url)
        #else
        return false
        #endif
    }

    public func run() -> AuthResult {
        guard let target = URL(string: config.targetURL), let scheme = target.scheme, ["https", "http"].contains(scheme) else {
            return AuthResult(success: false, method: config.authMethod, message: "URL destino no válida: \(config.targetURL)")
        }

        switch config.authMethod {
        case .certificate:
            return runCertificate(target: target)
        case .dnie:
            return runDnie(target: target)
        case .clavePin:
            return runClavePin(target: target)
        case .clavePermanente:
            return runClavePermanente(target: target)
        }
    }

    private func runCertificate(target: URL) -> AuthResult {
        let details = "Certificado digital (FNMT, Camerfirma u otro reconocido). En iOS/macOS el certificado debe estar instalado en el dispositivo (Perfil/llavero). Al acceder, el sistema/navegador mostrará el selector de certificados si procede. " +
                      (config.certificateSubjectContains.map { "Filtro sugerido: \($0)." } ?? "Sin filtro de certificado configurado.")
        if dryRun {
            return AuthResult(success: true, method: .certificate, message: "Dry-run: flujo de certificado validado.", details: details)
        }
        let opened = opener(target)
        return AuthResult(success: opened, method: .certificate,
                          message: opened ? "Se abrió Carpeta de Salud. Seleccione acceso con certificado y elija su certificado (FNMT/Camerfirma) cuando se solicite." : "No se pudo abrir la URL.",
                          details: details, openedURL: opened ? target.absoluteString : nil)
    }

    private func runDnie(target: URL) -> AuthResult {
        let details = "DNIe requiere lector compatible y soporte NFC/lector en el dispositivo. En iOS, use lector NFC compatible y app/flujo soportado por la Administración; en macOS, lector + minidriver. Más info: \(CarpetaSaludConfig.dnieInfo)"
        if dryRun {
            return AuthResult(success: true, method: .dnie, message: "Dry-run: flujo DNIe validado.", details: details)
        }
        let opened = opener(target)
        return AuthResult(success: opened, method: .dnie,
                          message: opened ? "Se abrió Carpeta de Salud. Seleccione acceso con DNIe/certificado y siga las instrucciones del sistema." : "No se pudo abrir la URL.",
                          details: details, openedURL: opened ? target.absoluteString : nil)
    }

    private func runClavePin(target: URL) -> AuthResult {
        let details = "Cl@ve PIN: obtenga un PIN de un solo uso en la app Cl@ve PIN y úselo en el acceso Cl@ve. Portal: \(CarpetaSaludConfig.clavePinPortal)"
        if dryRun {
            return AuthResult(success: true, method: .clavePin, message: "Dry-run: flujo Cl@ve PIN validado.", details: details)
        }
        let opened = opener(target)
        return AuthResult(success: opened, method: .clavePin,
                          message: opened ? "Se abrió Carpeta de Salud. Elija 'Cl@ve' -> 'Cl@ve PIN' e introduzca el PIN de la app." : "No se pudo abrir la URL.",
                          details: details, openedURL: opened ? target.absoluteString : nil)
    }

    private func runClavePermanente(target: URL) -> AuthResult {
        let details = "Cl@ve Permanente: usuario, contraseña y posible 2FA (SMS/app). Portal: \(CarpetaSaludConfig.clavePortal)"
        if dryRun {
            return AuthResult(success: true, method: .clavePermanente, message: "Dry-run: flujo Cl@ve Permanente validado.", details: details)
        }
        let opened = opener(target)
        return AuthResult(success: opened, method: .clavePermanente,
                          message: opened ? "Se abrió Carpeta de Salud. Elija 'Cl@ve' -> 'Cl@ve Permanente' e introduzca sus credenciales." : "No se pudo abrir la URL.",
                          details: details, openedURL: opened ? target.absoluteString : nil)
    }
}
