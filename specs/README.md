# Nexora — Especificações

Projeto conduzido com **Spec-Driven Development**: nenhuma funcionalidade é implementada antes de sua spec e critérios de aceite estarem aprovados.

- Templates: [spec](_templates/feature-spec.md) · [ADR](_templates/adr.md)
- Decisões e mudanças de escopo: [`decisions/decision-log.md`](decisions/decision-log.md) (D-001…D-025)
- Rastreabilidade: [`traceability.md`](traceability.md)
- Plano e backlog: [`plan/README.md`](plan/README.md) · [`plan/backlog.md`](plan/backlog.md)

## Status das fases

| Fase | Status |
|---|---|
| A — Discovery | ✅ Aprovada (D-001) |
| B — Specs | 🟡 Escrita completa — aguardando validação final do dono do produto |
| C — Arquitetura | 🟡 Escrita completa — aguardando validação final |
| D — Plano | 🟡 Escrita completa — aguardando validação final |
| E — Fundação | 🟡 M0 implementado (T-0.1–T-0.12) — aguardando validação |
| F — Implementação | 🟡 M1 (identidade básica, T-1.1–T-1.10) implementado — aguardando validação |
| G — Verificação | ⏸️ |
| H — Release (local; deploy opcional, D-003) | ⏸️ |

## Índice

### Produto e requisitos
| ID | Documento | Status |
|---|---|---|
| DISC-000 | [Discovery](00-discovery/discovery.md) | Aprovado (histórico) |
| PROD-000 | [Visão de produto](00-product-overview/README.md) | Em revisão |
| FLOW-000 | [Personas, jornadas e estados](01-personas-and-flows/README.md) | Em revisão |
| REQ-000 | [Requisitos funcionais e regras de negócio](02-functional-requirements/README.md) | Em revisão |
| NFR-000 | [Requisitos não funcionais](03-non-functional-requirements/README.md) | Em revisão |

### Arquitetura (Fase C)
| ID | Documento | Status |
|---|---|---|
| ARCH-000 | [Arquitetura (C4, módulos, pipeline, layout do repo)](04-architecture/README.md) | Em revisão |
| DATA-000 | [Modelo de dados, RLS e migrations](05-data-model/README.md) | Em revisão |
| ADR-001 | [Monólito modular](decisions/ADR-001-modular-monolith.md) | Proposta |
| ADR-002 | [Modelo de autenticação](decisions/ADR-002-authentication-model.md) | Proposta |
| ADR-003 | [Multi-tenancy (filtros + RLS)](decisions/ADR-003-multi-tenancy.md) | Proposta |
| ADR-004 | [Autorização por papéis → permissões](decisions/ADR-004-authorization-roles-permissions.md) | Proposta |
| ADR-005 | [Mesma origem e CSRF](decisions/ADR-005-same-origin-csrf.md) | Proposta |
| ADR-006 | [Componentes e roteador do frontend](decisions/ADR-006-frontend-ui-and-routing.md) | Proposta |
| ADR-007 | [Outbox transacional](decisions/ADR-007-transactional-outbox.md) | Proposta |
| ADR-008 | [Abstração de pagamento](decisions/ADR-008-payment-abstraction.md) | Proposta |
| ADR-009 | [Observabilidade](decisions/ADR-009-observability.md) | Proposta |
| ADR-010 | [Cliente TS gerado do OpenAPI](decisions/ADR-010-openapi-ts-client.md) | Proposta |

### Funcionalidades (Fase B)
| Área | Specs |
|---|---|
| [Autenticação](06-authentication/README.md) | [AUTH-001](06-authentication/AUTH-001-signup.md) cadastro · [AUTH-002](06-authentication/AUTH-002-email-verification.md) verificação · [AUTH-003](06-authentication/AUTH-003-login-logout.md) login/logout · [AUTH-004](06-authentication/AUTH-004-password-recovery.md) senha · [AUTH-005](06-authentication/AUTH-005-google-login.md) Google · [AUTH-006](06-authentication/AUTH-006-sessions-and-refresh.md) sessões/refresh · [AUTH-007](06-authentication/AUTH-007-abuse-protection.md) anti-abuso · [AUTH-008](06-authentication/AUTH-008-devices.md) dispositivos · [AUTH-009](06-authentication/AUTH-009-passkeys-future.md) passkeys (futuro) · [AUTH-010](06-authentication/AUTH-010-reauthentication.md) reautenticação |
| [Tenancy](07-tenancy/README.md) | [TEN-001](07-tenancy/TEN-001-create-organization.md) criar org · [TEN-002](07-tenancy/TEN-002-tenant-resolution-and-isolation.md) isolamento · [TEN-003](07-tenancy/TEN-003-switch-active-organization.md) trocar org · [TEN-004](07-tenancy/TEN-004-organization-settings.md) configurações · [TEN-005](07-tenancy/TEN-005-organization-deletion.md) exclusão |
| [Membros e equipes](08-members-and-teams/README.md) | [MEM-001](08-members-and-teams/MEM-001-invitations.md) convites · [MEM-002](08-members-and-teams/MEM-002-accept-invitation.md) aceite · [MEM-003](08-members-and-teams/MEM-003-manage-members.md) gestão · [MEM-004](08-members-and-teams/MEM-004-owner-invariant-and-transfer.md) último Owner · [MEM-005](08-members-and-teams/MEM-005-leave-organization.md) sair · [TEAM-001](08-members-and-teams/TEAM-001-teams.md) equipes · [TEAM-002](08-members-and-teams/TEAM-002-team-members.md) membros de equipe |
| [Autorização](09-authorization/README.md) | [AUTHZ-001](09-authorization/AUTHZ-001-roles-and-permission-matrix.md) matriz · [AUTHZ-002](09-authorization/AUTHZ-002-backend-enforcement.md) backend · [AUTHZ-003](09-authorization/AUTHZ-003-conditional-ui.md) UI |
| [Auditoria](10-audit/README.md) | [AUD-001](10-audit/AUD-001-audit-recording.md) gravação · [AUD-002](10-audit/AUD-002-audit-query.md) consulta · [AUD-003](10-audit/AUD-003-audit-retention.md) retenção |
| [Planos e billing](11-plans-and-billing/README.md) | [BIL-001](11-plans-and-billing/BIL-001-plans-and-limits.md) limites · [BIL-002](11-plans-and-billing/BIL-002-payment-provider-abstraction.md) abstração · [BIL-003](11-plans-and-billing/BIL-003-webhooks.md) webhooks · [BIL-004](11-plans-and-billing/BIL-004-dev-payment-adapter.md) adaptador dev |
| [Privacidade/LGPD](16-privacy-lgpd/README.md) | [PRIV-001](16-privacy-lgpd/PRIV-001-personal-data-inventory.md) inventário · [PRIV-002](16-privacy-lgpd/PRIV-002-data-export.md) exportação · [PRIV-003](16-privacy-lgpd/PRIV-003-account-deletion.md) exclusão de conta |
| [Observabilidade](13-observability/README.md) | [OBS-001](13-observability/OBS-001-logs-traces-metrics.md) telemetria · [OBS-002](13-observability/OBS-002-health-checks.md) health · [OBS-003](13-observability/OBS-003-sensitive-data-redaction.md) redação |

### Transversais
| ID | Documento | Status |
|---|---|---|
| API-000 | [Contratos REST e catálogo de erros](12-api-contracts/README.md) | Em revisão |
| TEST-000 | [Estratégia de testes](14-testing/README.md) | Em revisão |
| DEP-000 | [Ambiente local, CI e deploy](15-deployment/README.md) | Em revisão |
| UX-001…004 | [UI/UX](17-ui-ux/README.md) | Em revisão |
| PLAN-000 | [Plano e backlog](plan/README.md) | Em revisão |
