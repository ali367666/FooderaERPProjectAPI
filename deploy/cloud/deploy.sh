#!/usr/bin/env bash
# First installation and every later update of the central server. Run as root; send.ps1 does it from your computer.
set -euo pipefail

BASE_DIR="${BASE_DIR:-/opt/foodera}"
HERE="$(cd "$(dirname "$0")" && pwd)"
ENV_FILE="$BASE_DIR/.env"
CONFIG="$BASE_DIR/config/appsettings.Local.json"
KEYS="$BASE_DIR/incoming-keys"

[ "$(id -u)" = 0 ] || { echo "root kimi işlədin."; exit 1; }
compose() { docker compose --env-file "$ENV_FILE" -f "$HERE/docker-compose.yml" "$@"; }

if ! docker compose version >/dev/null 2>&1; then
  echo "== Docker qurulur"
  apt-get update -q && apt-get install -y -q docker.io docker-compose-v2 docker-buildx python3 curl openssl ufw
  systemctl enable --now docker
fi

# Building the web app needs more memory than a small server has to spare.
if [ "$(swapon --show --noheadings | wc -l)" = 0 ] && [ ! -f /swapfile ]; then
  echo "== Swap yaradılır"
  fallocate -l 4G /swapfile && chmod 600 /swapfile && mkswap /swapfile >/dev/null && swapon /swapfile
  echo "/swapfile none swap sw 0 0" >> /etc/fstab
fi

mkdir -p "$BASE_DIR/config" "$BASE_DIR/data/files" "$BASE_DIR/data/keys" "$BASE_DIR/data/releases" "$BASE_DIR/backups"
chmod 700 "$BASE_DIR/config" "$BASE_DIR/backups"

FIRST=0
if [ ! -f "$CONFIG" ]; then
  FIRST=1
  [ -f "$KEYS/license-keys.txt" ] || { echo "Lisenziya açarı yoxdur: send.ps1 -FirstTime ilə göndərin."; exit 1; }

  read -rp "Domen [panel.integraerp.net]: " DOMAIN; DOMAIN="${DOMAIN:-panel.integraerp.net}"
  read -rp "Superadmin istifadəçi adı: " ADMIN_USER
  read -rp "Superadmin e-poçtu: " ADMIN_EMAIL
  read -rp "Ad, soyad: " ADMIN_NAME
  while true; do
    read -rsp "Superadmin parolu (ən azı 12 simvol, kiçik hərf və rəqəm): " ADMIN_PASSWORD; echo
    [ "${#ADMIN_PASSWORD}" -ge 12 ] && [[ "$ADMIN_PASSWORD" =~ [a-z] ]] && [[ "$ADMIN_PASSWORD" =~ [0-9] ]] && break
    echo "Zəif paroldur, yenidən yazın."
  done
  read -rp "Məktub göndərən e-poçt (sonraya saxlamaq üçün boş): " MAIL
  MAIL_PASSWORD=""
  [ -n "$MAIL" ] && { read -rsp "Onun tətbiq parolu: " MAIL_PASSWORD; echo; }

  # A database left by an earlier try keeps its first password.
  [ -f "$ENV_FILE" ] || (umask 077; printf 'BASE_DIR=%s\nDOMAIN=%s\nPOSTGRES_PASSWORD=%s\n' "$BASE_DIR" "$DOMAIN" "$(openssl rand -hex 24)" > "$ENV_FILE")
  sed -i "s|^DOMAIN=.*|DOMAIN=$DOMAIN|" "$ENV_FILE"

  DOMAIN="$DOMAIN" ADMIN_USER="$ADMIN_USER" ADMIN_EMAIL="$ADMIN_EMAIL" ADMIN_NAME="$ADMIN_NAME" \
  ADMIN_PASSWORD="$ADMIN_PASSWORD" MAIL="$MAIL" MAIL_PASSWORD="$MAIL_PASSWORD" \
  python3 - "$ENV_FILE" "$KEYS/license-keys.txt" "$CONFIG" <<'PY'
import json, os, re, secrets, sys
env_file, keys_file, target = sys.argv[1:]
env = dict(line.split("=", 1) for line in open(env_file).read().split() if "=" in line)
raw = open(keys_file, "rb").read()
# PowerShell writes its redirected output as UTF-16.
text = raw.decode("utf-16" if raw[:2] in (b"\xff\xfe", b"\xfe\xff") else "utf-8-sig").replace("\r", "")
def block(name):
    found = re.search(f"-----BEGIN {name}-----.+?-----END {name}-----", text, re.S)
    if not found:
        sys.exit(f"Açar faylında '{name}' yoxdur.")
    return found.group(0)
e = os.environ
domain = e["DOMAIN"]
settings = {
    "ConnectionStrings": {"DefaultConnection": f"Host=db;Port=5432;Database=foodera;Username=postgres;Password={env['POSTGRES_PASSWORD']}"},
    "Database": {"MigrateOnStartup": True},
    "Deployment": {"Mode": "Cloud"},
    "Licensing": {"PrivateKeyPem": block("EC PRIVATE KEY"), "PublicKeyPem": block("PUBLIC KEY")},
    "Jwt": {"Secret": secrets.token_urlsafe(48)},
    "DataProtection": {"KeysPath": "/data/keys"},
    "Files": {"LocalPath": "/data/files"},
    "Minio": {"Endpoint": domain, "PublicEndpoint": domain, "Bucket": "foodera-files", "UseSSL": "true"},
    "Updates": {"Path": "/data/releases"},
    "App": {"PublicApiUrl": f"https://{domain}"},
    "Cors": {"Origins": [f"https://{domain}"]},
    "ForwardedHeaders": {"KnownProxies": ["172.30.0.10"]},
    "Seed": {"SuperAdminUserName": e["ADMIN_USER"], "SuperAdminEmail": e["ADMIN_EMAIL"],
             "SuperAdminFullName": e["ADMIN_NAME"], "SuperAdminPassword": e["ADMIN_PASSWORD"]},
}
if e.get("MAIL"):
    settings["EmailSettings"] = {"UserName": e["MAIL"], "FromEmail": e["MAIL"], "Password": e["MAIL_PASSWORD"]}
with open(os.open(target, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600), "w") as out:
    json.dump(settings, out, indent=2)
PY
elif [ -n "$(compose ps -q db)" ]; then
  echo "== Yeniləmədən əvvəl ehtiyat nüsxə"
  BASE_DIR="$BASE_DIR" bash "$HERE/backup.sh"
fi

# Servers set up earlier were told to log to the screen a second time, which wrote every line twice.
python3 - "$CONFIG" <<'PY'
import json, sys
path = sys.argv[1]
with open(path) as source:
    settings = json.load(source)
if settings.get("Serilog") == {"WriteTo": {"1": {"Name": "Console"}}}:
    del settings["Serilog"]
    with open(path, "w") as out:
        json.dump(settings, out, indent=2)
PY

echo "== Proqram yığılır və açılır (ilk dəfə 5-15 dəqiqə)"
compose up -d --build

# Every update leaves what it was built from; without this the disk fills up. The last 3 days are kept for speed.
docker builder prune -f --filter "until=72h" >/dev/null || true
docker image prune -f >/dev/null || true

DOMAIN="$(grep '^DOMAIN=' "$ENV_FILE" | cut -d= -f2)"
echo "== Server yoxlanılır"
ready=0
for _ in $(seq 1 60); do
  # Asked through the proxy on this computer itself. It answers only once the name points here (the certificate).
  code="$(curl -ks -o /dev/null -w '%{http_code}' --resolve "$DOMAIN:443:127.0.0.1" "https://$DOMAIN/api/licenses/import/allowed" || true)"
  [ "$code" = 200 ] && { ready=1; break; }
  sleep 5
done
if [ "$ready" != 1 ]; then
  echo "Server cavab vermir. Domen bu serverə baxmalıdır. Loglar: docker logs foodera-api-1 ; docker logs foodera-caddy-1"
  exit 1
fi

# The administrator exists now; the password and the key files do not stay on the disk. Also after a failed first try.
if grep -q SuperAdminPassword "$CONFIG"; then
  python3 - "$CONFIG" <<'PY'
import json, sys
path = sys.argv[1]
settings = json.load(open(path))
settings.get("Seed", {}).pop("SuperAdminPassword", None)
json.dump(settings, open(path, "w"), indent=2)
PY
  compose restart api >/dev/null
fi
rm -rf "$KEYS"

echo "0 3 * * * root BASE_DIR=$BASE_DIR bash $HERE/backup.sh >> $BASE_DIR/backups/backup.log 2>&1" > /etc/cron.d/foodera-backup

if command -v ufw >/dev/null; then
  ufw allow OpenSSH >/dev/null && ufw allow 80/tcp >/dev/null && ufw allow 443/tcp >/dev/null && ufw --force enable >/dev/null
fi

echo "Hazırdır: https://$DOMAIN"
