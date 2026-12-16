# PRIV-002 — Exportação de dados do titular

| Campo | Valor |
|---|---|
| ID | PRIV-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M10 |
| Dependências | PRIV-001, AUD-001, AUTH-007 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que o usuário obtenha uma cópia legível por máquina dos seus dados pessoais mantidos pela Nexora.

## 2. Contexto e escopo
- **Dentro:** geração sob demanda de um arquivo JSON com os dados do titular; download autenticado; reautenticação recente.
- **Fora:** exportação de dados da organização (dados da org cliente, não do titular), formatos além de JSON, portabilidade direta para outro serviço.

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | Sessão ativa; senha confirmada nos últimos 10 min (ou login Google recente) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| PRIV-002.FR-01 | `POST /api/v1/me/data-export` gera, **de forma síncrona** (volume do R1 é pequeno), um JSON com: perfil, métodos de login (sem segredos), aceite de termos, sessões ativas, memberships (org id/nome/papel/estado/datas), equipes, convites recebidos (pelo e-mail do titular), eventos de auditoria em que é ator ou titular (dentro da retenção). | MUST |
| PRIV-002.FR-02 | Resposta como download (`Content-Disposition: attachment; filename="nexora-export-<data>.json"`), `Cache-Control: no-store`. | MUST |
| PRIV-002.FR-03 | Exige reautenticação recente (mecanismo definido em **AUTH-010**): `POST /api/v1/auth/reauthenticate { password }` marca a sessão com `reauthenticated_at`; sem isso (≤ 10 min) → `403 auth.reauthentication_required`. Usuário só-Google reautentica via fluxo Google com `prompt=login` (`intent=reauth`). | MUST |
| PRIV-002.FR-04 | Nunca incluir: hashes, tokens, segredos, dados de outros usuários além do necessário para contexto (ex.: nome da org sim; lista de colegas não; atores de eventos aparecem só como "outro usuário" se não forem o titular). | MUST |
| PRIV-002.FR-05 | Limite: 3 exportações por dia por usuário (`429 rate_limited`). | MUST |
| PRIV-002.FR-06 | Gera auditoria `user.data_exported` e e-mail de aviso ao titular ("uma exportação dos seus dados foi gerada"). | MUST |
| PRIV-002.FR-07 | Estrutura do JSON versionada (`schemaVersion`) e documentada. | MUST |
| PRIV-002.FR-08 | UI em Perfil → Privacidade: explicação, botão "Exportar meus dados", diálogo de reautenticação, estado de geração, sucesso. | MUST |

## 5. Regras de negócio
- Campos inventariados como "Exportado = Sim" (PRIV-001 §5) devem estar presentes; teste garante.
- Estrutura limitada a 10 MB; acima disso (improvável no R1), responde 413 `export.too_large` e o caso vira melhoria assíncrona (registrado como risco).

## 6. NFR relevantes
NFR-PRIV-03, NFR-SEC-03, NFR-OBS-04.

## 7. Fluxos
Perfil → Privacidade → "Exportar" → diálogo pede senha → `POST /auth/reauthenticate` → `POST /me/data-export` → navegador baixa o arquivo → toast de sucesso.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem reautenticação recente | 403 | `auth.reauthentication_required` |
| Senha errada na reautenticação | 400 | `auth.current_password_invalid` (conta para lockout) |
| Mais de 3 no dia | 429 | `rate_limited` |
| Exportação > 10 MB | 413 | `export.too_large` |

## 9. Critérios de aceite
- **PRIV-002.AC-01** — Dado usuário com 2 orgs, 1 equipe, 3 sessões e eventos de auditoria, então o JSON contém todas as seções de FR-01 com os dados corretos e `schemaVersion`.
- **PRIV-002.AC-02** — O JSON não contém `password_hash`, hashes/valores de token, `security_stamp`, nem e-mails de outros usuários (varredura por regex no teste).
- **PRIV-002.AC-03** — Sem reautenticação nos últimos 10 min → 403 `auth.reauthentication_required`; após reautenticar → 200.
- **PRIV-002.AC-04** — A 4ª exportação no mesmo dia → 429.
- **PRIV-002.AC-05** — Após exportar, existe auditoria `user.data_exported` e e-mail de aviso na outbox.
- **PRIV-002.AC-06** — Teste de cobertura: todo campo "Exportado = Sim" do inventário aparece no JSON de um usuário com dados completos.
- **PRIV-002.AC-07** — Resposta com `Cache-Control: no-store` e `Content-Disposition: attachment`.
- **PRIV-002.AC-08** — Tela de privacidade acessível (axe), diálogo com foco gerenciado.

## 10. Contratos
```
POST /api/v1/auth/reauthenticate { "password": "…" } → 204 | 400
POST /api/v1/me/data-export → 200 application/json (attachment)
{
  "schemaVersion": "1",
  "generatedAt": "2026-12-15T10:00:00Z",
  "profile": { "id", "displayName", "email", "emailVerified", "createdAt", "loginMethods", "termsVersion", "termsAcceptedAt" },
  "sessions": [ { "deviceLabel", "createdAt", "lastSeenAt", "lastIp", "authMethod" } ],
  "memberships": [ { "organizationId", "organizationName", "role", "status", "joinedAt", "leftAt" } ],
  "teams": [ { "organizationId", "teamName", "isLead", "addedAt" } ],
  "invitationsReceived": [ { "organizationName", "role", "status", "createdAt" } ],
  "auditEvents": [ { "occurredAt", "action", "organizationId", "resourceType", "role": "actor|subject" } ]
}
```

## 11. Impacto no modelo de dados
`identity.sessions.reauthenticated_at` (nova coluna).

## 12. Autorização e segurança
Somente o próprio titular; reautenticação reduz risco de sessão sequestrada exfiltrar dados; tudo restrito a `user_id` autenticado (consultas cross-tenant explícitas e somente leitura, TEN-002).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Montagem do documento | Integração | AC-01, AC-06 |
| Varredura de segredos | Integração | AC-02 |
| Reautenticação | Integração | AC-03 |
| Rate limit, auditoria, headers | Integração | AC-04, AC-05, AC-07 |
| Tela | Componente + E2E (download) | AC-08 |

## 14. Dependências e riscos
Reautenticação é usada também em PRIV-003 e potencialmente em ações sensíveis futuras (transferência de propriedade — MEM-004 pode adotá-la).

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
