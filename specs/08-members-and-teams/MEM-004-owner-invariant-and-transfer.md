# MEM-004 — Invariante do último Owner e transferência de propriedade

| Campo | Valor |
|---|---|
| ID | MEM-004 |
| Status | Em revisão |
| Release / Milestone | R1 / M4 |
| Dependências | MEM-003, MEM-005, TEN-005, PRIV-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Garantir que toda organização ativa tenha sempre pelo menos um Owner ativo (BR-01), mesmo sob operações concorrentes, e oferecer um caminho seguro para transferir a propriedade.

## 2. Contexto e escopo
- **Dentro:** conceder/retirar Owner, transferência de propriedade, aplicação do invariante em todas as operações que podem violá-lo (rebaixar, suspender, remover, sair, excluir conta), guarda no banco.
- **Fora:** recuperação de org "órfã" por suporte da plataforma (não deve existir; sem super-admin no R1).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner | Membership `Active` Owner |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| MEM-004.FR-01 | Só Owner concede ou retira o papel Owner (BR-02), via `PATCH /members/{id} { role }` (MEM-003) ou transferência. | MUST |
| MEM-004.FR-02 | **Checagem na aplicação:** toda operação que rebaixe, suspenda, remova ou faça sair um Owner, ou exclua a conta de um Owner, executa com o lock da linha da org e verifica que, após a mudança, restará ≥ 1 membership `Active` com papel Owner; caso contrário, 409 `org.last_owner`. | MUST |
| MEM-004.FR-03 | **Guarda no banco:** constraint trigger `DEFERRABLE INITIALLY DEFERRED` em `orgs.memberships` que, no commit, falha se alguma org `Active` afetada pela transação ficar sem Owner ativo. Violação vira 409 `org.last_owner` e evento de segurança (indica falha da checagem da aplicação). | MUST |
| MEM-004.FR-04 | Transferência (`POST /ownership-transfer { targetMembershipId, demoteSelfTo }`): alvo precisa estar `Active`; numa transação, o alvo vira Owner e, se `demoteSelfTo` ∈ {Admin, Manager, Member}, o ator é rebaixado; `demoteSelfTo = null` mantém o ator como Owner (co-propriedade). | MUST |
| MEM-004.FR-05 | Transferência gera `member.role_changed` para cada membership alterado e `org.ownership_transferred { from, to }`; e-mail ao novo Owner. | MUST |
| MEM-004.FR-06 | Exceções legítimas ao invariante: org em `PendingDeletion` (TEN-005) e expurgo pelo role de sistema; a trigger ignora orgs não `Active`. | MUST |
| MEM-004.FR-07 | UI: Configurações → Propriedade: lista de Owners, ação "Transferir propriedade" com seleção de membro ativo e escolha do papel que o ator assume, confirmação explícita. Mensagens de `org.last_owner` orientam: "Promova outro Owner antes" ou "Exclua a organização". | MUST |
| MEM-004.FR-08 | Transferência de propriedade e retirada do papel Owner de outro membro exigem reautenticação recente (AUTH-010); sem ela → `403 auth.reauthentication_required`. | MUST |

## 5. Regras de negócio
BR-01, BR-02, BR-15.

## 6. NFR relevantes
NFR-CON-01, NFR-CON-02 (invariante sob concorrência por lock + trigger).

## 7. Fluxos
### 7.1 Transferência
Ana (única Owner) → Transferir para Bruno (Admin) assumindo Admin → `POST /ownership-transfer { targetMembershipId: bruno, demoteSelfTo: "Admin" }` → Bruno Owner, Ana Admin → 200.

### 7.2 Corrida entre dois Owners
```mermaid
sequenceDiagram
    participant A as Ana (Owner)
    participant B as Beto (Owner)
    participant API
    participant DB
    par
        A->>API: rebaixar Beto para Admin
    and
        B->>API: rebaixar Ana para Admin
    end
    API->>DB: T1: SELECT org FOR UPDATE (obtém lock)
    API->>DB: T2: SELECT org FOR UPDATE (espera)
    API->>DB: T1: conta Owners após mudança = 1 ✓ → COMMIT
    API->>DB: T2: conta Owners após mudança = 0 ✗
    API-->>B: 409 org.last_owner
    API-->>A: 200
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Não Owner concedendo/retirando Owner ou transferindo | 403 | `authz.insufficient_rank` / `authz.forbidden` |
| Operação deixaria 0 Owners ativos | 409 | `org.last_owner` |
| Alvo da transferência não `Active` | 409 | `member.not_active` |
| Alvo é o próprio ator | 409 | `member.cannot_target_self` |
| Alvo de outra org | 404 | `resource.not_found` |

## 9. Critérios de aceite
- **MEM-004.AC-01** — Dada org com uma única Owner (Ana), quando Ana tenta sair (MEM-005) ou excluir a conta (PRIV-003) — rebaixar a si mesma pelo `PATCH` já é bloqueado por `member.cannot_target_self`, então recebe 409 `org.last_owner` e nada muda.
- **MEM-004.AC-02** — Dados dois Owners, quando um rebaixa o outro, então funciona; quando tenta rebaixar o último restante, então 409.
- **MEM-004.AC-03** — Dados dois Owners (Ana, Beto), quando cada um rebaixa o outro **simultaneamente** (100 repetições do teste com barreira de sincronização), então em todas as execuções exatamente uma operação vence e a org termina com exatamente 1 Owner ativo.
- **MEM-004.AC-04** — Dados dois Owners, quando um suspende o outro e o outro remove o primeiro em paralelo, então a org termina com ≥ 1 Owner ativo.
- **MEM-004.AC-05** — Dada a checagem da aplicação desabilitada no host de teste, quando se remove o último Owner, então a trigger rejeita o commit, a resposta é 409 `org.last_owner` e o evento de segurança é registrado.
- **MEM-004.AC-06** — Dada transferência com `demoteSelfTo=Admin`, então o alvo vira Owner, o ator vira Admin, há dois `member.role_changed` e um `org.ownership_transferred`, e e-mail ao novo Owner.
- **MEM-004.AC-07** — Dada transferência com `demoteSelfTo=null`, então ambos ficam Owners.
- **MEM-004.AC-08** — Dado Admin, quando chama a transferência ou tenta conceder Owner, então recebe 403.
- **MEM-004.AC-09** — Dada org em `PendingDeletion`, quando o expurgo remove todos os memberships, então a trigger não bloqueia.
- **MEM-004.AC-10** — UI: transferência exige confirmação e explica o papel resultante; mensagem de `org.last_owner` contém orientação acionável.

## 10. Contratos
```
POST /api/v1/orgs/{orgId}/ownership-transfer
{ "targetMembershipId": "…", "demoteSelfTo": "Admin" }   // "Admin" | "Manager" | "Member" | null
200 { "owners": [ { "membershipId", "displayName" } ], "myRole": "Admin" }
```

## 11. Impacto no modelo de dados
Função + constraint trigger `orgs.ensure_org_has_owner()` (`AFTER INSERT OR UPDATE OR DELETE … DEFERRABLE INITIALLY DEFERRED`), versionada em migration; índice `memberships (organization_id) WHERE role='Owner' AND status='Active'`.

## 12. Autorização e segurança
`members.manage_owners` (somente Owner). Invariante em duas camadas (aplicação + trigger), espelhando o princípio de TEN-002.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Cálculo "Owners restantes após operação" | Unit | FR-02 |
| Operações individuais que tocam Owners | Integração API | AC-01, AC-02, AC-06–08 |
| Corridas (barreira, 100 repetições) | Integração (concorrência) | AC-03, AC-04 |
| Trigger com checagem desligada; exceção de PendingDeletion | Integração de schema | AC-05, AC-09 |
| Tela de propriedade | Componente + E2E | AC-10 |

## 14. Dependências e riscos
R-05 do Discovery. Risco: trigger deferida tem custo por commit → só executa para orgs tocadas pela transação (tabela de transição / `NEW.organization_id`).

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
