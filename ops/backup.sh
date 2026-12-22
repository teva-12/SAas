#!/usr/bin/env bash
# Nightly database backup for the single-server stack. Run from the repository root (cron example in docs/DEPLOYMENT.md).
# Backups land in the db container's volume under /var/opt/mssql/backups AND are copied to ./backups on the host.
# Copy ./backups off the server too (object storage or another machine): a backup on the same disk is not a backup.
set -euo pipefail
stamp=$(date +%Y%m%d-%H%M%S)
file="FashionPlatform-${stamp}.bak"
docker compose -f docker-compose.staging.yml exec -T db bash -c \
  "mkdir -p /var/opt/mssql/backups && /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P \"\$MSSQL_SA_PASSWORD\" \
   -Q \"BACKUP DATABASE [FashionPlatform] TO DISK = N'/var/opt/mssql/backups/${file}' WITH COMPRESSION, CHECKSUM, INIT\""
mkdir -p backups
docker compose -f docker-compose.staging.yml cp "db:/var/opt/mssql/backups/${file}" "backups/${file}"
# keep the last 14 local copies
ls -1t backups/*.bak 2>/dev/null | tail -n +15 | xargs -r rm --
echo "Backup written: backups/${file}"
