# 13 — Observabilidade: visão geral

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADR relacionado (Fase C) | ADR-009 (OpenTelemetry e backends locais) |

## 1. Specs desta área
| ID | Spec | Release | Milestone |
|---|---|---|---|
| [OBS-001](OBS-001-logs-traces-metrics.md) | Logs, traces e métricas | R1 | M0 (base), evolui em cada milestone |
| [OBS-002](OBS-002-health-checks.md) | Health checks | R1 | M0 |
| [OBS-003](OBS-003-sensitive-data-redaction.md) | Redação de dados sensíveis | R1 | M0–M1 |

## 2. Arquitetura local (D-003)
```mermaid
flowchart LR
    API[API ASP.NET Core<br/>OTel SDK] -- OTLP gRPC :4317 --> DASH[.NET Aspire Dashboard<br/>container]
    SPA[SPA] -- traceparent em fetch --> API
    API -- stdout JSON --> CONSOLE[(docker logs)]
    DEV[Desenvolvedor] -- https://localhost:18888 --> DASH
```
- **Aspire Dashboard** (imagem `mcr.microsoft.com/dotnet/aspire-dashboard`) recebe traces, métricas e logs via OTLP, guarda em memória e oferece UI. Gratuito, um container, sem persistência (aceitável localmente).
- Endpoint OTLP configurável (`OTEL_EXPORTER_OTLP_ENDPOINT`); sem coletor configurado, a API continua funcionando (exportador falha silenciosamente com log de aviso único).
- Futuro (deploy opcional): mesmo OTLP para Grafana Cloud Free ou um OpenTelemetry Collector — sem mudança de código.

## 3. Convenções
- Nomes de métricas: `nexora.<módulo>.<objeto>.<ação>` (ex.: `nexora.auth.login.attempts`), unidades conforme convenções semânticas OTel.
- Atributos padrão: `nexora.org_id`, `nexora.user_id` (IDs, nunca e-mails), `http.route` (template, nunca a URL com valores).
- `service.name=nexora-api`, `service.version` = versão do build (commit SHA), `deployment.environment`.
