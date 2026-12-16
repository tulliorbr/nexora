# FLOW-000 — Personas, jornadas e estados

| Campo | Valor |
|---|---|
| ID | FLOW-000 |
| Status | Em revisão |
| Origem | DISC-000 §3–4 |
| Última revisão | 2026-12-15 |

## 1. Personas

| Persona | Descrição | Objetivos | Frustrações a evitar |
|---|---|---|---|
| **Visitante** | Sem conta | Cadastrar-se rápido, entrar com Google | Formulários longos, regras de senha opacas |
| **Owner** | Responsável pela org e pelo plano | Montar a org, controlar acesso, gerir plano, nunca perder o controle | Ficar trancado fora da própria org |
| **Admin** | Opera a org no dia a dia | Convidar, ajustar papéis, remover ex-membros, investigar na auditoria | Não saber quem mudou o quê |
| **Manager** | Lidera equipes | Manter a composição das próprias equipes | Depender do Admin para tudo |
| **Member** | Participante | Ver colegas e equipes, gerir o próprio perfil e sessões | Excesso de telas sem permissão |
| **Convidado** | Recebeu convite | Entrar na org com poucos passos, com ou sem conta | Link expirado sem saber o que fazer |
| **Atacante** (anti-persona) | Externo ou membro mal-intencionado | Ler/alterar outra org, enumerar contas, sequestrar sessão, escalar papel | — (fonte dos cenários de segurança) |

## 2. Jornadas

| ID | Jornada | Persona | Specs |
|---|---|---|---|
| F-01 | Cadastro e verificação de e-mail | Visitante | AUTH-001, AUTH-002 |
| F-02 | Login e logout com e-mail e senha | Todos | AUTH-003 |
| F-03 | Login com Google | Visitante/Todos | AUTH-005 |
| F-04 | Renovação silenciosa de sessão | Todos | AUTH-006 |
| F-05 | Recuperação e alteração de senha | Todos | AUTH-004 |
| F-06 | Onboarding: criar organização | Usuário verificado | TEN-001 |
| F-07 | Trocar organização ativa | Membro de 2+ orgs | TEN-003 |
| F-08 | Convidar membro | Owner/Admin | MEM-001 |
| F-09 | Aceitar convite | Convidado | MEM-002 |
| F-10 | Gerir membros (papel, suspensão, remoção) | Owner/Admin | MEM-003, MEM-004 |
| F-11 | Gerir equipes | Owner/Admin/Manager | TEAM-001, TEAM-002 |
| F-12 | Consultar auditoria | Owner/Admin | AUD-002 |
| F-13 | Mudar de plano | Owner | BIL-001 a BIL-004 |
| F-14 | Gerir sessões e dispositivos | Todos | AUTH-008 |
| F-15 | Sair da org / exportar dados / excluir conta | Todos | MEM-005, PRIV-002, PRIV-003 |

### 2.1 Jornada ponta a ponta de referência (base do E2E principal)

```mermaid
sequenceDiagram
    actor A as Ana (Visitante)
    actor B as Bruno (Convidado)
    participant N as Nexora
    participant M as Caixa de e-mail
    A->>N: Cadastro (nome, e-mail, senha, termos)
    N-->>M: E-mail de verificação
    A->>N: Abre link → e-mail verificado
    A->>N: Login
    A->>N: Cria organização "Acme" → Ana é Owner, plano Free
    A->>N: Convida bruno@… como Member
    N-->>M: E-mail de convite
    B->>N: Abre convite → cadastra-se com o mesmo e-mail → verifica → aceita
    N->>N: Membership de Bruno ativo; auditoria registra convite e aceite
    A->>N: Cria equipe "Produto" e adiciona Bruno
    A->>N: Consulta auditoria e vê todos os eventos acima
```

## 3. Máquinas de estado (canônicas)

### 3.1 Conta de usuário
```mermaid
stateDiagram-v2
    [*] --> PendingVerification: cadastro e-mail/senha
    [*] --> Active: cadastro via Google (e-mail verificado)
    PendingVerification --> Active: verifica e-mail
    PendingVerification --> [*]: expurgo após 7 dias sem verificação
    Active --> Deleted: exclusão de conta (PRIV-003)
    Deleted --> [*]
```
O bloqueio temporário por tentativas falhas (lockout) é um atributo da conta, não um estado (AUTH-007).

### 3.2 Sessão
```mermaid
stateDiagram-v2
    [*] --> Active: login
    Active --> Active: refresh (rotação)
    Active --> Revoked: logout · revogação manual · reset/troca de senha · reuso detectado · exclusão de conta
    Active --> Expired: inatividade > 14 d ou idade > 30 d
    Revoked --> [*]
    Expired --> [*]
```

### 3.3 Organização
```mermaid
stateDiagram-v2
    [*] --> Active: criação
    Active --> PendingDeletion: Owner solicita exclusão
    PendingDeletion --> Active: Owner cancela dentro da carência (14 d)
    PendingDeletion --> Deleted: fim da carência → expurgo/anonimização
    Deleted --> [*]
```

### 3.4 Membership
```mermaid
stateDiagram-v2
    [*] --> Active: criação da org (Owner) · aceite de convite
    Active --> Suspended: Admin+ suspende
    Suspended --> Active: Admin+ reativa
    Active --> Removed: Admin+ remove · membro sai
    Suspended --> Removed: Admin+ remove
    Removed --> [*]
```
Um usuário `Removed` pode voltar por **novo convite**: cria-se novo membership, o histórico é preservado.

### 3.5 Convite
```mermaid
stateDiagram-v2
    [*] --> Pending: Admin+ convida
    Pending --> Pending: reenvio (novo token, nova validade)
    Pending --> Accepted: convidado aceita
    Pending --> Declined: convidado recusa
    Pending --> Canceled: Admin+ cancela
    Pending --> Expired: expires_at atingido
    Accepted --> [*]
    Declined --> [*]
    Canceled --> [*]
    Expired --> [*]
```
`Expired` é derivado no momento da leitura/aceite (`expires_at < now`) e materializado por job; o comportamento não depende do job ter rodado.

### 3.6 Assinatura
```mermaid
stateDiagram-v2
    [*] --> Free
    Free --> Active: checkout confirmado (webhook)
    Active --> PastDue: falha de pagamento (webhook)
    PastDue --> Active: pagamento regularizado
    PastDue --> Canceled: fim do período de tolerância
    Active --> Canceled: Owner cancela (efetivo no fim do período)
    Canceled --> Free
```
