# ADR-003 — Estratégia de multi-tenancy

| Campo | Valor |
|---|---|
| Status | Proposta (RLS no R1 confirmado em D-002) |
| Data | 2026-12-15 |
| Specs relacionadas | TEN-002, DATA-000 §4, ARCH-000 §8 e §12.3, NFR-SEC-01 |

## Contexto
Muitas organizações (inclusive Free), custo zero, um único PostgreSQL. Vazamento entre tenants é o risco mais grave do produto (R-01). O dono do produto decidiu ter RLS já no R1 (D-002).

## Decisão
1. **Banco e schema compartilhados**, coluna `organization_id` em toda tabela de tenant.
2. **Camada 1 — aplicação:** `ITenantContext` resolvido por request a partir de `/api/v1/orgs/{orgId}` **e** do membership do `sub` autenticado; EF Core **global query filters** em toda entidade `ITenantScoped`; `SaveChanges` preenche/valida `organization_id`; teste de arquitetura falha se uma entidade tenant-scoped não tiver filtro. O uso de `IgnoreQueryFilters()` é proibido fora de uma lista explícita (teste).
3. **Camada 2 — PostgreSQL RLS:** `ENABLE` + `FORCE ROW LEVEL SECURITY` nas tabelas de tenant; policies baseadas em `app.org_id`/`app.user_id` definidos com `set_config(..., true)` **dentro da transação** do request; falha fechada sem GUC.
4. **Roles sem BYPASSRLS:** `nexora_owner` (migrations), `nexora_app` (requests), `nexora_system` (workers/webhooks). O acesso amplo do owner e do system existe por **policies explícitas por role** (`owner_all`, `system_all`), não por atributo de bypass. Um teste garante que nenhum role tem `BYPASSRLS`.
5. **Caminhos cross-tenant enumerados** (DATA-000 §4.4): leitura das próprias memberships por `app.user_id`; criação de org definindo `app.org_id` com o novo id; aceite de convite via função **SECURITY DEFINER** `orgs.resolve_invitation(hash)` que retorna só ids; workers e webhooks via `nexora_system`, com uso restrito por teste de arquitetura.
6. **FKs compostas** `(organization_id, id)` entre tabelas de tenant para impedir vínculos entre orgs no próprio banco.
7. **404** para recurso inexistente ou de outra org.
8. Org na **rota**, não no token (troca de org sem reemitir token; várias abas em orgs diferentes).

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Só aplicação | Simples, portátil | Um bug ou `IgnoreQueryFilters` vaza dados | D-002: defesa em profundidade |
| Schema por tenant | Isolamento forte | N migrations, não escala para muitos Free | Operação |
| Banco por tenant | Isolamento máximo | Custo/operação | Incompatível com custo zero |
| Role com `BYPASSRLS` para jobs | Simples | Bypass amplo e invisível | Policies explícitas por role são auditáveis |
| GUC por sessão (`set_config(..., false)`) | Não exige transação | Vaza entre requests via pool | `SET LOCAL` + transação por request |
| Org como claim do token | Menos consultas | Reemissão na troca, abas conflitantes, claim velha após remoção | Membership resolvido por request |

## Consequências
- **Positivas:** vazamento exige falha simultânea em duas camadas independentes; testável com o filtro da aplicação desligado.
- **Negativas:** transação obrigatória por request (inclusive leituras); policies e funções em SQL bruto nas migrations; cuidado com subconsultas em policies (performance e recursão); uma consulta extra de membership por request (indexada).
- **Verificar:** suíte de isolamento por endpoint (cada endpoint de tenant testado com usuário de outra org → 404); testes de RLS diretos em SQL como `nexora_app`; teste de vazamento de GUC no pool sob concorrência; catálogo (`relrowsecurity`, `relforcerowsecurity`, `rolbypassrls`).
