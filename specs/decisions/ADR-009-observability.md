# ADR-009 — Observabilidade com OpenTelemetry e backends locais

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | OBS-001…003, NFR-OBS-01…05, ARCH-000 §14 |

## Contexto
Precisamos de traces, métricas e logs correlacionáveis, sem serviços pagos, rodando localmente (D-003), com redação de dados sensíveis.

## Decisão
1. **OpenTelemetry .NET** (`OpenTelemetry.Extensions.Hosting`) com instrumentações ASP.NET Core, HttpClient, Npgsql (traces e métricas nativas do Npgsql), runtime e process; `ActivitySource`/`Meter` `"Nexora"` para handlers, workers e métricas de negócio.
2. **Exportação OTLP** (gRPC `:4317`) para o **.NET Aspire Dashboard standalone** (`mcr.microsoft.com/dotnet/aspire-dashboard`), um único container gratuito que mostra traces, métricas e logs estruturados, no Compose. O Aspire AppHost **não** é usado: a orquestração continua no Docker Compose.
3. **Logs:** `ILogger` com o provider OpenTelemetry (OTLP) + console JSON (`AddJsonConsole`) com `IncludeScopes`; escopo por request com `user_id` e `org_id` (após a resolução de tenant); `trace_id`/`span_id` automáticos.
4. **Redação:** `Microsoft.Extensions.Compliance.Redaction` com classificação de dados (`[PersonalData]`, `[SecretData]`) nos tipos de log; processador de spans que remove headers `cookie`/`authorization`/`set-cookie` e query strings com `token`; e-mails mascarados. Teste automatizado varre a saída (NFR-OBS-04).
5. **Erros:** `traceId` em todo `ProblemDetails` (NFR-OBS-05).
6. **Health checks:** `/health/live` (processo) e `/health/ready` (Postgres alcançável com `nexora_app` + migrations em dia + outbox sem acúmulo anormal), via `AspNetCore.HealthChecks.NpgSql`. Excluídos de traces e de rate limit.
7. **Amostragem:** 100% local; `ParentBased(TraceIdRatio)` configurável.
8. **Alternativa trocável:** `grafana/otel-lgtm` (Grafana + Loki + Tempo + Mimir num container) como perfil opcional do Compose para quem quiser dashboards persistentes. Em deploy futuro: Grafana Cloud Free via OTLP.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Serilog + sinks | Popular | Duplica o que o OTel faz; mais uma dependência | Logs nativos + OTLP bastam |
| Jaeger + Prometheus + Loki separados | Completo | 3+ containers e configuração | Aspire Dashboard cobre o uso local |
| Application Insights / Datadog | Gerenciado | Pago/conta externa | Custo zero |

## Consequências
- **Positivas:** um único container para ver tudo; padrão aberto; a troca de backend é só configuração.
- **Negativas:** o Aspire Dashboard guarda dados em memória (perde ao reiniciar), o que é aceitável localmente.
- **Verificar:** testes com exportadores em memória (spans de HTTP, banco e outbox ligados ao mesmo trace; métricas de negócio incrementadas); varredura de logs sem segredos.
