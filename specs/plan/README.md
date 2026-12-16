# PLAN-000 — Plano de execução (Fase D)

| Campo | Valor |
|---|---|
| ID | PLAN-000 |
| Status | Em revisão |
| Última revisão | 2026-12-15 |

## 1. Princípios de decomposição
- **Incrementos verticais:** cada milestone entrega fluxos utilizáveis de ponta a ponta (API + UI + testes), não camadas soltas.
- **Tarefas pequenas:** cada tarefa cabe num PR revisável (meta: ≤ 1 dia, ≤ ~400 linhas alteradas fora de código gerado).
- **Spec primeiro:** uma tarefa só começa quando a spec que ela implementa está **Aprovada**.
- **Definição de Pronto (DoD)** por tarefa: critérios de aceite cobertos por testes que passam, autorização e isolamento verificados (quando há dado de tenant), documentação e rastreabilidade atualizadas, pipeline verde.
- **Segurança desde o início:** o harness de testes de isolamento e o de autorização nascem antes do primeiro endpoint de tenant (M3).

## 2. Milestones

```mermaid
flowchart LR
    M0[M0 Fundação] --> M1[M1 Identidade básica]
    M1 --> M2[M2 Sessões]
    M2 --> M3[M3 Tenancy + RLS]
    M3 --> M4[M4 Membros e convites]
    M4 --> M5[M5 Autorização completa]
    M5 --> M6[M6 Equipes]
    M3 --> M7[M7 Auditoria]
    M4 --> M8[M8 Planos e billing]
    M2 --> M9[M9 Login Google]
    M7 --> M10[M10 LGPD]
    M6 --> M11[M11 Release local]
    M8 --> M11
    M9 --> M11
    M10 --> M11
```

| Milestone | Objetivo | Specs | Saída verificável |
|---|---|---|---|
| **M0 Fundação** | Repositório, solução, frontend, Compose, CI, observabilidade básica | 04, 05 (infra), 13, 14, 15, ADR-001/009/010 | `docker compose up` sobe dependências; API responde `/health/ready`; SPA abre em HTTPS; CI verde com testes de exemplo reais |
| **M1 Identidade básica** | Cadastro, verificação, login/logout, senha, anti-abuso básico | AUTH-001–004, AUTH-007 (limites) | E2E cadastro → verificação → login → logout |
| **M2 Sessões** | Refresh com rotação/reuso, revogação ≤ 30 s, dispositivos, reautenticação | AUTH-006, AUTH-008, AUTH-010, AUTH-007 (métricas) | Suíte de segurança de sessão verde; E2E multi-aba |
| **M3 Tenancy + RLS** | Criar org, resolução de tenant, filtros + RLS, seletor de org, config da org | TEN-001–004, AUTHZ-002 (base) | Suíte de isolamento (app + RLS) verde; E2E onboarding |
| **M4 Membros e convites** | Convites completos, aceite, gestão de membros, invariante do Owner, sair da org | MEM-001–005 | E2E convite → aceite; testes de concorrência do último Owner |
| **M5 Autorização completa** | Matriz aplicada em todos os endpoints, UI condicional | AUTHZ-001–003 | Teste que enumera endpoints × papéis verde |
| **M6 Equipes** | Equipes, membros de equipe, escopo do Manager | TEAM-001–002 | E2E equipes |
| **M7 Auditoria** | Gravação transacional (retroativa a M1–M6), consulta, retenção | AUD-001–003 | Todo comando de escrita com teste de evento; tela de auditoria |
| **M8 Planos e billing** | Limites, abstração, adaptador de dev, webhooks | BIL-001–004 | E2E upgrade via adaptador; testes de webhook inválido/duplicado |
| **M9 Login Google** | OIDC com IdP fake em testes | AUTH-005 | Suíte contra IdP fake verde |
| **M10 LGPD** | Exportação, exclusão de conta, exclusão de org | PRIV-001–003, TEN-005 | Testes de anonimização e bloqueio do último Owner |
| **M11 Release local** | Hardening, E2E completo, a11y, performance, runbook | 14, 15, 17, NFR | Checklist ASVS L2, axe zero *serious*, teste de carga de referência, README validado do zero |

> Nota: a gravação de auditoria (AUD-001) é uma dependência transversal. Para não reescrever comandos, a **infraestrutura** de auditoria (tabela, serviço transacional, catálogo) entra em **M1** (T-1.1); M7 entrega consulta, retenção e a verificação de que todos os comandos geram eventos.

## 3. Backlog
O backlog detalhado, com IDs de tarefa, dependências e specs, está em [`backlog.md`](backlog.md). A matriz de rastreabilidade (`../traceability.md`) passa a referenciar esses IDs.

## 4. Riscos de plano
| Risco | Mitigação |
|---|---|
| RLS atrasar M3 por complexidade com EF Core e pooling | Spike T-3.0 com tempo limitado logo no início de M3; plano B documentado em ADR-003 (ativar RLS em modo `ENABLE` só nas tabelas críticas primeiro) |
| E2E instáveis bloquearem o CI | Playwright com dados semeados por API, retries apenas no CI com relatório e quarentena explícita registrada (nunca oculta) |
| Escopo excessivo para uma pessoa | M9 (Google) e M10 (LGPD) podem trocar de ordem ou ser adiados sem afetar o núcleo |
