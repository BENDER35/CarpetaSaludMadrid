# Carpeta de Salud Madrid - Gestor de Acceso

## Descripción general
Esta herramienta facilita el acceso a la **Carpeta de Salud** de la Comunidad de Madrid, soportando los siguientes métodos de autenticación:

- **Certificado digital** (FNMT, Camerfirma y otros certificados reconocidos)
- **DNI electrónico (DNIe)** con lector compatible
- **Cl@ve PIN** (código de un solo uso desde la app Cl@ve PIN)
- **Cl@ve Permanente** (usuario y contraseña, con posible 2FA)

Disponible para:
- **Windows** (.NET 10)
- **macOS** (bash script)
- **iOS** (SwiftUI con Paquete Swift)
- **Android** (Kotlin en Android Studio)

## Descarga rápida
- [Releases](https://github.com/BENDER35/CarpetaSaludMadrid/releases)
- ZIP: `CarpetaSaludMadrid-<version>.zip`

## Instalación por plataforma

### Windows (.NET)
```bash
cd windows/CarpetaSaludMadrid
dotnet restore
dotnet build -c Release
dotnet run -- --method certificate --list-certs
# Ejemplo con certificado PFX:
dotnet run -- --method certificate --pfx mi_cert.p12 --pfx-password 1234
```

### macOS (bash)
```bash
chmod +x mac/CarpetaSaludMadrid/carpeta_salud_madrid.sh
mac/CarpetaSaludMadrid/carpeta_salud_madrid.sh --method certificate --list-certs
```

### iOS (Swift)
- Abrir `ios/CarpetaSaludMadrid` en Xcode (iOS 16+)
- Ejecutar en dispositivo o simulador

### Android (Kotlin)
- Abrir `android/app` en Android Studio (Giraffe+)
- Sincronizar Gradle y ejecutar

## Comandos disponibles (todos los métodos)
```
--method <método>        certificate | dnie | clavepin | clavepermanente
--url <url>              URL destino (default: https://carpetasalud.comunidad.madrid)
--thumbprint <huella>    Huella SHA1 del certificado (Windows store)
--subject <texto>        Filtra certificado por texto en Subject/SubjectCN
--pfx <ruta>             Ruta a fichero .pfx/.p12 (FNMT/Camerfirma exportado)
--pfx-password <pass>    Contraseña del PFX
--list-certs             Lista certificados disponibles y sale
--no-browser             No abrir navegador
--dry-run                Simula la operación sin abrir navegador ni hacer login real
--config <ruta>          Carga configuración desde JSON
--help                   Muestra esta ayuda
```

## Licencia
MIT - Ver archivo LICENSE en cada repositorio.

---

## Versión para Linux de bajos recursos / equipos antiguos (release aparte)

Se publica una release separada **`v2026.12.20-lowres`** pensada para equipos con pocos recursos o hardware antiguo.

### Artefactos (según el proyecto)
- `*-linux-portable.zip` / `.tar.gz`: paquete portable para Linux (scripts/JAR/binarios incluidos cuando aplica).
- `*_all.deb` / `*_amd64.deb`: paquete Debian/Ubuntu.
- `*-windows-x64.zip`: ejecutable/paquete para Windows x64 (cuando aplica).
- `*-linux-x64.zip`, `*-linux-arm64.zip`, `*-linux-armhf.zip`: binarios Linux (cuando aplica).
- `*.jar`: ejecutable Java (requiere JRE 8+), opción ligera para equipos antiguos.

### Recomendaciones para equipos antiguos / bajos recursos
- Preferir el binario/script/ JAR más simple (menor RAM/CPU).
- En Linux usar `.deb` o el paquete portable `.tar.gz`.
- Evitar modos con historial completo o ejecución paralela masiva; usar opciones de límite cuando existan.
- No requiere GPU ni servicios en segundo plano.
