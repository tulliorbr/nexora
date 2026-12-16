# PROD-000 — Visão de produto

| Campo | Valor |
|---|---|
| ID | PROD-000 |
| Status | Em revisão |
| Origem | DISC-000 (aprovado em D-001) |
| Última revisão | 2026-12-15 |

## 1. Visão
Nexora é uma plataforma SaaS multi-tenant onde organizações administram membros, equipes, papéis, configurações e plano de assinatura num único produto, com isolamento rigoroso entre organizações, sessões seguras e trilha de auditoria.

## 2. Problema
Equipes pequenas e médias precisam de um lugar confiável para controlar quem pertence à organização, o que cada pessoa pode fazer e quem fez o quê. Ferramentas improvisadas, como planilhas, contas compartilhadas ou permissões no código, causam vazamento de acesso, ex-membros com acesso ativo e falta de rastreabilidade.

## 3. Objetivos do R1 (mensuráveis)

| ID | Objetivo | Evidência de conclusão |
|---|---|---|
| G-01 | Do cadastro até a primeira organização criada sem ajuda | E2E `onboarding` verde |
| G-02 | Convidar e incorporar membros com papéis | E2E `invite-accept` verde; suíte de convites completa |
| G-03 | Nenhum acesso entre organizações | 100% dos endpoints de tenant com teste de isolamento (app + RLS) |
| G-04 | Sessões revogáveis e seguras | Suíte de segurança de sessão (expiração, revogação, reuso) verde |
| G-05 | Toda mudança relevante auditada | Cada comando de escrita tem teste que verifica o evento de auditoria |
| G-06 | Limites de plano aplicados | Testes de limite, inclusive concorrentes, verdes |
| G-07 | Projeto executável localmente com um comando | `docker compose up` + README validados no CI |

## 4. Escopo

### 4.1 R1 — dentro do escopo
| Área | Specs |
|---|---|
| Identidade e autenticação | AUTH-001 a AUTH-008 |
| Organizações e tenancy | TEN-001 a TEN-005 |
| Membros, convites e equipes | MEM-001 a MEM-005, TEAM-001, TEAM-002 |
| Autorização | AUTHZ-001 a AUTHZ-003 |
| Auditoria | AUD-001 a AUD-003 |
| Planos e billing (adaptador de dev) | BIL-001 a BIL-004 |
| Privacidade | PRIV-001 a PRIV-003 |
| Observabilidade | OBS-001 a OBS-003 |
| UI/UX | UX-001 e telas por área |

### 4.2 Fora do R1
| Item | Destino | Referência |
|---|---|---|
| Projects (módulo de negócio) | R2 | D-007 |
| MFA/TOTP | R2 | D-006 |
| Alteração de e-mail da conta | R2 | D-009 |
| Notificação de login em novo dispositivo | R2 | AUTH-008 |
| Passkeys/WebAuthn | Futuro (modelo preparado) | AUTH-009 |
| Integração real com Stripe | Futuro (abstração pronta) | BIL-002 |
| Permissões customizadas por membro | Futuro | D-006 |
| Painel de super-admin | Futuro | D-006 |
| SSO corporativo, SCIM | Futuro | — |
| Deploy em nuvem | Opcional, adiado | D-003 |
| Redis | Quando houver caso justificado | DISC-000 §6.12 |

## 5. Princípios de produto
1. **Seguro por padrão:** a opção segura é a padrão, e a insegura nunca está disponível.
2. **Servidor é a autoridade:** a UI esconde o que o usuário não pode fazer, mas é o backend que decide.
3. **Nada some sem rastro:** operações destrutivas exigem confirmação, são auditadas e preferem estado a exclusão física.
4. **Erros acionáveis:** cada erro tem código estável e mensagem que diz o que fazer.
5. **Minimização de dados:** coletar só o necessário e expirar o que não é mais necessário.

## 6. Glossário

| Termo | Definição |
|---|---|
| Organização (org, tenant) | Unidade de isolamento. Todo dado de negócio pertence a exatamente uma org. |
| Usuário | Pessoa com conta na plataforma, independente de organização. |
| Membership | Vínculo usuário ↔ organização, com papel e estado (`Active`, `Suspended`, `Removed`). |
| Papel | Owner, Admin, Manager ou Member; define um conjunto de permissões. |
| Permissão | Capacidade nomeada (ex.: `members.invite`) verificada pelo backend. |
| Equipe | Agrupamento de memberships dentro de uma org; pode ter líderes. |
| Convite | Oferta de membership enviada a um e-mail, com papel, validade e estado. |
| Sessão | Login de um usuário em um dispositivo/navegador; agrupa a família de refresh tokens. |
| Família de refresh tokens | Cadeia de refresh tokens rotacionados de uma mesma sessão. |
| Org ativa | Organização em cujo contexto o usuário está navegando (vem da URL). |
| Plano | Free ou Paid; define limites. |
| Assinatura | Estado da cobrança de uma organização junto ao provedor de pagamento. |
| Evento de auditoria | Registro imutável de uma ação relevante (ator, org, ação, recurso, data, metadados). |
| Outbox | Tabela onde efeitos colaterais (e-mails etc.) são gravados na mesma transação da operação e processados depois. |
