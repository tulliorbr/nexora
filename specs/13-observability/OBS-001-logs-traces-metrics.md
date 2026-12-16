# OBS-001 — Logs, traces e métricas

| Campo | Valor |
|---|---|
| ID | OBS-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M0 (base) e incrementos por milestone |
| Dependências | OBS-003, 15-deployment (compose com Aspire Dashboard) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Tornar o comportamento da aplicação investigável: cada requisição e cada processamento assíncrono produzem logs, spans e métricas correlacionáveis por `trace_id`.

## 2. Contexto e escopo
- **Dentro:** OpenTelemetry SDK (.NET) para traces/métricas/logs; logs JSON no console; propagação W3C Trace Context (SPA → API → banco → outbox worker); métricas técnicas e de negócio; `traceId` nas respostas de erro.
- **Fora:** RUM/telemetria de frontend (futuro — a SPA apenas propaga `traceparent`), alertas (sem backend de alertas local), dashboards persistentes.

## 3. Atores
Desenvolvedor/operador investigando problemas.

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| OBS-001.FR-01 | Instrumentações: ASP.NET Core, HttpClient, Npgsql (comandos SQL **sem** valores de parâmetros), EF Core (opcional, se não duplicar Npgsql), runtime .NET. | MUST |
| OBS-001.FR-02 | Logs via `ILogger` com exportador OTLP **e** console JSON; cada entrada carrega `trace_id`, `span_id`, nível, categoria, mensagem template e propriedades estruturadas. | MUST |
| OBS-001.FR-03 | Enriquecimento: middleware adiciona `nexora.user_id` e `nexora.org_id` (quando resolvidos) ao span atual e ao escopo de log. | MUST |
| OBS-001.FR-04 | Correlation ID = `trace_id` W3C. A API aceita `traceparent` de entrada (da SPA) e retorna `traceId` em toda `ProblemDetails` e no header `X-Trace-Id` de todas as respostas. | MUST |
| OBS-001.FR-05 | Outbox: ao gravar a mensagem, armazena o `traceparent` corrente; o worker cria um span `outbox.process` com **link** para o trace original. | MUST |
| OBS-001.FR-06 | Jobs em background (retenção, expurgos, retry de webhook) criam spans raiz com nome do job e métricas de duração/itens. | MUST |
| OBS-001.FR-07 | Métricas de negócio/segurança (mínimo R1): `nexora.auth.login.attempts{result}`, `nexora.auth.lockouts`, `nexora.auth.rate_limited{policy}`, `nexora.auth.refresh.reuse`, `nexora.security.cross_tenant_denied`, `nexora.orgs.created`, `nexora.invitations.sent`, `nexora.invitations.accepted`, `nexora.plan.limit_reached{limit}`, `nexora.billing.webhook.received{result}`, `nexora.billing.webhook.rejected{reason}`, `nexora.outbox.pending` (gauge), `nexora.outbox.dead_letter` (gauge), `nexora.audit.retention.deleted`. | MUST |
| OBS-001.FR-08 | Níveis: `Information` para eventos de negócio, `Warning` para falhas esperadas relevantes (limites, assinatura de webhook inválida, cross-tenant), `Error` para falhas inesperadas (com exceção). Requisições 4xx comuns não geram `Error`. | MUST |
| OBS-001.FR-09 | Sampling: 100% em Development/Test; configurável (`parentbased_traceidratio`) para ambientes futuros. | MUST |
| OBS-001.FR-10 | Exceções não tratadas → `ProblemDetails` 500 `internal.error` sem stack trace no corpo (stack só no log). | MUST |

## 5. Regras de negócio
Nenhum dado sensível na telemetria (OBS-003). Atributos de alta cardinalidade (ids) somente em spans/logs, **nunca** como labels de métricas, exceto onde listado (ex.: `policy`, `result`, `limit`, `reason` — enums).

## 6. NFR relevantes
NFR-OBS-01–05.

## 7. Fluxos
SPA envia `traceparent` → API cria span `POST /api/v1/orgs/{orgId}/invitations` → spans filhos Npgsql → grava outbox com `traceparent` → resposta com `X-Trace-Id` → worker processa e cria `outbox.process` ligado ao trace → desenvolvedor busca o `traceId` no Aspire Dashboard e vê tudo.

## 8. Cenários de erro e limites
| Situação | Comportamento |
|---|---|
| Coletor OTLP indisponível | API segue funcionando; aviso único no console |
| `traceparent` malformado | Ignorado; novo trace iniciado |

## 9. Critérios de aceite
- **OBS-001.AC-01** — Dado um request autenticado em rota de org, então o log da requisição contém `trace_id`, `span_id`, `nexora.user_id`, `nexora.org_id` (verificado com provedor de log em memória).
- **OBS-001.AC-02** — Dada uma resposta de erro qualquer, então `traceId` no corpo = header `X-Trace-Id` = `trace_id` dos spans exportados.
- **OBS-001.AC-03** — Dado um request com `traceparent` válido, então o span de servidor tem o mesmo `trace_id`.
- **OBS-001.AC-04** — Um convite criado gera um span `outbox.process` com link para o trace da requisição de origem (exportador em memória).
- **OBS-001.AC-05** — Spans Npgsql não contêm valores de parâmetros SQL.
- **OBS-001.AC-06** — Cada métrica de FR-07 é emitida pelo menos uma vez pela suíte de integração do cenário correspondente (teste de cobertura de métricas).
- **OBS-001.AC-07** — Exceção forçada → 500 `internal.error` sem stack no corpo e com log `Error` contendo a exceção.
- **OBS-001.AC-08** — Com o coletor desligado, a suíte de smoke passa e não há exceções não tratadas.
- **OBS-001.AC-09** — Nenhuma métrica usa id de usuário/org/e-mail como label (teste que inspeciona as séries exportadas).
- **OBS-001.AC-10** — Smoke manual documentado: subir compose, executar o fluxo de convite e encontrar o trace no Aspire Dashboard.

## 10. Contratos
Header `X-Trace-Id` em todas as respostas; `traceId` em `ProblemDetails` (12-api-contracts §3).

## 11. Impacto no modelo de dados
`infra.outbox_messages.traceparent` (texto).

## 12. Autorização e segurança
Aspire Dashboard local exige o token de login que ele gera ao iniciar (padrão da imagem) ou fica restrito a `localhost`; não expor a porta em interfaces externas.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Enriquecimento e correlação | Integração (exportadores em memória) | AC-01–03 |
| Link outbox | Integração | AC-04 |
| SQL sem parâmetros | Integração | AC-05 |
| Cobertura de métricas e cardinalidade | Integração (meta) | AC-06, AC-09 |
| Erro 500 | Integração | AC-07 |
| Coletor ausente | Integração/smoke | AC-08 |
| Dashboard | Manual documentado | AC-10 |

## 14. Dependências e riscos
Ruído de logs com instrumentações verbosas → filtros por categoria configurados.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
