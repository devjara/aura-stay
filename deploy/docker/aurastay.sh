#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export MSYS_NO_PATHCONV=1

die() { echo "Error: $*" >&2; exit 1; }
secret() { printf 'Aa1-%s' "$(od -An -N20 -tx1 /dev/urandom | tr -d ' \n')"; }
platform() { docker compose --env-file platform.env -f platform.yml "$@"; }
client() { local slug="$1"; shift; docker compose --env-file "clients/$slug.env" -f client.yml "$@"; }
setting() { sed -n "s/^$2=//p" "clients/$1.env"; }
known() { [[ "$1" =~ ^[a-z][a-z0-9-]{1,30}$ ]] || die "nombre no válido: $1"; [ -f "clients/$1.env" ] || die "no existe el cliente $1"; }
sql() {
  platform exec -T sql bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -h -1 -W'
}

cmd_build() {
  docker build -f Dockerfile --build-arg "VERSION=${1:?Uso: build <versión>}" -t "aurastay:$1" ../..
}

cmd_platform() {
  if [ ! -f platform.env ]; then
    (umask 077; { echo "SQL_SA_PASSWORD=$(secret)"; echo "HTTP_PORT=${HTTP_PORT:-80}"; echo "HTTPS_PORT=${HTTPS_PORT:-443}"; echo "LOCAL_TLS=${LOCAL_TLS:-0}"; } > platform.env)
  fi
  platform up -d --wait
  platform exec -T -u root sql bash -c 'chown mssql /backups && chmod 700 /backups'
}

cmd_new() {
  local slug="${1:-}" domain="${2:-}" image="${3:-}" name="${4:-}" email="${5:-}"
  [ -n "$email" ] || die 'Uso: new <cliente> <dominio> <imagen> "<nombre del negocio>" <correo>'
  [[ "$slug" =~ ^[a-z][a-z0-9-]{1,30}$ ]] || die "el cliente lleva minúsculas, números y guiones"
  [[ "$domain" =~ ^[a-z0-9.-]+$ ]] || die "dominio no válido"
  [ ! -f "clients/$slug.env" ] || die "el cliente $slug ya existe"
  docker image inspect "$image" > /dev/null || die "no existe la imagen $image"
  local db="aurastay_${slug//-/_}" password admin
  password="$(secret)"; admin="$(secret)"
  sql <<SQL
IF DB_ID('$db') IS NOT NULL OR SUSER_ID('$db') IS NOT NULL THROW 50000, 'La base o el usuario ya existen', 1;
CREATE DATABASE [$db];
GO
ALTER DATABASE [$db] SET RECOVERY SIMPLE;
ALTER DATABASE [$db] SET AUTO_CLOSE OFF;
CREATE LOGIN [$db] WITH PASSWORD = '$password', DEFAULT_DATABASE = [$db];
GO
USE [$db];
CREATE USER [$db] FOR LOGIN [$db];
ALTER ROLE db_owner ADD MEMBER [$db];
GO
SQL
  (umask 077; cat > "clients/$slug.env" <<ENV
CLIENT=$slug
DOMAIN=$domain
IMAGE=$image
TIME_ZONE=America/Mexico_City
DB_NAME=$db
DB_USER=$db
DB_PASSWORD=$password
APP_MEM_LIMIT=512m
APP_CPUS=1
RESEND_API_KEY=
RESEND_WEBHOOK_SECRET=
EMAIL_DOMAIN=
SUPPORT_EMAIL=
CLOUDINARY_URL=
MARKET_PRICES_KEY=
AUTOMATION_KEY=$(secret)
ENV
  )
  client "$slug" run --rm --no-deps app --setup "$name" "$email" "$admin"
  client "$slug" up -d --wait
  local tls=""
  if grep -q '^LOCAL_TLS=1$' platform.env; then tls=$'\ttls internal\n'; fi
  printf '%s {\n%s\timport client %s\n}\n' "$domain" "$tls" "$slug" > "sites/$slug.caddy"
  cmd_reload
  echo "Listo: https://$domain"
  echo "Entrada: $email"
  echo "Contraseña inicial: $admin"
}

cmd_reload() { platform exec -T proxy caddy reload --config /etc/caddy/Caddyfile; }

cmd_update() {
  local slug="${1:-}" image="${2:-}"
  known "$slug"; docker image inspect "$image" > /dev/null || die "no existe la imagen $image"
  cmd_backup "$slug"
  local file="clients/$slug.env"
  (umask 077; sed "s|^IMAGE=.*|IMAGE=$image|" "$file" > "$file.new"); [ -s "$file.new" ] || die "no se pudo preparar $file"
  mv "$file.new" "$file"
  client "$slug" up -d --wait
}

cmd_backup() {
  known "$1"
  local db file; db="$(setting "$1" DB_NAME)"; file="/backups/$db-$(date -u +%Y%m%dT%H%M%SZ).bak"
  sql <<SQL || die "falló el respaldo de $1"
BACKUP DATABASE [$db] TO DISK = '$file' WITH INIT, CHECKSUM;
RESTORE VERIFYONLY FROM DISK = '$file' WITH CHECKSUM;
SQL
  echo "Respaldo: $file"
}

cmd_backup_all() {
  local days="${1:-14}" file failed=0
  [[ "$days" =~ ^[1-9][0-9]*$ ]] || die "los días de conservación son un número mayor que cero"
  for file in clients/*.env; do
    [ -f "$file" ] || continue
    ( cmd_backup "$(basename "$file" .env)" ) || failed=1
  done
  [ "$failed" = 0 ] || die "falló algún respaldo: no se borra ninguno anterior"
  platform exec -T -u root sql find /backups -name 'aurastay_*.bak' -mtime "+$days" -delete
}

cmd_stop() { known "$1"; client "$1" stop app; }
cmd_start() { known "$1"; client "$1" up -d --wait; }
cmd_status() { docker stats --no-stream --format 'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}' $(docker ps -q --filter name=aurastay-); }

case "${1:-}" in
  build|platform|new|reload|update|backup|backup-all|stop|start|status) c="${1//-/_}"; shift; "cmd_$c" "$@" ;;
  *) die "Uso: aurastay.sh build|platform|new|update|backup|backup-all|stop|start|reload|status" ;;
esac
