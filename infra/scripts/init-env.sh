#!/usr/bin/env bash
# Creates infra/.env with random local passwords (if missing) and stores the matching connection strings in
# dotnet user-secrets (UserSecretsId nexora-api-dev, shared by Nexora.Api and Nexora.Tools). Idempotent.
set -euo pipefail
cd "$(dirname "$0")/.."
ENV_FILE=.env

rand() { LC_ALL=C tr -dc 'A-Za-z0-9' </dev/urandom | head -c 32 || true; }

if [[ ! -f $ENV_FILE ]]; then
  sed -e "s/^POSTGRES_SUPERUSER_PASSWORD=.*/POSTGRES_SUPERUSER_PASSWORD=$(rand)/" \
      -e "s/^NEXORA_OWNER_PASSWORD=.*/NEXORA_OWNER_PASSWORD=$(rand)/" \
      -e "s/^NEXORA_APP_PASSWORD=.*/NEXORA_APP_PASSWORD=$(rand)/" \
      -e "s/^NEXORA_SYSTEM_PASSWORD=.*/NEXORA_SYSTEM_PASSWORD=$(rand)/" \
      -e "s/^DEV_CERT_PASSWORD=.*/DEV_CERT_PASSWORD=$(rand)/" \
      .env.example > "$ENV_FILE"
  echo "Created infra/.env"
else
  echo "infra/.env already exists; keeping it"
fi

set -a; source "$ENV_FILE"; set +a
DB="${POSTGRES_DB:-nexora}"; PORT="${POSTGRES_PORT:-55432}"
API=../backend/src/Nexora.Api
dotnet user-secrets set --project "$API" "ConnectionStrings:App" "Host=localhost;Port=$PORT;Database=$DB;Username=nexora_app;Password=$NEXORA_APP_PASSWORD" >/dev/null
dotnet user-secrets set --project "$API" "ConnectionStrings:System" "Host=localhost;Port=$PORT;Database=$DB;Username=nexora_system;Password=$NEXORA_SYSTEM_PASSWORD" >/dev/null
dotnet user-secrets set --project "$API" "ConnectionStrings:Migrations" "Host=localhost;Port=$PORT;Database=$DB;Username=nexora_owner;Password=$NEXORA_OWNER_PASSWORD" >/dev/null
echo "Stored connection strings in user-secrets (nexora-api-dev)"
