package es.madrid.carpetasalud

import android.content.Context
import android.content.Intent
import android.net.Uri

enum class AuthMethod(val id: String, val label: String) {
    CERTIFICATE("certificate", "Certificado digital (FNMT / Camerfirma)"),
    DNIE("dnie", "DNI electrónico (DNIe)"),
    CLAVE_PIN("clavepin", "Cl@ve PIN"),
    CLAVE_PERMANENTE("clavepermanente", "Cl@ve Permanente");

    companion object {
        fun fromId(id: String): AuthMethod = entries.firstOrNull { it.id == id } ?: CERTIFICATE
    }
}

data class AuthResult(
    val success: Boolean,
    val method: AuthMethod,
    val message: String,
    val details: String,
    val openedUrl: String? = null
)

object CarpetaSaludConfig {
    const val DEFAULT_TARGET = "https://carpetasalud.comunidad.madrid"
    const val CLAVE_PORTAL = "https://clave.gob.es/clave_Home/clave.html"
    const val CLAVE_PIN_PORTAL = "https://pinclave.clave.gob.es/"
    const val DNIE_INFO = "https://www.dnielectronico.es/PortalDNIe/"
}

class CarpetaSaludManager(
    private val context: Context,
    private val dryRun: Boolean = false
) {
    fun run(method: AuthMethod, targetUrl: String = CarpetaSaludConfig.DEFAULT_TARGET, subjectHint: String? = null): AuthResult {
        val uri = Uri.parse(targetUrl)
        if (uri.scheme !in listOf("http", "https") || uri.host.isNullOrBlank()) {
            return AuthResult(false, method, "URL destino no válida: $targetUrl", "")
        }

        val (msg, details) = when (method) {
            AuthMethod.CERTIFICATE -> Pair(
                "Se abrirá Carpeta de Salud. Seleccione acceso con certificado y elija su certificado (FNMT/Camerfirma).",
                "Instale el certificado en Ajustes > Seguridad > Cifrado y credenciales. " +
                    (if (!subjectHint.isNullOrBlank()) "Filtro sugerido: $subjectHint. " else "") +
                    "El navegador/Android mostrará el selector de certificados cuando la sede lo solicite."
            )
            AuthMethod.DNIE -> Pair(
                "Se abrirá Carpeta de Salud. Seleccione acceso con DNIe/certificado.",
                "Requiere lector NFC/externo compatible y app/soporte de DNIe. Más info: ${CarpetaSaludConfig.DNIE_INFO}"
            )
            AuthMethod.CLAVE_PIN -> Pair(
                "Se abrirá Carpeta de Salud. Elija 'Cl@ve' -> 'Cl@ve PIN'.",
                "Obtenga el PIN de un solo uso en la app Cl@ve PIN. Portal: ${CarpetaSaludConfig.CLAVE_PIN_PORTAL}"
            )
            AuthMethod.CLAVE_PERMANENTE -> Pair(
                "Se abrirá Carpeta de Salud. Elija 'Cl@ve' -> 'Cl@ve Permanente'.",
                "Use usuario y contraseña (y 2FA si aplica). Portal: ${CarpetaSaludConfig.CLAVE_PORTAL}"
            )
        }

        if (dryRun) {
            return AuthResult(true, method, "Dry-run: flujo validado para ${method.label}.", details, null)
        }

        return try {
            val intent = Intent(Intent.ACTION_VIEW, uri).apply {
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            context.startActivity(intent)
            AuthResult(true, method, msg, details, targetUrl)
        } catch (e: Exception) {
            AuthResult(false, method, "No se pudo abrir el navegador: ${e.message}", details, null)
        }
    }
}
