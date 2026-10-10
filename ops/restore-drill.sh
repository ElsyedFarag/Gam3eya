#!/usr/bin/env bash
# Restore drill: proves a backup can ACTUALLY be restored, and measures how long
# it takes. Restores the backup into a throwaway SQL Server container (never
# touches production), then checks:
#   1. RESTORE VERIFYONLY ... WITH CHECKSUM   - the file is readable & uncorrupted
#   2. RESTORE DATABASE                        - it really restores
#   3. DBCC CHECKDB                            - the restored database is consistent
#   4. ops/sql/integrity-checks.sql            - the MONEY adds up (wallets vs ledger, ...)
# and writes a report to ops/drill-reports/ (keep these - they are your evidence).
#
# Usage:
#   ops/restore-drill.sh backups/20260101-020000/Gam3eyaDb.bak
#   ops/restore-drill.sh backups/20260101-020000/Gam3eyaDb.bak.enc /path/to/passphrase
#
# Exit codes: 0 = all good | 1 = could not restore / corrupt | 2 = restored, but
# money-integrity violations found (investigate before trusting this backup).
set -euo pipefail

BACKUP_FILE="${1:?usage: restore-drill.sh <backup.bak|backup.bak.enc> [passphrase-file]}"
PASSPHRASE_FILE="${2:-}"
IMAGE="${SQL_IMAGE:-mcr.microsoft.com/mssql/server:2022-latest}"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
NAME="gam3eya-drill-$$"
SA_PASSWORD="Drill-$(openssl rand -hex 12)!Aa1"
WORK="$(mktemp -d)"
REPORT_DIR="$HERE/drill-reports"
STAMP="$(date -u +%Y%m%d-%H%M%S)"
REPORT="$REPORT_DIR/$STAMP.md"
mkdir -p "$REPORT_DIR"

cleanup() {
  docker rm -f "$NAME" >/dev/null 2>&1 || true
  rm -rf "$WORK"
}
trap cleanup EXIT

sql() { docker exec "$NAME" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C -b "$@"; }
log() { echo "[$(date -u +%H:%M:%S)] $*"; }
fail() { echo "FAILED: $*" >&2; write_report "FAILED" "$*"; exit 1; }

started=$(date +%s)
STEPS=""
write_report() {
  local verdict="$1" detail="$2"
  {
    echo "# Restore drill - $STAMP"
    echo
    echo "- **Verdict:** $verdict"
    echo "- **Backup:** \`$BACKUP_FILE\` ($(du -h "$BACKUP_FILE" | cut -f1))"
    echo "- **Backup file date:** $(date -u -r "$BACKUP_FILE" +%Y-%m-%dT%H:%MZ 2>/dev/null || echo unknown)"
    echo "- **Total drill time (≈ your RTO floor for the DATABASE alone):** $(( $(date +%s) - started )) s"
    echo
    echo "$detail"
    echo
    echo "$STEPS"
  } > "$REPORT"
  echo "Report: $REPORT"
}

# --- prepare the file (decrypt if needed) -------------------------------------
if [[ "$BACKUP_FILE" == *.enc ]]; then
  [[ -n "$PASSPHRASE_FILE" ]] || fail "encrypted backup needs a passphrase file as 2nd argument"
  log "decrypting"
  openssl enc -d -aes-256-cbc -pbkdf2 -in "$BACKUP_FILE" -out "$WORK/drill.bak" -pass "file:$PASSPHRASE_FILE" \
    || fail "decryption failed (wrong passphrase or corrupt file)"
else
  cp "$BACKUP_FILE" "$WORK/drill.bak"
fi
[[ -s "$WORK/drill.bak" ]] || fail "backup file is empty"

# --- throwaway SQL Server -------------------------------------------------------
log "starting throwaway SQL Server ($IMAGE)"
docker run -d --name "$NAME" -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$SA_PASSWORD" "$IMAGE" >/dev/null
for i in $(seq 1 60); do
  if sql -Q "SELECT 1" >/dev/null 2>&1; then break; fi
  [[ $i -eq 60 ]] && fail "throwaway SQL Server did not start within 2 minutes"
  sleep 2
done
docker cp "$WORK/drill.bak" "$NAME:/var/opt/mssql/drill.bak"
docker cp "$HERE/sql/integrity-checks.sql" "$NAME:/var/opt/mssql/integrity-checks.sql"

# --- 1. verify ----------------------------------------------------------------
log "1/4 RESTORE VERIFYONLY"
sql -Q "RESTORE VERIFYONLY FROM DISK = N'/var/opt/mssql/drill.bak' WITH CHECKSUM" \
  || fail "RESTORE VERIFYONLY failed - the backup file is corrupt or unreadable"
STEPS+=$'- [x] RESTORE VERIFYONLY (checksums valid)\n'

# --- 2. restore -----------------------------------------------------------------
log "2/4 RESTORE DATABASE"
MOVES=""
while IFS='|' read -r logical _physical type _rest; do
  logical="$(echo "$logical" | xargs)"; type="$(echo "$type" | xargs)"
  case "$type" in
    D) MOVES+=", MOVE N'$logical' TO N'/var/opt/mssql/data/drill_${logical}.mdf'" ;;
    L) MOVES+=", MOVE N'$logical' TO N'/var/opt/mssql/data/drill_${logical}.ldf'" ;;
  esac
done < <(sql -h -1 -W -s '|' -Q "SET NOCOUNT ON; RESTORE FILELISTONLY FROM DISK = N'/var/opt/mssql/drill.bak'" | grep '|' || true)
[[ -n "$MOVES" ]] || fail "could not read the backup's file list"
sql -Q "RESTORE DATABASE [DrillDb] FROM DISK = N'/var/opt/mssql/drill.bak' WITH REPLACE, STATS = 20 $MOVES" \
  || fail "RESTORE DATABASE failed"
STEPS+=$'- [x] RESTORE DATABASE succeeded\n'

# --- 3. consistency ---------------------------------------------------------------
log "3/4 DBCC CHECKDB"
sql -d DrillDb -Q "DBCC CHECKDB (N'DrillDb') WITH NO_INFOMSGS, ALL_ERRORMSGS" \
  || fail "DBCC CHECKDB reported corruption in the restored database"
STEPS+=$'- [x] DBCC CHECKDB clean\n'

# --- 4. money integrity -------------------------------------------------------------
log "4/4 financial integrity checks"
OUT="$(sql -d DrillDb -h -1 -W -s '|' -i /var/opt/mssql/integrity-checks.sql || true)"
echo "$OUT"
FAILED="$(grep -o 'INTEGRITY_FAILED_CHECKS=[0-9]*' <<<"$OUT" | cut -d= -f2 || echo "")"
[[ -n "$FAILED" ]] || fail "integrity checks did not complete"
DETAIL=$'```\n'"$OUT"$'\n```'

if [[ "$FAILED" != "0" ]]; then
  STEPS+=$'- [ ] Integrity checks: '"$FAILED"$' check(s) FAILED - see output above\n'
  write_report "RESTORED, BUT MONEY INTEGRITY CHECKS FAILED" "$DETAIL"
  exit 2
fi
STEPS+=$'- [x] Integrity checks: all pass (wallets match ledger, no negative balances, withdrawals/refunds consistent)\n'
write_report "PASS" "$DETAIL"
log "PASS"
