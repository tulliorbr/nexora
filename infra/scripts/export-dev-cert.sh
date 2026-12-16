#!/usr/bin/env bash
# Exports the trusted ASP.NET Core development certificate for the Vite dev server (PEM + key) and the
# Compose `full` profile (PFX). Run `dotnet dev-certs https --trust` once first.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p certs
set -a; [[ -f .env ]] && source .env; set +a
dotnet dev-certs https --export-path certs/nexora-dev.pem --format Pem --no-password
dotnet dev-certs https --export-path certs/nexora-dev.pfx --password "${DEV_CERT_PASSWORD:?run init-env.sh first}"
echo "Certificates written to infra/certs (gitignored)"
