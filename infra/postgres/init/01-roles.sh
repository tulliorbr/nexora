#!/bin/sh
# Creates the Nexora database roles (specs/05-data-model §4.1). Runs once on an empty data directory
# (Compose) and from the integration-test fixture (Testcontainers). None of the roles has BYPASSRLS.
set -eu

: "${NEXORA_OWNER_PASSWORD:?}"
: "${NEXORA_APP_PASSWORD:?}"
: "${NEXORA_SYSTEM_PASSWORD:?}"
DB="${POSTGRES_DB:-nexora}"

psql -v ON_ERROR_STOP=1 --username "${POSTGRES_USER:-postgres}" --dbname "$DB" \
  -v owner_pw="$NEXORA_OWNER_PASSWORD" -v app_pw="$NEXORA_APP_PASSWORD" -v system_pw="$NEXORA_SYSTEM_PASSWORD" \
  -v db="$DB" <<'SQL'
CREATE ROLE nexora_owner  LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS PASSWORD :'owner_pw';
CREATE ROLE nexora_app    LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS PASSWORD :'app_pw';
CREATE ROLE nexora_system LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS PASSWORD :'system_pw';
ALTER DATABASE :"db" OWNER TO nexora_owner;
REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db" TO nexora_app, nexora_system;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
SQL
