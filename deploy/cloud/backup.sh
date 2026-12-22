#!/usr/bin/env bash
# The database, uploaded files and settings, once a day (cron).
# The database is kept 14 times; the files, which hold every picture each time, for the last 3 days.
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

ls -1t "$BASE_DIR/backups/"foodera-*.dump 2>/dev/null | tail -n +15 | xargs -r rm --
# The newest copy of each of the last 3 days, however often the server was updated in between.
ls -1t "$BASE_DIR/backups/"files-*.tar.gz 2>/dev/null |
  awk -F- '{ day = $(NF-1) } seen[day]++ || ++days > 3' | xargs -r rm --
echo "$stamp: nüsxə hazırdır"
