# PRIV-003 — Exclusão de conta e anonimização

| Campo | Valor |
|---|---|
| ID | PRIV-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M10 |
| Dependências | PRIV-001, PRIV-002 (reautenticação), MEM-004, MEM-005, TEN-005, AUD-001, AUTH-006 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que o usuário exclua sua conta, removendo ou anonimizando seus dados pessoais sem quebrar a integridade das organizações das quais participou nem violar BR-01.

## 2. Contexto e escopo
- **Dentro:** pré-verificações (BR-15), confirmação forte, execução da exclusão, anonimização de vínculos históricos, revogação de sessões, efeitos em orgs onde é único membro.
- **Fora:** exclusão de org (TEN-005, invocada como efeito), período de arrependimento com reativação da conta (premissa: não há — ver BR-02).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | Reautenticado nos últimos 10 min (PRIV-002.FR-03) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| PRIV-003.FR-01 | `GET /api/v1/me/deletion-check` lista impedimentos e efeitos: orgs em que é **único Owner com outros membros** (bloqueiam — BR-15), orgs em que é **único membro** (entrarão em `PendingDeletion`), assinaturas `Active` nessas orgs (serão canceladas ao fim do período). | MUST |
| PRIV-003.FR-02 | `DELETE /api/v1/me` com `{ confirmation: "<e-mail da conta>" }` exige reautenticação recente e ausência de impedimentos; caso contrário 409 `account.deletion_blocked` com a lista. | MUST |
| PRIV-003.FR-03 | Execução numa transação: (a) memberships → `Removed` (`reason=account_deleted`) e saída das equipes; (b) orgs onde é único membro → `PendingDeletion` (TEN-005) com cancelamento agendado de assinatura; (c) convites pendentes **enviados ao e-mail** do usuário → `Canceled`; (d) sessões revogadas (`account_deleted`) e refresh tokens apagados; (e) vínculos externos e tokens apagados; (f) usuário anonimizado: `display_name = "Usuário removido #<4 chars do id>"`, `email`/`email_normalized` = `deleted+<uuid>@invalid.nexora`, `password_hash`=nulo, `security_stamp` novo, `status=Deleted`, `deleted_at`; (g) eventos de auditoria: `actor_display` pseudonimizado e IP anulado em todos os eventos em que é ator; eventos `scope=user` do titular apagados, exceto `user.deleted`; (h) auditoria `user.deleted` (scope user) e `member.removed` com `reason=account_deleted` em cada org. | MUST |
| PRIV-003.FR-04 | Após a exclusão: cookies limpos, resposta 204, e-mail final de confirmação para o endereço **original** (enviado pela outbox; o endereço é usado apenas nessa mensagem e removido do payload processado). | MUST |
| PRIV-003.FR-05 | O e-mail original fica livre para novo cadastro imediatamente; o novo cadastro **não** herda nada da conta excluída. | MUST |
| PRIV-003.FR-06 | O `id` do usuário é mantido (linha anonimizada) para integridade referencial e para que referências históricas resolvam ao pseudônimo. | MUST |
| PRIV-003.FR-07 | UI em Perfil → Privacidade → "Excluir conta": mostra o resultado de `deletion-check`, links para transferir propriedade (MEM-004) quando bloqueado, digitação do e-mail para confirmar, reautenticação, botão destrutivo. | MUST |

## 5. Regras de negócio
- BR-01, BR-15. **PRIV-003.BR-01:** um usuário que é Owner junto com outros Owners pode excluir a conta; a org continua com os demais Owners.
- **PRIV-003.BR-02 (premissa):** sem período de arrependimento no R1 — a exclusão é imediata e irreversível; a UI deixa isso explícito.
- **PRIV-003.BR-03:** concorrência: a verificação de BR-15 é feita com lock nas linhas das orgs envolvidas (mesma estratégia do último Owner em MEM-004).

## 6. NFR relevantes
NFR-PRIV-04, NFR-CON-01/02, NFR-SEC-11.

## 7. Fluxos
```mermaid
sequenceDiagram
    actor U as Usuário
    participant S as SPA
    participant A as API
    U->>S: Excluir conta
    S->>A: GET /me/deletion-check
    A-->>S: { blockers: [Acme], effects: [Pessoal → PendingDeletion] }
    alt há bloqueios
        S-->>U: "Transfira a propriedade de Acme antes"
    else sem bloqueios
        U->>S: digita e-mail + senha
        S->>A: POST /auth/reauthenticate
        S->>A: DELETE /me { confirmation }
        A->>A: transação FR-03
        A-->>S: 204 + cookies limpos
        S-->>U: tela "Conta excluída"
    end
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Único Owner de org com outros membros | 409 | `account.deletion_blocked` (lista em `blockers`) |
| Confirmação não confere com o e-mail | 400 | `validation.failed` |
| Sem reautenticação recente | 403 | `auth.reauthentication_required` |
| Corrida: outro Owner sai ao mesmo tempo | 409 | `account.deletion_blocked` (verificação sob lock) |

## 9. Critérios de aceite
- **PRIV-003.AC-01** — Dado usuário único Owner de org com outro membro, então `deletion-check` lista a org como bloqueio e `DELETE /me` retorna 409 sem alterar nada.
- **PRIV-003.AC-02** — Dado usuário Member em OrgA e Owner (com outro Owner) em OrgB, quando exclui a conta, então memberships ficam `Removed(account_deleted)`, equipes sem ele, ambas as orgs continuam com Owner, e a resposta é 204 com cookies limpos.
- **PRIV-003.AC-03** — Dado usuário único membro da OrgC, então a OrgC fica `PendingDeletion`.
- **PRIV-003.AC-04** — Após a exclusão, login com o e-mail/senha antigos falha com `auth.invalid_credentials`; todas as sessões estão revogadas e o access token antigo é rejeitado (≤ 30 s).
- **PRIV-003.AC-05** — A linha do usuário não contém mais nome, e-mail, hash, vínculos externos; eventos de auditoria onde ele é ator mostram o pseudônimo e IP nulo; eventos `scope=user` dele foram apagados exceto `user.deleted`.
- **PRIV-003.AC-06** — Novo cadastro com o mesmo e-mail funciona e cria usuário com id diferente, sem memberships.
- **PRIV-003.AC-07** — Convites pendentes ao e-mail do usuário ficam `Canceled`.
- **PRIV-003.AC-08** — Dois Owners únicos de uma org com outros membros tentando excluir a conta simultaneamente: no máximo um conclui; a org nunca fica sem Owner.
- **PRIV-003.AC-09** — Varredura no banco após a exclusão não encontra o e-mail original em nenhuma tabela (exceto outbox já processada que é apagada em ≤ 7 dias — teste confere que o payload processado não retém o e-mail).
- **PRIV-003.AC-10** — Tela de exclusão acessível; botão destrutivo só habilitado com e-mail correto digitado.

## 10. Contratos
```
GET    /api/v1/me/deletion-check
200 { "canDelete": false,
      "blockers": [ { "organizationId", "organizationName", "reason": "sole_owner_with_members" } ],
      "effects":  [ { "organizationId", "organizationName", "effect": "pending_deletion" | "membership_removed" } ] }
DELETE /api/v1/me  { "confirmation": "ana@exemplo.com" } → 204 | 409 | 403 | 400
```

## 11. Impacto no modelo de dados
`identity.users.deleted_at`, status `Deleted`; `orgs.memberships.removal_reason`; nenhuma tabela nova.

## 12. Autorização e segurança
Somente o próprio usuário; reautenticação + confirmação por digitação; operação cross-tenant explícita (afeta várias orgs) executada pelo módulo Identity via contratos dos módulos Organizations/Teams/Audit, cada um definindo `app.org_id` ao alterar dados da respectiva org (TEN-002).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Cálculo de bloqueios/efeitos | Unit | FR-01 |
| Exclusão completa e anonimização | Integração | AC-02–07, AC-09 |
| Bloqueio por BR-15 | Integração | AC-01 |
| Concorrência | Integração (paralelo) | AC-08 |
| Tela e confirmação | Componente + E2E | AC-10 |

## 14. Dependências e riscos
Risco: dados pessoais em lugares não inventariados → varredura AC-09 + PRIV-001.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
