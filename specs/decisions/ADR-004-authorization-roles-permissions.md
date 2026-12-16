# ADR-004 — Autorização por papéis fixos mapeados para permissões

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | AUTHZ-001…003, DISC-000 §6.6, BR-01…03, ARCH-000 §8.1 |

## Contexto
O produto precisa de autorização granular no backend em todos os endpoints, com quatro papéis padrão (Owner, Admin, Manager, Member) e regras contextuais (hierarquia, Manager só nas equipes que lidera). Permissões customizadas por membro foram adiadas (D-006). O prompt pede para evitar um mecanismo genérico prematuro.

## Decisão
1. **Papéis fixos em código** (`Role` enum com nível: Owner 4, Admin 3, Manager 2, Member 1) e **conjunto fechado de permissões** em código (`Permissions.Members.Invite = "members.invite"` etc.). O mapeamento papel → permissões é uma **tabela estática** em `Organizations.Domain`, que é a fonte única da matriz de AUTHZ-001.
2. **Endpoints declaram permissão, não papel:** `.RequirePermission(Permissions.Teams.Manage)`. O `PermissionFilter` resolve o papel do membership (`ITenantContext`) e consulta a matriz.
3. **Regras de recurso** (hierarquia BR-03, último Owner BR-01, Manager → só equipes que lidera) ficam em **authorization handlers resource-based** (`IAuthorizationHandler<TRequirement, TResource>`) invocados pelo handler da aplicação via `IAuthorizationService.AuthorizeAsync(user, resource, requirement)`, ou no domínio quando são invariantes.
4. **Sem tabelas de permissões no R1.** O desenho por permissão permite introduzir `membership_permissions` (concessões extras) no futuro sem tocar endpoints.
5. A resposta de contexto da org inclui `permissions: string[]` efetivas, para a UI (AUTHZ-003); o servidor continua sendo a autoridade.
6. Resultado negado: `403 authz.forbidden` para membro sem permissão; `404` quando o recurso não pertence à org (ADR-003).

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| `[Authorize(Roles=…)]` direto | Trivial | Espalha papéis pelos endpoints; difícil evoluir | Permissões desacoplam |
| RBAC configurável em banco (papéis customizados) | Flexível | Complexidade, UI, migração, testes combinatórios | Sem necessidade real no R1 |
| ABAC/política externa (OPA, Cedar, OpenFGA) | Expressivo | Mais infraestrutura e linguagem nova | Prematuro |
| Papel no JWT | Sem consulta | Papel desatualizado após mudança; multi-org | Resolvido por request (ADR-003) |

## Consequências
- **Positivas:** matriz legível e testável por tabela (teste parametrizado papel × permissão × endpoint); mudança de papel vale no request seguinte.
- **Negativas:** adicionar permissão exige deploy (aceito).
- **Verificar:** teste que percorre todos os endpoints de tenant e confirma metadado de permissão; teste parametrizado da matriz contra AUTHZ-001; testes de hierarquia e do último Owner, inclusive concorrentes.
