# TEN-004 — Configurações da organização

| Campo | Valor |
|---|---|
| ID | TEN-004 |
| Status | Em revisão |
| Release / Milestone | R1 / M3 |
| Dependências | TEN-001, TEN-002, AUTHZ-002, AUD-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que Owners e Admins mantenham os dados básicos da organização.

## 2. Contexto e escopo
- **Dentro:** editar nome, slug e fuso horário (TEN-P-05); concorrência otimista; auditoria das mudanças.
- **Fora:** logo, domínio de e-mail verificado, políticas de segurança por org (futuro); plano (BIL); exclusão (TEN-005).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner, Admin | Membership `Active`; org `Active` |
| Manager, Member | Podem **ver** as configurações (somente leitura) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEN-004.FR-01 | `PATCH /orgs/{orgId}` com campos opcionais `name`, `slug`, `timezone`; só os campos presentes são alterados. | MUST |
| TEN-004.FR-02 | Exigir `If-Match` com a versão (ETag) obtida em `GET /orgs/{orgId}`; divergência → 409 `concurrency.conflict`; ausência → 428 `concurrency.precondition_required`. | MUST |
| TEN-004.FR-03 | Validações de TEN-001.BR-01/BR-02; `timezone` deve ser um identificador IANA válido. | MUST |
| TEN-004.FR-04 | Troca de slug: revalida unicidade; a SPA atualiza a URL para o novo slug; links antigos caem no seletor (TEN-P-03). | MUST |
| TEN-004.FR-05 | Gravar evento `org.updated` com `changes: { campo: { from, to } }` apenas dos campos alterados. | MUST |
| TEN-004.FR-06 | Requisição sem mudanças efetivas → 200 sem evento de auditoria. | SHOULD |
| TEN-004.FR-07 | Tela Configurações → Geral: formulário com estado de envio, sucesso, erro e confirmação ao trocar o slug ("links antigos deixarão de funcionar"). Usuários sem `org.update` veem os campos desabilitados. | MUST |

## 5. Regras de negócio
TEN-001.BR-01, BR-16, BR-17 (org `PendingDeletion` não pode ser editada).

## 6. NFR relevantes
NFR-CON-03, NFR-A11Y-01/03.

## 7. Fluxos
Admin abre Configurações → altera nome → Salvar → `PATCH` com `If-Match` → 200 com nova ETag → toast "Configurações salvas".

Alternativo: outro Admin salvou antes → 409 → a SPA mostra "As configurações foram alteradas por outra pessoa" e oferece recarregar.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem `org.update` (Manager/Member) | 403 | `authz.forbidden` |
| Org de outra pessoa | 404 | `resource.not_found` |
| Versão divergente | 409 | `concurrency.conflict` |
| Sem `If-Match` | 428 | `concurrency.precondition_required` |
| Slug em uso | 409 | `org.slug_taken` |
| Slug/nome/fuso inválido | 400 | `validation.failed` |
| Org pendente de exclusão | 409 | `org.pending_deletion` |

## 9. Critérios de aceite
- **TEN-004.AC-01** — Dado Admin com ETag atual, quando altera o nome, então recebe 200 com nova ETag e o evento `org.updated` contém `{ name: { from, to } }`.
- **TEN-004.AC-02** — Dado Member, quando tenta `PATCH`, então recebe 403 `authz.forbidden` e nada muda.
- **TEN-004.AC-03** — Dadas duas edições com a mesma ETag, então a primeira vence e a segunda recebe 409.
- **TEN-004.AC-04** — Dado slug já usado por outra org, então recebe 409 `org.slug_taken`.
- **TEN-004.AC-05** — Dado `timezone="Mars/Olympus"`, então recebe 400 com erro em `timezone`.
- **TEN-004.AC-06** — Dado `PATCH` sem `If-Match`, então recebe 428.
- **TEN-004.AC-07** — Dado `PATCH` com valores iguais aos atuais, então recebe 200 e nenhum evento de auditoria é criado.
- **TEN-004.AC-08** — Na SPA, após trocar o slug, a URL passa a usar o novo slug sem recarregar a página e a navegação continua funcionando.
- **TEN-004.AC-09** — Member vê o formulário desabilitado, sem botão Salvar; sem violações axe *serious/critical*.

## 10. Contratos
```
PATCH /api/v1/orgs/{orgId}
If-Match: "W/\"a1b2\""
{ "name": "Acme S.A.", "timezone": "America/Recife" }
200 ETag: "W/\"c3d4\""  (corpo igual ao GET /orgs/{orgId})
```
A ETag deriva do `xmin` da linha da organização.

## 11. Impacto no modelo de dados
Nenhuma tabela nova; `organizations.updated_at`.

## 12. Autorização e segurança
`org.update` (Owner, Admin). Auditoria de todas as mudanças efetivas.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Validação de fuso IANA | Unit | FR-03 |
| PATCH parcial, ETag, 409/428 | Integração API | AC-01, AC-03, AC-06, AC-07 |
| Autorização por papel | Integração API (matriz AUTHZ) | AC-02 |
| Slug duplicado | Integração | AC-04 |
| Formulário (estados, desabilitado, conflito) | Componente | AC-08, AC-09 |

## 14. Dependências e riscos
Nenhum relevante.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
