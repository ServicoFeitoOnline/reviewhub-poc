#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

fail() {
    printf 'ReviewHub — %s\n' "$1" >&2
    exit 1
}

command -v brew >/dev/null || fail 'Instale o Homebrew conforme docs/mac.md.'
brew_root=$(brew --prefix)
export PATH="$brew_root/opt/node@24/bin:$PATH"
pg_bin="$brew_root/opt/postgresql@17/bin"
[[ -x "$pg_bin/pg_ctl" ]] || fail 'Execute brew install postgresql@17.'
command -v npm >/dev/null || fail 'Execute brew install node@24.'
dotnet --list-sdks | grep -q '^10\.' || fail 'Instale o SDK .NET 10 conforme docs/mac.md.'

home="$HOME/Library/Application Support/ReviewHub"
cluster="$home/postgres17"
database="reviewhub_local"
if "$pg_bin/pg_ctl" -D "$cluster" status >/dev/null 2>&1; then
    fail 'O PostgreSQL do ReviewHub já está ativo. Encerre a execução anterior antes de continuar.'
fi

npm ci --prefix web
npm run build --prefix web
dotnet restore ReviewHub.sln --source https://api.nuget.org/v3/index.json

# Cada execução usa um socket privado e os mesmos dados persistentes.
umask 077
mkdir -p "$home"
unset PGHOSTADDR PGSERVICE
export PGUSER
PGUSER=$(id -un)
export PGPORT=5432
if [[ ! -f "$cluster/PG_VERSION" ]]; then
    "$pg_bin/initdb" -D "$cluster" -U "$PGUSER" --encoding=UTF8 --locale=C \
        --auth-local=peer --auth-host=reject
fi

export PGHOST
PGHOST=$(mktemp -d /tmp/reviewhub.XXXXXXXX)
started=false
stop_database() {
    if [[ "$started" == true ]]; then
        "$pg_bin/pg_ctl" -D "$cluster" -m fast -w stop
    fi
    rmdir "$PGHOST"
}
trap stop_database EXIT

"$pg_bin/pg_ctl" -D "$cluster" -l "$home/postgres.log" -w \
    -o "-c listen_addresses='' -k '$PGHOST' -p $PGPORT" start \
    || fail "Não foi possível iniciar o PostgreSQL. Consulte $home/postgres.log."
started=true

exists=$("$pg_bin/psql" -X -At -d postgres -v ON_ERROR_STOP=1 \
    -c "SELECT 1 FROM pg_database WHERE datname = '$database'")
if [[ -z "$exists" ]]; then
    "$pg_bin/createdb" "$database"
fi

export ConnectionStrings__ReviewHub="Host=$PGHOST;Port=$PGPORT;Database=$database;Username=$PGUSER"
export DOTNET_ENVIRONMENT=Development
dotnet run --project api --no-restore --launch-profile ReviewHub
