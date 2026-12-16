# 09 — Autorização: visão geral

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADR relacionado (Fase C) | ADR-004 (papéis fixos → permissões) |

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [AUTHZ-001](AUTHZ-001-roles-and-permission-matrix.md) | Papéis, permissões e matriz por endpoint | R1 | M5 |
| [AUTHZ-002](AUTHZ-002-backend-enforcement.md) | Aplicação da autorização no backend | R1 | M3 (base), M5 (completa) |
| [AUTHZ-003](AUTHZ-003-conditional-ui.md) | UI condicional por permissão | R1 | M5 |

## 2. Modelo (resumo normativo)

```mermaid
flowchart LR
    U[Usuário autenticado] -->|sub| M[Membership na org da rota]
    M -->|role| R[Papel fixo<br/>Owner · Admin · Manager · Member]
    R -->|mapa em código| P[Conjunto de permissões]
    E[Endpoint] -->|declara| Q[Permissão exigida]
    P --> D{Contém?}
    Q --> D
    D -->|não| F[403 authz.forbidden]
    D -->|sim| H[Handler]
    H -->|regras contextuais| RB[Resource-based:<br/>nível do alvo · escopo de líder]
    RB -->|viola| F2[403 authz.insufficient_rank / authz.forbidden]
    RB -->|ok| OK[Executa + invariantes de domínio → 409]
```

Três classes de endpoint, e todo endpoint pertence a exatamente uma:

| Classe | Marcação | Exemplo |
|---|---|---|
| **Anônimo** | `AllowAnonymous` + justificativa registrada | `/auth/login`, `/invitations/preview`, webhooks |
| **Usuário** | Requer sessão; atua só sobre dados do próprio usuário | `/auth/sessions`, `/me/*`, `GET /orgs` |
| **Tenant** | Requer sessão + membership (TEN-002) + **permissão** declarada | `/orgs/{orgId}/**` |

## 3. Ordem de avaliação e códigos

| Etapa | Falha | HTTP / código |
|---|---|---|
| 1. Autenticação (AUTH-006) | Sem sessão válida | 401 `auth.unauthenticated` / `auth.token_expired` / `auth.session_invalid` |
| 2. Resolução de tenant (TEN-002) | Sem membership / org inexistente | 404 `resource.not_found` |
| 2b. | Membership suspenso | 403 `org.membership_suspended` |
| 3. Permissão do endpoint | Papel sem a permissão | 403 `authz.forbidden` |
| 4. Recurso dentro do tenant | Recurso inexistente/de outra org | 404 `resource.not_found` |
| 5. Regra contextual (resource-based) | Alvo de nível superior, fora do escopo de líder | 403 `authz.insufficient_rank` / `authz.forbidden` |
| 6. Invariantes e estado de domínio | Último Owner, limite, estado inválido | 409 com código de domínio |

## 4. Princípios
1. **Negar por padrão:** política de fallback exige autenticação; endpoint sem classe declarada falha no teste de inicialização (AUTHZ-002.FR-06).
2. **Permissão, não papel, no endpoint:** handlers nunca comparam `role == "Admin"`; usam permissões e, para hierarquia, níveis (`RoleLevel`).
3. **Fonte única:** o mapa papel → permissões vive em código (`RolePermissions`), é exposto à UI via `GET /orgs/{orgId}` e é verificado pela tabela de testes de AUTHZ-001.
4. **Sem permissões customizadas no R1** (D-006); o modelo por permissões permite adicioná-las depois sem reescrever endpoints.
