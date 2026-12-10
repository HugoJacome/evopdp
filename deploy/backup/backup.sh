#!/bin/sh
# Daily encrypted pg_dump (RNF-02). Keeps RETENTION_DAYS days on the VPS; copy /backups off the server as well.
set -eu
command -v openssl >/dev/null 2>&1 || apk add --no-cache openssl >/dev/null
while true; do
  stamp=$(date -u +%Y%m%dT%H%M%SZ)
  pg_dump --format=custom | openssl enc -aes-256-cbc -pbkdf2 -salt -pass env:BACKUP_PASSPHRASE -out "/backups/evopdp-$stamp.dump.enc"
  find /backups -name 'evopdp-*.dump.enc' -mtime +"${RETENTION_DAYS}" -delete
  echo "backup ok $stamp"
  sleep 86400
done
