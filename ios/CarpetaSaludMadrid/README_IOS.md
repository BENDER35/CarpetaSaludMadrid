# iOS (SwiftUI)

Esta carpeta contiene:

- `Sources/CarpetaSaludMadridCore/CarpetaSaludManager.swift`: núcleo reusable con la lógica de selección de método y apertura de URL.
- `App/CarpetaSaludMadridApp.swift` y `App/ContentView.swift`: plantilla SwiftUI mínima.
- `Package.swift`: paquete Swift para integrar el núcleo.

## Uso en Xcode
1. Crea un proyecto iOS en Xcode (iOS 16+).
2. Añade el paquete local `ios/CarpetaSaludMadrid` o copia los fuentes.
3. Enlaza `CarpetaSaludMadridCore` a la app.
4. Usa `ContentView` como vista principal.

## Autenticación real
- **Certificado digital (FNMT/Camerfirma)**: instalar el certificado en el dispositivo (perfil .p12/.pfx) desde Ajustes. El sistema lo ofrecerá al acceder.
- **DNIe**: requiere lector/NFC compatible y flujo soportado por el sistema/administración.
- **Cl@ve PIN / Permanente**: el acceso se realiza en la sede Cl@ve; la app abre la Carpeta de Salud y guía al usuario.

> Nota: Apple no permite automatizar la introducción de PIN/credenciales de Cl@ve por seguridad. La app actúa como lanzador/guiado seguro.
