# AUTH-008 — Gestão de sessões e dispositivos

| Campo | Valor |
|---|---|
| ID | AUTH-008 |
| Status | Em revisão |
| Release / Milestone | R1 / M2 |
| Dependências | AUTH-006 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que o usuário veja onde está conectado e encerre sessões que não reconhece.

## 2. Contexto e escopo
- **Dentro:** listar sessões ativas, identificar a atual, revogar uma, revogar todas as outras.
- **Fora:** notificação de login em novo dispositivo (R2), geolocalização por IP (não coletada — minimização), administração de sessões de outros usuários por Admins de org (sessões são do usuário, não da org).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | Sessão ativa |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-008.FR-01 | Listar sessões **ativas** do usuário, ordenadas por `last_seen_at` desc: rótulo do dispositivo (navegador + SO derivados do User-Agent), método de login, criada em, último uso, último IP, `isCurrent`. | MUST |
| AUTH-008.FR-02 | Revogar uma sessão própria por id (`revoke_reason=user_revoked`); se for a atual, equivale a logout (limpa cookies). | MUST |
| AUTH-008.FR-03 | Revogar todas as outras sessões, mantendo a atual. | MUST |
| AUTH-008.FR-04 | Sessão de outro usuário ou inexistente → `404`. | MUST |
| AUTH-008.FR-05 | UI em Perfil → Segurança: lista responsiva, confirmação antes de revogar, feedback de sucesso, estados de loading/erro/vazio. | MUST |
| AUTH-008.FR-06 | `last_seen_at` é atualizado no máximo a cada 5 min por sessão (evita escrita a cada request). | SHOULD |

## 5. Regras de negócio
- O rótulo do dispositivo é derivado e aproximado (o User-Agent pode ser falsificado); a UI deixa isso claro.
- Sessões revogadas/expiradas não aparecem na lista (ficam no histórico de auditoria do usuário).

## 6. NFR relevantes
NFR-SEC-11, NFR-PRIV-02 (IP/UA anonimizados após 90 dias), NFR-A11Y-01/02.

## 7. Fluxos
Perfil → Segurança → "Sessões ativas" → "Encerrar" numa linha → diálogo de confirmação → `DELETE` → linha removida + toast. "Encerrar todas as outras" → confirmação → `POST revoke-others`.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sessão de outro usuário / inexistente / já revogada | 404 | `resource.not_found` |
| Sem autenticação | 401 | `auth.unauthenticated` |

## 9. Critérios de aceite
- **AUTH-008.AC-01** — Dadas três sessões ativas e uma revogada, então a lista retorna três, com exatamente uma `isCurrent=true`.
- **AUTH-008.AC-02** — Dada a sessão B de outro dispositivo, quando a revogo, então recebo 204 e B não consegue mais renovar nem acessar (≤ 30 s).
- **AUTH-008.AC-03** — Dado o id de uma sessão de **outro usuário**, quando tento revogá-la, então recebo 404 e ela continua ativa.
- **AUTH-008.AC-04** — Quando revogo a sessão atual, então os cookies são limpos e a SPA vai ao login.
- **AUTH-008.AC-05** — Quando revogo todas as outras, então só a atual permanece ativa.
- **AUTH-008.AC-06** — Cada revogação gera auditoria `user.session_revoked` com o motivo e o id da sessão, sem tokens.
- **AUTH-008.AC-07** — A tela não tem violações axe *serious/critical*; o diálogo de confirmação prende e devolve o foco.

## 10. Contratos
```
GET    /api/v1/auth/sessions
200 { "items": [ { "id", "deviceLabel": "Chrome no Windows", "authMethod": "password", "createdAt", "lastSeenAt", "lastIp": "203.0.113.7", "isCurrent": true } ] }
DELETE /api/v1/auth/sessions/{sessionId} → 204 | 404
POST   /api/v1/auth/sessions/revoke-others → 204
```
(No máximo 20 sessões ativas, AUTH-006.FR-07: sem paginação.)

## 11. Impacto no modelo de dados
Usa `identity.sessions`. Nenhuma tabela nova.

## 12. Autorização e segurança
Escopo sempre `user_id = usuário autenticado` na consulta; IDOR coberto por AC-03.

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Parser de User-Agent → rótulo | Unit | FR-01 |
| Listagem, revogação, IDOR, revoke-others | Integração API | AC-01–06 |
| Tela de sessões (estados, confirmação, a11y) | Componente | FR-05, AC-07 |
| Dois contextos de navegador: revogar um a partir do outro | E2E | AC-02 |

## 14. Dependências e riscos
Parser de User-Agent: biblioteca leve com licença compatível ou heurística própria simples (decisão na Fase C).

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
