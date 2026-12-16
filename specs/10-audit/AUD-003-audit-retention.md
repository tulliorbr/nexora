# AUD-003 — Retenção de eventos de auditoria

| Campo | Valor |
|---|---|
| ID | AUD-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M7 |
| Dependências | AUD-001, BIL-001 (limite `auditRetentionDays`), PRIV-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Manter eventos de auditoria apenas pelo tempo definido pelo plano (minimização, NFR-PRIV-02) e controlar o crescimento da tabela.

## 2. Contexto e escopo
- **Dentro:** job diário de expurgo, retenção por plano, retenção de eventos `scope=user`, anonimização de IP, comportamento em upgrade/downgrade e exclusão de org.
- **Fora:** arquivamento frio/exportação antes do expurgo (futuro), retenção customizada por org (futuro).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Sistema (job) | Executa com o role `nexora_system` |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUD-003.FR-01 | Retenção de eventos de org = `auditRetentionDays` do plano **atual** da org (Free 30, Paid 365; valores em tabela, BIL-001). | MUST |
| AUD-003.FR-02 | Eventos `scope=user` retidos por 365 dias, independentemente de plano. | MUST |
| AUD-003.FR-03 | IP dos eventos é anonimizado (zerar último octeto IPv4 / últimos 80 bits IPv6) após 90 dias, mesmo que o evento seja retido por mais tempo. | MUST |
| AUD-003.FR-04 | Job diário (horário configurável, padrão 03:00 UTC) apaga em lotes (ex.: 5.000 linhas por transação) para não bloquear a tabela; idempotente e retomável. | MUST |
| AUD-003.FR-05 | **Downgrade** Paid → Free: aplica a nova retenção somente após **30 dias de carência** a partir da data do downgrade (permite exportar/recontratar). Durante a carência, a consulta continua mostrando o histórico completo. | MUST |
| AUD-003.FR-06 | **Upgrade** Free → Paid: a retenção maior vale daí em diante; eventos já expurgados não voltam. | MUST |
| AUD-003.FR-07 | Org `Deleted` (TEN-005): eventos da org são apagados no expurgo final da org, exceto o evento `org.deleted`, mantido por 365 dias com metadados mínimos (prestação de contas). | MUST |
| AUD-003.FR-08 | O job registra métricas (`nexora.audit.retention.deleted`, duração) e log de resumo; não gera eventos de auditoria por linha apagada. | MUST |

## 5. Regras de negócio
- A janela de retenção efetiva da org é exposta na API de consulta (`retentionDays`) para a UI informar (AUD-002.FR-09).
- **Premissa AUD-003.P-01:** o particionamento mensal da tabela fica adiado; o expurgo por `DELETE` em lotes com índice em `occurred_at` é suficiente para o volume de R1. Reavaliar se a tabela passar de 50 milhões de linhas.

## 6. NFR relevantes
NFR-PRIV-02, NFR-PERF-01, NFR-ENV-04 (relógio injetável).

## 7. Fluxos
Job → para cada org (em páginas), calcula `cutoff = now - retentionEfetiva` → `DELETE ... WHERE organization_id = ? AND occurred_at < cutoff` em lotes → anonimiza IPs com mais de 90 dias → eventos `scope=user` com mais de 365 dias → métricas.

## 8. Cenários de erro e limites
| Situação | Comportamento |
|---|---|
| Job interrompido no meio | Próxima execução continua (idempotente) |
| Duas instâncias do job simultâneas | Lock consultivo no PostgreSQL (`pg_try_advisory_lock`); a segunda sai sem fazer nada |
| Plano da org inexistente/corrompido | Usa a retenção **maior** (365) e loga erro — nunca apaga por engano |

## 9. Critérios de aceite
- **AUD-003.AC-01** — Dada org Free com eventos de 29 e 31 dias, quando o job roda, então só o de 31 dias é apagado.
- **AUD-003.AC-02** — Dada org Paid com eventos de 364 e 366 dias, então só o de 366 é apagado.
- **AUD-003.AC-03** — Dada org que fez downgrade há 10 dias com eventos de 200 dias, então nada é apagado; aos 30 dias + 1 de carência, os eventos com mais de 30 dias são apagados.
- **AUD-003.AC-04** — Dado evento de 100 dias em org Paid, então o evento permanece e seu IP é anonimizado.
- **AUD-003.AC-05** — Dados eventos `scope=user` de 300 e 400 dias, então só o de 400 é apagado.
- **AUD-003.AC-06** — Dadas duas execuções simultâneas, então apenas uma processa (lock) e nenhuma falha.
- **AUD-003.AC-07** — Dada org expurgada (TEN-005), então só resta `org.deleted`.
- **AUD-003.AC-08** — O role da aplicação não consegue executar o DELETE de retenção (somente `nexora_system`).

## 10. Contratos
Sem endpoint público. `retentionDays` exposto em `GET /api/v1/orgs/{orgId}/audit-events` (cabeçalho de lista: campo `retentionDays` no envelope — ver 12-api-contracts) e em `GET /api/v1/orgs/{orgId}/plan` (BIL-001).

## 11. Impacto no modelo de dados
`billing.subscriptions.downgraded_at` (ou equivalente em histórico de plano, BIL-001) para calcular a carência. Índice `(occurred_at)` para eventos `scope=user`.

## 12. Autorização e segurança
Job roda com role dedicado; o role da aplicação não tem DELETE em auditoria (AUD-001.FR-05).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Cálculo da retenção efetiva (plano, carência, padrão seguro) | Unit | FR-01, FR-05, §8 |
| Anonimização de IP v4/v6 | Unit | FR-03 |
| Job com `TimeProvider` falso e dados semeados | Integração | AC-01–05, AC-07 |
| Lock consultivo | Integração (paralelo) | AC-06 |
| Grants | Integração | AC-08 |

## 14. Dependências e riscos
Risco de apagar dados por bug de cálculo → padrão seguro (retenção maior), testes de borda e métrica do volume apagado por execução.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
