#!/usr/bin/env bash
# Creates infra/.env with random local passwords (if missing) and stores the matching connection strings in
# dotnet user-secrets (UserSecretsId nexora-api-dev, shared by Nexora.Api and Nexora.Tools), plus an ES256 JWT
# signing key. Idempotent.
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

# ES256 signing key for access tokens (AUTH README §2.2), stored on one line with literal \n (env-file friendly).
if ! grep -q '^JWT_SIGNING_KEY_PEM="-----BEGIN' "$ENV_FILE"; then
  pem=$(openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt | awk '{printf "%s\\n", $0}')
  kid="k-$(date -u +%Y%m%d)-$(LC_ALL=C tr -dc 'a-f0-9' </dev/urandom | head -c 8 || true)"
  grep -v '^JWT_SIGNING_KEY_\(KID\|PEM\)=' "$ENV_FILE" > "$ENV_FILE.tmp" || true
  printf 'JWT_SIGNING_KEY_KID=%s\nJWT_SIGNING_KEY_PEM="%s"\n' "$kid" "$pem" >> "$ENV_FILE.tmp"
  mv "$ENV_FILE.tmp" "$ENV_FILE"
  echo "Generated JWT signing key $kid"
fi

set -a; source "$ENV_FILE"; set +a
DB="${POSTGRES_DB:-nexora}"; PORT="${POSTGRES_PORT:-55432}"
API=../backend/src/Nexora.Api
dotnet user-secrets set --project "$API" "ConnectionStrings:App" "Host=localhost;Port=$PORT;Database=$DB;Username=nexora_app;Password=$NEXORA_APP_PASSWORD" >/dev/null
dotnet user-secrets set --project "$API" "ConnectionStrings:System" "Host=localhost;Port=$PORT;Database=$DB;Username=nexora_system;Password=$NEXORA_SYSTEM_PASSWORD" >/dev/null
dotnet user-secrets set --project "$API" "ConnectionStrings:Migrations" "Host=localhost;Port=$PORT;Database=$DB;Username=nexora_owner;Password=$NEXORA_OWNER_PASSWORD" >/dev/null
dotnet user-secrets set --project "$API" "Authentication:Jwt:SigningKeys:0:Kid" "$JWT_SIGNING_KEY_KID" >/dev/null
dotnet user-secrets set --project "$API" "Authentication:Jwt:SigningKeys:0:PrivateKeyPem" "$JWT_SIGNING_KEY_PEM" >/dev/null
echo "Stored connection strings and the JWT signing key in user-secrets (nexora-api-dev)"
