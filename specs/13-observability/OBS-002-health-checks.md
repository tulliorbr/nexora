# OBS-002 — Health checks

| Campo | Valor |
|---|---|
| ID | OBS-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M0 |
| Dependências | 15-deployment |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Expor sinais simples de vida e prontidão para o Docker Compose, scripts de smoke test e, futuramente, orquestradores.

## 2. Contexto e escopo
- **Dentro:** `/health/live`, `/health/ready`, healthchecks no Compose, checagem de migrations pendentes.
- **Fora:** página de status pública.

## 3. Atores
Docker Compose, CI (smoke), operador.

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| OBS-002.FR-01 | `GET /health/live` → 200 se o processo responde; não consulta dependências. | MUST |
| OBS-002.FR-02 | `GET /health/ready` → 200 quando: PostgreSQL acessível (consulta trivial com timeout 2 s) **e** não há migrations pendentes; caso contrário 503. | MUST |
| OBS-002.FR-03 | SMTP e coletor OTLP **não** fazem parte do ready (falhas não devem derrubar a aplicação — NFR-AVL-03); aparecem como `Degraded` em `/health/ready?verbose` apenas em Development. | MUST |
| OBS-002.FR-04 | Corpo mínimo (`{"status":"Healthy"}`) fora de Development; detalhe por check só em Development. Nunca expor connection strings, versões de dependências ou mensagens de exceção. | MUST |
| OBS-002.FR-05 | Endpoints anônimos, sem rate limit de autenticação, excluídos dos traces (ou amostrados a 0%) para evitar ruído. | MUST |
| OBS-002.FR-06 | `docker-compose` define `healthcheck` para Postgres (`pg_isready`), API (`/health/ready`) e Mailpit; serviços dependentes usam `depends_on: condition: service_healthy`. | MUST |

## 5. Regras de negócio
—

## 6. NFR relevantes
NFR-AVL-01, NFR-AVL-03, NFR-ENV-01.

## 7. Fluxos
`docker compose up` → Postgres saudável → job de migrations conclui → API sobe → `/health/ready` 200 → SPA disponível.

## 8. Cenários de erro e limites
| Situação | `/health/live` | `/health/ready` |
|---|---|---|
| Postgres parado | 200 | 503 |
| Migration pendente | 200 | 503 |
| SMTP parado | 200 | 200 (Degraded só no verbose dev) |

## 9. Critérios de aceite
- **OBS-002.AC-01** — Com Postgres acessível e migrations aplicadas, `/health/ready` → 200 e `/health/live` → 200.
- **OBS-002.AC-02** — Com Postgres parado (container de teste pausado), `/health/ready` → 503 em ≤ 3 s e `/health/live` → 200.
- **OBS-002.AC-03** — Com uma migration pendente, `/health/ready` → 503.
- **OBS-002.AC-04** — Com SMTP indisponível, `/health/ready` → 200.
- **OBS-002.AC-05** — Fora de Development, o corpo não contém detalhes de checks nem mensagens de exceção.
- **OBS-002.AC-06** — No CI, `docker compose up --wait` conclui com todos os serviços saudáveis (job de smoke).

## 10. Contratos
```
GET /health/live  → 200 {"status":"Healthy"}
GET /health/ready → 200 {"status":"Healthy"} | 503 {"status":"Unhealthy"}
```

## 11. Impacto no modelo de dados
Nenhum.

## 12. Autorização e segurança
Anônimos por natureza; sem informação sensível (FR-04).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Ready/live com Testcontainers (pausar container) | Integração | AC-01–04 |
| Corpo por ambiente | Integração | AC-05 |
| Compose smoke | CI | AC-06 |

## 14. Dependências e riscos
—

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
