# REQ-000 — Catálogo de requisitos funcionais e regras de negócio

| Campo | Valor |
|---|---|
| ID | REQ-000 |
| Status | Em revisão |
| Última revisão | 2026-12-15 |

Este catálogo é o **índice** dos requisitos. O detalhe (critérios de aceite, contratos, testes) vive em cada spec. Requisitos recebem ID dentro da spec (`AUTH-003.FR-02`); aqui ficam os requisitos de alto nível (`RF-xx`) e as regras de negócio transversais (`BR-xx`), referenciados pelas specs.

## 1. Requisitos de alto nível

| ID | Requisito | Specs |
|---|---|---|
| RF-01 | Pessoas criam conta com e-mail e senha e verificam o e-mail | AUTH-001, AUTH-002 |
| RF-02 | Pessoas entram e saem com e-mail e senha | AUTH-003 |
| RF-03 | Pessoas recuperam e alteram a senha | AUTH-004 |
| RF-04 | Pessoas entram com Google (OIDC) | AUTH-005 |
| RF-05 | Sessões têm access token curto e renovação segura com rotação e detecção de reuso | AUTH-006 |
| RF-06 | O sistema resiste a brute force, credential stuffing e enumeração | AUTH-007 |
| RF-07 | Usuários veem e revogam suas sessões e dispositivos | AUTH-008 |
| RF-08 | Usuários criam organizações e tornam-se Owners | TEN-001 |
| RF-09 | Todo dado de tenant é isolado no servidor (aplicação + RLS) | TEN-002 |
| RF-10 | Usuários participam de várias orgs e trocam a org ativa | TEN-003 |
| RF-11 | Admins configuram dados básicos da org | TEN-004 |
| RF-12 | Owners excluem a org com período de carência | TEN-005 |
| RF-13 | Admins convidam por e-mail; convites expiram, são cancelados, reenviados, aceitos ou recusados | MEM-001, MEM-002 |
| RF-14 | Admins mudam papéis, suspendem, reativam e removem membros | MEM-003 |
| RF-15 | A org nunca fica sem Owner ativo; a propriedade pode ser transferida | MEM-004 |
| RF-16 | Membros saem voluntariamente da org | MEM-005 |
| RF-17 | Equipes são criadas e geridas, com líderes | TEAM-001, TEAM-002 |
| RF-18 | Papéis mapeiam para permissões aplicadas em todo endpoint | AUTHZ-001, AUTHZ-002 |
| RF-19 | A UI reflete as permissões do usuário | AUTHZ-003 |
| RF-20 | Ações relevantes geram eventos de auditoria | AUD-001 |
| RF-21 | Usuários autorizados consultam a auditoria com filtros e paginação | AUD-002 |
| RF-22 | Eventos de auditoria seguem política de retenção | AUD-003 |
| RF-23 | Planos Free/Paid definem limites validados no backend | BIL-001 |
| RF-24 | Cobrança via abstração de provedor, com adaptador de dev | BIL-002, BIL-004 |
| RF-25 | Webhooks de pagamento são validados por assinatura e processados de forma idempotente | BIL-003 |
| RF-26 | Usuários exportam seus dados pessoais | PRIV-002 |
| RF-27 | Usuários excluem a conta, com anonimização | PRIV-003 |
| RF-28 | O sistema expõe health checks e telemetria correlacionável | OBS-001, OBS-002 |

## 2. Regras de negócio transversais

| ID | Regra | Specs |
|---|---|---|
| BR-01 | Toda org `Active` tem ≥ 1 membership `Active` com papel Owner. Nenhuma operação pode violar isso: rebaixar, suspender, remover, sair, excluir conta, nem operações concorrentes. | MEM-003, MEM-004, MEM-005, PRIV-003 |
| BR-02 | Só um Owner concede ou retira o papel Owner. | MEM-003, MEM-004 |
| BR-03 | Um ator só atribui papéis de nível **igual ou inferior** ao seu e só altera membros de nível **inferior** ao seu (Owner altera Owner). | MEM-003, AUTHZ-001 |
| BR-04 | Convite só é aceito por usuário autenticado cujo e-mail verificado é igual ao e-mail convidado (comparação normalizada). | MEM-002 |
| BR-05 | Convite expira em 7 dias (configurável). Token aleatório guardado só como hash; uso único; reenvio invalida o token anterior. | MEM-001, MEM-002 |
| BR-06 | No máximo um convite `Pending` por (org, e-mail). Não se convida quem já tem membership `Active` ou `Suspended`. | MEM-001 |
| BR-07 | Limites do plano: membros = memberships `Active` + `Suspended` + convites `Pending`; equipes = equipes não excluídas. Verificados no servidor e seguros sob concorrência. | BIL-001, MEM-001, TEAM-001 |
| BR-08 | Downgrade/cancelamento não apaga dados: bloqueia novas criações que excedam o limite. | BIL-001 |
| BR-09 | Membership `Suspended` não acessa a org; as sessões continuam válidas para outras orgs. | TEN-002, MEM-003 |
| BR-10 | Reset de senha, troca de senha (exceto a sessão atual), reuso de refresh token e exclusão de conta revogam sessões. | AUTH-004, AUTH-006, PRIV-003 |
| BR-11 | `orgId` vindo do cliente é seletor, nunca prova de autorização; o servidor resolve o membership do usuário autenticado. Recurso de outra org ou inexistente → 404. | TEN-002 |
| BR-12 | Remover um membro remove-o das equipes da org; convites emitidos por ele continuam válidos (pertencem à org). | MEM-003 |
| BR-13 | Eventos de webhook são processados no máximo uma vez por (provedor, id do evento). | BIL-003 |
| BR-14 | E-mails são normalizados para comparação (trim + minúsculas, Unicode NFC). Não se aplica remoção de pontos/sufixos `+tag`. | AUTH-001, MEM-001 |
| BR-15 | Exclusão de conta é bloqueada enquanto o usuário for o único Owner de org com outros membros; org em que ele é o único membro entra em `PendingDeletion`. | PRIV-003, TEN-005 |
| BR-16 | Slug de organização é único globalmente, `[a-z0-9-]{3,48}`, sem hífen no início/fim, com lista de palavras reservadas. | TEN-001, TEN-004 |
| BR-17 | Org em `PendingDeletion` é somente leitura para todos, exceto o Owner cancelar a exclusão. | TEN-005 |
