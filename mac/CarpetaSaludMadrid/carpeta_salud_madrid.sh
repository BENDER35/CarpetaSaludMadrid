#!/usr/bin/env bash
# Carpeta de Salud Madrid - macOS
# Soporta: certificado digital (FNMT/Camerfirma) en llavero, DNIe, Cl@ve PIN, Cl@ve Permanente
set -euo pipefail

DEFAULT_URL="https://carpetasalud.comunidad.madrid"
CLAVE_URL="https://clave.gob.es/clave_Home/clave.html"
CLAVE_PIN_URL="https://pinclave.clave.gob.es/"
DNIE_URL="https://www.dnielectronico.es/PortalDNIe/"

METHOD="certificate"
TARGET_URL="$DEFAULT_URL"
DRY_RUN=0
LIST_CERTS=0
SUBJECT=""
NO_BROWSER=0
CONFIG=""

usage() {
  cat <<'EOF'
Carpeta de Salud Madrid (macOS)

Uso:
  ./carpeta_salud_madrid.sh [opciones]

Opciones:
  --method <método>     certificate | dnie | clavepin | clavepermanente (default: certificate)
  --url <url>           URL destino (default: https://carpetasalud.comunidad.madrid)
  --subject <texto>     Filtra certificado por nombre (se busca en llavero macOS)
  --list-certs          Lista certificados de identidad disponibles en el llavero
  --config <ruta>       Carga configuración desde JSON (requiere python3)
  --no-browser          No abrir navegador
  --dry-run             Simula la operación
  --help                Muestra esta ayuda

Ejemplos:
  ./carpeta_salud_madrid.sh --method certificate --list-certs
  ./carpeta_salud_madrid.sh --method certificate --subject "FNMT"
  ./carpeta_salud_madrid.sh --method dnie
  ./carpeta_salud_madrid.sh --method clavepin
  ./carpeta_salud_madrid.sh --method clavepermanente
EOF
}

log() { printf '[%s] [%s] %s\n' "$(date '+%H:%M:%S')" "$1" "$2"; }
info() { log INFO "$1"; }
warn() { log WARN "$1"; }
err()  { log ERROR "$1" >&2; }

die() { err "$1"; exit 1; }

need_cmd() { command -v "$1" >/dev/null 2>&1 || die "Comando requerido no encontrado: $1"; }

open_url() {
  local url="$1"
  if [[ "$NO_BROWSER" -eq 1 ]]; then
    info "--no-browser activo; URL no abierta: $url"
    return 0
  fi
  if [[ "$DRY_RUN" -eq 1 ]]; then
    info "Dry-run: se abriría $url"
    return 0
  fi
  if command -v open >/dev/null 2>&1; then
    open "$url"
    info "Navegador abierto: $url"
  elif command -v xdg-open >/dev/null 2>&1; then
    xdg-open "$url" >/dev/null 2>&1 || true
    info "URL abierta (xdg-open): $url"
  else
    warn "No se encontró 'open' ni 'xdg-open'. Abra manualmente: $url"
  fi
}

list_certs() {
  if ! command -v security >/dev/null 2>&1; then
    warn "El comando 'security' no está disponible (solo macOS). No se pueden listar certificados del llavero."
    return 1
  fi
  info "Certificados de identidad en llaveros (security find-identity):"
  security find-identity -p codesigning 2>/dev/null || true
  echo
  info "Identidades válidas (todas las políticas):"
  security find-identity -v -p ssl-client 2>/dev/null || security find-identity -v 2>/dev/null || true
}

find_cert() {
  local needle="$1"
  if ! command -v security >/dev/null 2>&1; then
    warn "No se puede buscar certificado: 'security' no disponible (no macOS)."
    return 0
  fi
  info "Buscando certificado que contenga: $needle"
  # Show matching identities
  local matches
  matches=$(security find-identity -v 2>/dev/null | grep -i "$needle" || true)
  if [[ -z "$matches" ]]; then
    warn "No se encontró certificado que contenga '$needle'."
    warn "Compruebe que el certificado (FNMT/Camerfirma) esté importado en 'Acceso a Llaveros'."
    return 1
  fi
  echo "$matches"
  info "Certificado(s) encontrado(s). El navegador/sistema lo solicitará al conectar."
  return 0
}

load_config() {
  local path="$1"
  [[ -f "$path" ]] || die "No existe el archivo de configuración: $path"
  command -v python3 >/dev/null 2>&1 || die "Se requiere python3 para leer config JSON"
  # Export values via python
  local pyout
  pyout=$(python3 - "$path" <<'PY'
import json,sys
p=sys.argv[1]
with open(p,encoding='utf-8') as f:
    c=json.load(f)
def g(k, d=""):
    v=c.get(k,d)
    if isinstance(v,bool): return "1" if v else "0"
    return "" if v is None else str(v)
print(g('authMethod','certificate'))
print(g('targetUrl','https://carpetasalud.comunidad.madrid'))
print(g('certificateSubjectContains',''))
print(g('openBrowser',True))
PY
)
  local m u s ob
  m=$(echo "$pyout" | sed -n '1p')
  u=$(echo "$pyout" | sed -n '2p')
  s=$(echo "$pyout" | sed -n '3p')
  ob=$(echo "$pyout" | sed -n '4p')
  [[ -n "$m" ]] && METHOD="$(echo "$m" | tr '[:upper:]' '[:lower:]')"
  [[ -n "$u" ]] && TARGET_URL="$u"
  [[ -n "$s" ]] && SUBJECT="$s"
  [[ "$ob" == "0" ]] && NO_BROWSER=1
  info "Configuración cargada desde $path"
}

# Parse args
while [[ $# -gt 0 ]]; do
  case "$1" in
    --help|-h) usage; exit 0 ;;
    --dry-run) DRY_RUN=1; shift ;;
    --list-certs) LIST_CERTS=1; shift ;;
    --no-browser) NO_BROWSER=1; shift ;;
    --method) METHOD="${2:-}"; shift 2 ;;
    --url) TARGET_URL="${2:-}"; shift 2 ;;
    --subject) SUBJECT="${2:-}"; shift 2 ;;
    --config) CONFIG="${2:-}"; shift 2 ;;
    *) die "Argumento no reconocido: $1 (usa --help)" ;;
  esac
done

if [[ -n "$CONFIG" ]]; then
  load_config "$CONFIG"
fi

METHOD="$(echo "$METHOD" | tr '[:upper:]' '[:lower:]')"

info "Carpeta de Salud Madrid - Gestor de acceso (macOS)"
info "Método: $METHOD"
info "URL destino: $TARGET_URL"
info "Modo: $([[ $DRY_RUN -eq 1 ]] && echo 'simulación (dry-run)' || echo 'ejecución')"

if [[ "$LIST_CERTS" -eq 1 ]]; then
  list_certs
  exit 0
fi

case "$METHOD" in
  certificate|cert|certificado)
    info "Flujo: Certificado digital (FNMT / Camerfirma / otros) desde llavero de macOS."
    if [[ -n "$SUBJECT" ]]; then
      find_cert "$SUBJECT" || true
    else
      info "No se indicó --subject. El navegador mostrará el selector de certificados si hay varios."
      if command -v security >/dev/null 2>&1; then
        info "Identidades disponibles (resumen):"
        security find-identity -v 2>/dev/null | head -10 || true
      fi
    fi
    if [[ "$DRY_RUN" -eq 1 ]]; then
      info "Dry-run: validación completada. No se abrió navegador."
      echo "RESULTADO: OK (dry-run certificado)"
      exit 0
    fi
    open_url "$TARGET_URL"
    echo "RESULTADO: Abra la opción de acceso con certificado digital/DNIe y seleccione su certificado FNMT/Camerfirma cuando el sistema lo solicite."
    ;;
  dnie|dni)
    info "Flujo: DNI electrónico."
    info "Requisitos: lector compatible, DNIe con certificados vigentes, y módulo/driver DNIe para macOS."
    info "Más info: $DNIE_URL"
    if [[ "$DRY_RUN" -eq 1 ]]; then
      info "Dry-run: flujo DNIe verificado."
      echo "RESULTADO: OK (dry-run DNIe)"
      exit 0
    fi
    open_url "$TARGET_URL"
    echo "RESULTADO: En la web seleccione acceso con certificado/DNIe. Asegúrese de tener el lector conectado y el PIN del DNIe."
    ;;
  clavepin|clave-pin|pin)
    info "Flujo: Cl@ve PIN (código de un solo uso desde app Cl@ve PIN)."
    info "Portal Cl@ve PIN: $CLAVE_PIN_URL"
    if [[ "$DRY_RUN" -eq 1 ]]; then
      info "Dry-run: flujo Cl@ve PIN verificado."
      echo "RESULTADO: OK (dry-run Cl@ve PIN)"
      exit 0
    fi
    open_url "$TARGET_URL"
    echo "RESULTADO: En la web elija 'Cl@ve' -> 'Cl@ve PIN' y obtenga el PIN en la app Cl@ve PIN."
    ;;
  clavepermanente|clave-permanente|permanente)
    info "Flujo: Cl@ve Permanente (usuario + contraseña, con 2FA si está activada)."
    info "Portal Cl@ve: $CLAVE_URL"
    if [[ "$DRY_RUN" -eq 1 ]]; then
      info "Dry-run: flujo Cl@ve Permanente verificado."
      echo "RESULTADO: OK (dry-run Cl@ve Permanente)"
      exit 0
    fi
    open_url "$TARGET_URL"
    echo "RESULTADO: En la web elija 'Cl@ve' -> 'Cl@ve Permanente' e introduzca sus credenciales."
    ;;
  *)
    die "Método no válido: $METHOD. Use certificate|dnie|clavepin|clavepermanente"
    ;;
esac
