#!/usr/bin/env bash
# The database, uploaded files and settings, once a day (cron). The last 14 are kept.
set -euo pipefail
BASE_DIR="${BASE_DIR:-/opt/foodera}"
HERE="$(cd "$(dirname "$0")" && pwd)"
umask 077
stamp="$(date +%Y%m%d-%H%M%S)"
mkdir -p "$BASE_DIR/backups"

docker compose --env-file "$BASE_DIR/.env" -f "$HERE/docker-compose.yml" exec -T db \
  pg_dump -U postgres -Fc foodera > "$BASE_DIR/backups/foodera-$stamp.dump.part"
mv "$BASE_DIR/backups/foodera-$stamp.dump.part" "$BASE_DIR/backups/foodera-$stamp.dump"
tar -czf "$BASE_DIR/backups/files-$stamp.tar.gz" -C "$BASE_DIR" .env config data/files data/keys

for kind in "foodera-*.dump" "files-*.tar.gz"; do
  # shellcheck disable=SC2086
  ls -1t "$BASE_DIR/backups/"$kind 2>/dev/null | tail -n +15 | xargs -r rm --
done
echo "$stamp: nüsxə hazırdır"
