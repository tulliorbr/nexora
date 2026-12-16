# AUTHZ-002 — Aplicação da autorização no backend

| Campo | Valor |
|---|---|
| ID | AUTHZ-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M3 (infraestrutura), M5 (cobertura completa) |
| Dependências | AUTHZ-001, TEN-002, AUTH-006 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Garantir que toda operação seja autorizada no servidor, de forma declarativa, uniforme e verificável por testes, sem depender da UI.

## 2. Contexto e escopo
- **Dentro:** classes de endpoint, políticas por permissão, handlers resource-based (nível do alvo, escopo de líder), política de fallback, regras 401/403/404/409, testes de cobertura e da matriz.
- **Fora:** conteúdo da matriz (AUTHZ-001); resolução de tenant (TEN-002).

## 3. Atores e pré-condições
Qualquer chamador da API.

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTHZ-002.FR-01 | Endpoints de tenant declaram a permissão com um helper (`.RequirePermission(Permission.MembersInvite)`), que registra metadado e política `perm:<nome>` via `IAuthorizationPolicyProvider` próprio. | MUST |
| AUTHZ-002.FR-02 | `PermissionAuthorizationHandler` avalia a permissão contra o papel do `ITenantContext` (TEN-002) usando o mapa de AUTHZ-001; **não** relê o papel do token (o token não tem papel). | MUST |
| AUTHZ-002.FR-03 | Endpoints de usuário usam `.RequireUserScope()` (autenticado; o handler consulta sempre filtrando por `sub`). Endpoints anônimos usam `.AllowAnonymousWithReason("…")`, que registra a justificativa como metadado. | MUST |
| AUTHZ-002.FR-04 | **Regras contextuais** via `IAuthorizationService.AuthorizeAsync(user, resource, requirement)` no handler de aplicação: `MemberRankRequirement` (alvo de nível inferior, papel atribuído ≤ ator, Owner exige `members.manage_owners`), `TeamLeadScopeRequirement` (ator líder da equipe alvo; alvo não líder), `NotSelfRequirement`. | MUST |
| AUTHZ-002.FR-05 | Política de fallback: usuário autenticado obrigatório; requests sem endpoint correspondente → 404. | MUST |
| AUTHZ-002.FR-06 | **Verificação na inicialização (ambientes Development/Test) e em teste automatizado:** todo endpoint do `EndpointDataSource` tem exatamente uma classe (anônimo com justificativa, usuário ou tenant com permissão); endpoints com `{orgId}` são obrigatoriamente de classe tenant. Violação → falha de startup em dev e teste vermelho no CI. | MUST |
| AUTHZ-002.FR-07 | Regras de status (README §3): sem membership/recurso de outra org → 404; membro sem permissão → 403 `authz.forbidden`; violação de nível/escopo → 403 `authz.insufficient_rank`/`authz.forbidden`; invariantes de domínio → 409. | MUST |
| AUTHZ-002.FR-08 | O corpo de 403 inclui `code` e, em `authz.forbidden`, o campo `requiredPermission` (o usuário já é membro, não há vazamento). | SHOULD |
| AUTHZ-002.FR-09 | Negações (403) geram métrica `nexora.authz.denied{permission}` e log `Information` com `user_id`, `org_id`, permissão e rota; **não** geram evento de auditoria da org (volume), exceto `authz.insufficient_rank` em operações sobre membros, registrado como evento de segurança no log. | MUST |
| AUTHZ-002.FR-10 | Handlers de aplicação **não** confiam que o endpoint autorizou: comandos que alteram membros/equipes reexecutam as regras contextuais (FR-04) na camada de aplicação, para que outros chamadores futuros (jobs, CLI) não as contornem. | MUST |

## 5. Regras de negócio
BR-02, BR-03, BR-11; mapa e matriz de AUTHZ-001.

## 6. NFR relevantes
NFR-SEC-02, NFR-OBS-03, NFR-MNT-01.

## 7. Fluxos
Exemplo — Admin tenta suspender outro Admin:
1. Autenticação ok → TEN-002 resolve membership Admin.
2. Endpoint exige `members.manage` → Admin tem → passa.
3. Handler carrega o alvo dentro do tenant (existe) → `MemberRankRequirement`: alvo nível 30 não é inferior a 30 → 403 `authz.insufficient_rank`.

Exemplo — Manager remove membro de equipe que não lidera:
1. Endpoint aceita `teams.manage` **ou** `teams.manage_members` → Manager tem a segunda.
2. `TeamLeadScopeRequirement` → não é líder da equipe → 403 `authz.forbidden`.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem sessão | 401 | `auth.unauthenticated` |
| Não membro / org de outro | 404 | `resource.not_found` |
| Suspenso | 403 | `org.membership_suspended` |
| Sem permissão | 403 | `authz.forbidden` |
| Nível/escopo insuficiente | 403 | `authz.insufficient_rank` / `authz.forbidden` |
| Invariante de domínio | 409 | ex.: `org.last_owner` |

## 9. Critérios de aceite
- **AUTHZ-002.AC-01** — Um teste enumera todos os endpoints e falha se algum não tiver classe, se um anônimo não tiver justificativa, ou se uma rota com `{orgId}` não for de classe tenant com permissão.
- **AUTHZ-002.AC-02** — Dado um endpoint de teste registrado sem marcação, quando a aplicação sobe em ambiente Test, então a inicialização falha com mensagem que identifica a rota.
- **AUTHZ-002.AC-03** — Teste data-driven: para cada endpoint T × papel, o status corresponde à matriz (200/201/204 ou 403 `authz.forbidden`), usando fixtures que tornam o restante da requisição válido.
- **AUTHZ-002.AC-04** — **Operação administrativa sem papel:** dado Member, quando chama convidar, mudar papel, suspender, remover, editar org, excluir org, ver auditoria, alterar plano e gerir equipes, então todas retornam 403 `authz.forbidden` e nada muda (snapshot do banco).
- **AUTHZ-002.AC-05** — Dado Admin agindo sobre Owner/Admin, então 403 `authz.insufficient_rank`; dado Owner, então permitido (sujeito a BR-01).
- **AUTHZ-002.AC-06** — Dado Manager líder de X e não de Y, então gerir membros não líderes de X é permitido e de Y retorna 403; alterar liderança em X retorna 403.
- **AUTHZ-002.AC-07** — Dado usuário não membro, então qualquer endpoint T da org retorna 404 (não 403).
- **AUTHZ-002.AC-08** — Dado comando de suspensão invocado diretamente na camada de aplicação (teste unitário/integração sem HTTP) por ator sem nível, então é rejeitado (FR-10).
- **AUTHZ-002.AC-09** — Dada negação, então a métrica `nexora.authz.denied` é incrementada e o log contém permissão, rota, `user_id`, `org_id`, sem dados sensíveis.
- **AUTHZ-002.AC-10** — Dado membro que teve o papel rebaixado de Admin para Member, então a próxima requisição administrativa retorna 403 (sem cache de papel).

## 10. Contratos
```json
{ "type": "https://nexora.local/problems/forbidden", "title": "Permissão insuficiente", "status": 403,
  "code": "authz.forbidden", "requiredPermission": "members.invite", "traceId": "…" }
```

## 11. Impacto no modelo de dados
Nenhum.

## 12. Autorização e segurança
- Ameaças: endpoint novo esquecido sem autorização (FR-06), escalada horizontal/vertical (matriz + resource-based), autorização apenas na UI (FR-10 e testes de API), confiança em papel do token (FR-02).
- A UI nunca é considerada controle de segurança (AUTHZ-003).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Requirements resource-based (tabelas ator × alvo) | Unit | FR-04 |
| Policy provider e handler de permissão | Unit | FR-01, FR-02 |
| Enumeração e startup | Integração | AC-01, AC-02 |
| Matriz papel × endpoint | Integração API data-driven | AC-03, AC-04, AC-07 |
| Hierarquia e escopo de líder | Integração API | AC-05, AC-06, AC-10 |
| Regras na camada de aplicação | Integração sem HTTP | AC-08 |
| Métricas/logs de negação | Integração | AC-09 |

## 14. Dependências e riscos
Risco: a matriz data-driven ficar lenta com muitos endpoints → executar com banco compartilhado por classe de teste e Respawn entre grupos; ainda assim é obrigatória no CI.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
