# AUTH-009 — Passkeys/WebAuthn (preparação, fora do R1)

| Campo | Valor |
|---|---|
| ID | AUTH-009 |
| Status | Rascunho — **Futuro** |
| Dependências | AUTH-003, AUTH-006, AUTH-008 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Garantir que as decisões do R1 não impeçam adicionar passkeys depois. Esta spec **não** gera implementação no R1.

## 2. Restrições de desenho que o R1 deve respeitar
| ID | Restrição | Onde é atendida |
|---|---|---|
| AUTH-009.C-01 | A conta suporta vários métodos de login (`password`, `google`, futuramente `passkey`), e nenhum é obrigatório individualmente. | `password_hash` anulável; `loginMethods` em `/me` |
| AUTH-009.C-02 | A sessão registra o método de autenticação (`auth_method`). | AUTH-006 |
| AUTH-009.C-03 | Regra de "não remover o último método de login" é genérica (hoje aplicada ao Google). | AUTH-005.FR-07 |
| AUTH-009.C-04 | A tela Perfil → Segurança é organizada como lista de métodos de login. | UX |
| AUTH-009.C-05 | Mesma origem e RP ID estável (o domínio futuro define o RP ID; em dev, `localhost`). | D-004 |

## 3. Abordagem prevista
Usar o suporte a passkeys do ASP.NET Core Identity (.NET 10) ou uma biblioteca FIDO2 consolidada, sem implementação própria de WebAuthn. Tabela `identity.user_passkeys` (credential id, chave pública, contador de assinatura, transports, nome amigável, criado/último uso).

## 4. Critérios para entrar num release
Domínio definido (RP ID), MFA/R2 avaliado em conjunto, testes com autenticador virtual do Playwright/CDP.
