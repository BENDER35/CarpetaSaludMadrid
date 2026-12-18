import SwiftUI
#if canImport(CarpetaSaludMadridCore)
import CarpetaSaludMadridCore
#endif

struct ContentView: View {
    @State private var method: AuthMethod = .certificate
    @State private var subject: String = ""
    @State private var status: String = "Seleccione un método de acceso y pulse 'Acceder'."
    @State private var dryRun: Bool = false

    var body: some View {
        NavigationStack {
            Form {
                Section("Método de acceso") {
                    Picker("Método", selection: $method) {
                        ForEach(AuthMethod.allCases, id: \.self) { m in
                            Text(m.displayName).tag(m)
                        }
                    }
                    .pickerStyle(.menu)

                    if method == .certificate {
                        TextField("Filtro certificado (opcional, ej. FNMT)", text: $subject)
                            .textInputAutocapitalization(.never)
                            .autocorrectionDisabled()
                    }
                }

                Section("Destino") {
                    Text(CarpetaSaludConfig.defaultTarget)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }

                Section {
                    Toggle("Modo simulación (dry-run)", isOn: $dryRun)
                    Button("Acceder a Carpeta de Salud") {
                        run()
                    }
                    .bold()
                }

                Section("Estado") {
                    Text(status)
                        .font(.footnote)
                        .textSelection(.enabled)
                }

                Section("Información") {
                    VStack(alignment: .leading, spacing: 8) {
                        Text("Métodos soportados:")
                            .bold()
                        Text("• Certificado digital (FNMT, Camerfirma u otros reconocidos)")
                        Text("• DNI electrónico (DNIe) con lector/NFC compatible")
                        Text("• Cl@ve PIN (código de un solo uso)")
                        Text("• Cl@ve Permanente (usuario y contraseña)")
                    }
                    .font(.footnote)
                }
            }
            .navigationTitle("Carpeta Salud Madrid")
        }
    }

    private func run() {
        let config = CarpetaSaludConfig(
            authMethod: method,
            targetURL: CarpetaSaludConfig.defaultTarget,
            certificateSubjectContains: subject.isEmpty ? nil : subject
        )
        let manager = CarpetaSaludManager(config: config, dryRun: dryRun)
        let result = manager.run()
        status = "[\(result.success ? "OK" : "ERROR")] \(result.message)\n\n\(result.details)"
    }
}

// Fallback types for standalone preview when core module is not linked.
#if !canImport(CarpetaSaludMadridCore)
public enum AuthMethod: String, CaseIterable, Codable, Sendable {
    case certificate = "certificate"
    case dnie = "dnie"
    case clavePin = "clavepin"
    case clavePermanente = "clavepermanente"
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
    public init(authMethod: AuthMethod = .certificate, targetURL: String = CarpetaSaludConfig.defaultTarget, certificateSubjectContains: String? = nil) {
        self.authMethod = authMethod; self.targetURL = targetURL; self.certificateSubjectContains = certificateSubjectContains
    }
}
public struct AuthResult: Sendable { let success: Bool; let method: AuthMethod; let message: String; let details: String; let openedURL: String? }
public final class CarpetaSaludManager {
    private let config: CarpetaSaludConfig
    private let dryRun: Bool
    public init(config: CarpetaSaludConfig, dryRun: Bool = false) { self.config = config; self.dryRun = dryRun }
    public func run() -> AuthResult {
        let msg = dryRun ? "Dry-run: \(config.authMethod.rawValue)" : "Abrir \(config.targetURL) (modo \(config.authMethod.rawValue))"
        return AuthResult(success: true, method: config.authMethod, message: msg, details: "Configure el proyecto Xcode enlazando CarpetaSaludMadridCore para la lógica completa.", openedURL: nil)
    }
}
#endif

#Preview {
    ContentView()
}
