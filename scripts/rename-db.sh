#!/usr/bin/env bash
# Renames the database [moda] to [wayd] in place to preserve your local data after the
# Moda -> Wayd rename. The bash counterpart of rename-localdb.ps1; both run the same
# rename-localdb.sql, which is server-agnostic despite the file name.
#
# Usage, from the repository root:
#   ./scripts/rename-db.sh
#
# Needs sqlcmd on PATH. Defaults match the Development connection string:
#   MSSQL_SERVER (default localhost,$MSSQL_PORT)  MSSQL_PORT (default 1433)
#   MSSQL_USER   (default sa)                     MSSQL_SA_PASSWORD (the Development password)
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
sql_file="$script_dir/rename-localdb.sql"
[[ -f "$sql_file" ]] || { echo "error: SQL script not found: $sql_file" >&2; exit 1; }

port="${MSSQL_PORT:-1433}"
server="${MSSQL_SERVER:-localhost,$port}"
user="${MSSQL_USER:-sa}"
password="${MSSQL_SA_PASSWORD:-Wayd_Dev_P@ssw0rd!}"

echo 'Renaming database [moda] -> [wayd]...'

if ! command -v sqlcmd >/dev/null 2>&1; then
    echo "error: sqlcmd is not on PATH" >&2
    exit 1
fi

sqlcmd -S "$server" -U "$user" -P "$password" -C -b -i "$sql_file"

echo
echo 'Done. If new migrations need to be applied, run:'
echo '  dotnet ef database update --project Wayd.Infrastructure/src/Wayd.Infrastructure.Migrators.MSSQL --startup-project Wayd.Web/src/Wayd.Web.Api'
