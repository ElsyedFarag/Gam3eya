#!/usr/bin/env bash
# Backs up everything needed to rebuild Gam3eya (docker-compose deployment):
#   1. the SQL Server database  (BACKUP ... WITH COMPRESSION, CHECKSUM)
#   2. the KYC documents volume  (national-ID photos - sensitive!)
#   3. the DataProtection keys / avatars volumes
#
# Usage:   MSSQL_SA_PASSWORD=... ops/backup.sh
# Options (env):
#   BACKUP_DIR            where to write (default ./backups)
#   BACKUP_KEEP           how many backup sets to keep locally (default 14)
#   BACKUP_PASSPHRASE_FILE  if set, every artifact is AES-256 encrypted with it
#                           (STRONGLY recommended: the KYC archive is identity data)
#   DB_NAME               default Gam3eyaDb
#   COMPOSE_PROJECT       compose project name (default "gam3eya")
#
# This only creates LOCAL files. A backup that lives on the same machine as the
# database is not a backup: copy $BACKUP_DIR off-host (object storage / another
# server) after it runs - see DISASTER_RECOVERY.md.
set -euo pipefail

: "${MSSQL_SA_PASSWORD:?set MSSQL_SA_PASSWORD}"
BACKUP_DIR="${BACKUP_DIR:-./backups}"
BACKUP_KEEP="${BACKUP_KEEP:-14}"
DB_NAME="${DB_NAME:-Gam3eyaDb}"
PROJECT="${COMPOSE_PROJECT:-gam3eya}"
SQL_CONTAINER="${SQL_CONTAINER:-gam3eya-sqlserver}"

stamp="$(date -u +%Y%m%d-%H%M%S)"
dest="$BACKUP_DIR/$stamp"
mkdir -p "$dest"
chmod 700 "$BACKUP_DIR" "$dest"

echo "==> [1/3] database backup ($DB_NAME)"
docker exec "$SQL_CONTAINER" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b \
  -Q "BACKUP DATABASE [$DB_NAME] TO DISK = N'/var/opt/mssql/backup-$stamp.bak' WITH COMPRESSION, CHECKSUM, INIT, STATS = 10"
docker cp "$SQL_CONTAINER:/var/opt/mssql/backup-$stamp.bak" "$dest/$DB_NAME.bak"
docker exec "$SQL_CONTAINER" rm -f "/var/opt/mssql/backup-$stamp.bak"

archive_volume() {
  local volume="$1" out="$2"
  if docker volume inspect "${PROJECT}_${volume}" >/dev/null 2>&1; then
    docker run --rm -v "${PROJECT}_${volume}:/data:ro" alpine tar -C /data -czf - . > "$dest/$out"
  else
    echo "    (volume ${PROJECT}_${volume} not found - skipped)"
  fi
}

echo "==> [2/3] KYC documents"
archive_volume kyc-uploads kyc-uploads.tar.gz
echo "==> [3/3] avatars"
archive_volume avatar-uploads avatar-uploads.tar.gz

if [[ -n "${BACKUP_PASSPHRASE_FILE:-}" ]]; then
  echo "==> encrypting artifacts"
  for f in "$dest"/*; do
    openssl enc -aes-256-cbc -pbkdf2 -salt -in "$f" -out "$f.enc" -pass "file:$BACKUP_PASSPHRASE_FILE"
    shred -u "$f" 2>/dev/null || rm -f "$f"
  done
else
  echo "WARNING: BACKUP_PASSPHRASE_FILE not set - KYC documents are stored UNENCRYPTED." >&2
fi

( cd "$dest" && sha256sum * > SHA256SUMS )
echo "==> retention: keeping the newest $BACKUP_KEEP sets"
ls -1dt "$BACKUP_DIR"/*/ 2>/dev/null | tail -n +"$((BACKUP_KEEP + 1))" | xargs -r rm -rf

echo "OK: $dest"
