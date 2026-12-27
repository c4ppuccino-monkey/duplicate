#!/usr/bin/env bash
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."

demo_dir="$HOME/.local/share/duplicate-finder-demo"
password_file="$demo_dir/sql-password"
container=duplicate-finder-demo-sql-1
database=DuplicateFinderDemo
unset MSSQL_SA_PASSWORD

case ${1:-} in
  setup)
    # Use the container's administrator credentials only for initial setup.
    admin_sql() {
      docker exec -i "$container" sh -c '
        SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -d DuplicateFinderDemo'
    }
    if [[ -e "$password_file" || -L "$password_file" ]]; then
      echo "A demo password file already exists. Use the run command if setup is complete." >&2
      exit 1
    fi
    admin_sql <<'SQL'
IF OBJECT_ID(N'dbo.Documents', N'U') IS NULL
    THROW 50001, 'Apply the Documents migration first.', 1;
IF SUSER_ID(N'dups_demo') IS NOT NULL OR USER_ID(N'dups_demo') IS NOT NULL
    THROW 50002, 'The demo login or database user already exists.', 1;
GO
SQL
    mkdir -p "$demo_dir/archive"
    key=$(openssl rand -hex 24)
    password="Df!$key"
    (set -C; printf '%s\n' "$password" > "$password_file")
    admin_sql <<SQL
CREATE LOGIN [dups_demo] WITH PASSWORD = '$password', DEFAULT_DATABASE = [DuplicateFinderDemo];
GO
CREATE USER [dups_demo] FOR LOGIN [dups_demo];
GRANT SELECT, INSERT ON OBJECT::dbo.Documents TO [dups_demo];
GO
SQL
    # Check an actual login without passing the password as a command argument.
    printf '%s\n' "$password" | docker exec -i "$container" sh -c '
      IFS= read -r SQLCMDPASSWORD
      export SQLCMDPASSWORD
      /opt/mssql-tools18/bin/sqlcmd -S localhost -U dups_demo -C -b -d DuplicateFinderDemo -Q "SELECT COUNT(*) AS DocumentCount FROM dbo.Documents;"'
    echo "Demo login verified. Run bash scripts/demo-db.sh run to launch the API."
    ;;
  run)
    if [[ ! -f "$password_file" || ! -d "$demo_dir/archive" ]]; then
      echo "Missing demo credentials or archive directory. Complete setup first." >&2
      exit 1
    fi
    password=$(<"$password_file")
    [[ "$password" =~ ^Df![0-9a-f]{48}$ ]] || { echo "Invalid demo password file." >&2; exit 1; }
    export Archive__Root="$demo_dir/archive"
    export ConnectionStrings__ArchiveDb="Server=127.0.0.1,14333;Database=$database;User Id=dups_demo;Password=$password;Encrypt=True;TrustServerCertificate=True"
    export DOTNET_ROOT=/usr/lib/dotnet
    exec /usr/bin/dotnet run --project backend/DuplicateFinder.Api
    ;;
  *)
    echo "Usage: bash scripts/demo-db.sh setup|run" >&2
    exit 2
    ;;
esac
