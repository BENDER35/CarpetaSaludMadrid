# Android (Kotlin)

Proyecto de referencia (plantilla) para abrir/gestionar el acceso a Carpeta de Salud Madrid.

Incluye:
- `MainActivity.kt`: UI simple con selección de método (certificado FNMT/Camerfirma, DNIe, Cl@ve PIN, Cl@ve Permanente).
- `CarpetaSaludManager.kt`: lógica de construcción de flujo y apertura de URL.

## Compilación
Abrir la carpeta `android/` en Android Studio (Giraffe+), sincronizar Gradle y ejecutar.

## Notas
- Certificado digital: instalar el certificado en Android (Ajustes > Seguridad > Cifrado y credenciales > Instalar certificado).
- DNIe: requiere lector/NFC y app/soporte compatible.
- Cl@ve PIN/Permanente: se completa en la web de Cl@ve.
