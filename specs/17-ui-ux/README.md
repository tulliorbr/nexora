# 17 — UI/UX

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADR relacionado (Fase C) | ADR-006 (biblioteca de componentes e roteador) |
| Specs | UX-001 (design system e app shell), UX-002 (mapa de rotas e telas), UX-003 (estados e feedback), UX-004 (acessibilidade e responsividade) — consolidadas neste documento |

---

## UX-001 — Design system e app shell

### 1. Objetivo
Interface profissional, consistente, acessível e responsiva, priorizando usabilidade sobre animação.

### 2. Base técnica
| Item | Decisão |
|---|---|
| Componentes | **shadcn/ui** (código no repo em `frontend/src/components/ui`), construídos sobre **Radix UI** (comportamento WAI-ARIA, foco, teclado) |
| Estilo | **Tailwind CSS v4**, tokens como CSS custom properties (`@theme`) |
| Ícones | `lucide-react`, sempre com rótulo acessível ou `aria-hidden` quando decorativos |
| Tabelas | TanStack Table (headless) + componente `DataTable` próprio |
| Formulários | React Hook Form + Zod + componentes `Form*` do shadcn (associação label/erro/descrição) |
| Toasts | `sonner` (via shadcn), região `aria-live="polite"` |
| Datas | `Intl.DateTimeFormat` pt-BR, fuso do navegador; ISO na API |
| i18n | UI em pt-BR (P-02); strings centralizadas em módulo de mensagens para permitir i18n futura |
| Tema | Claro por padrão, escuro via `prefers-color-scheme` + alternância manual persistida; ambos validados em contraste |

### 3. Tokens (iniciais)
| Grupo | Tokens |
|---|---|
| Cor (semântica) | `background`, `foreground`, `muted`, `muted-foreground`, `primary`, `primary-foreground`, `secondary`, `accent`, `destructive`, `destructive-foreground`, `warning`, `success`, `border`, `input`, `ring` |
| Tipografia | Fonte de sistema (`ui-sans-serif, system-ui…`); escala `xs 12 / sm 14 / base 16 / lg 18 / xl 20 / 2xl 24 / 3xl 30`; corpo 16 px mínimo em inputs (evita zoom no iOS) |
| Espaçamento | escala Tailwind (4 px base) |
| Raio | `sm 4`, `md 6`, `lg 8` |
| Movimento | durações ≤ 200 ms; desativadas com `prefers-reduced-motion` |
| Foco | anel `ring` 2 px com offset, sempre visível em navegação por teclado (`:focus-visible`) |

Contraste mínimo: texto 4.5:1, texto grande e componentes de UI 3:1 (verificado por axe e por teste de tokens).

### 4. App shell
```
┌──────────────────────────────────────────────────────────────┐
│ [≡] Nexora   [Seletor de org ▾]            [?] [Avatar ▾]    │  topo
├─────────────┬────────────────────────────────────────────────┤
│ Dashboard   │  Breadcrumb                                    │
│ Membros     │  Título da página            [Ação primária]   │
│ Convites    │  ───────────────────────────────────────────── │
│ Equipes     │  Conteúdo                                      │
│ Papéis      │                                                │
│ Auditoria*  │                                                │
│ Config.*    │                                                │
│ Plano*      │                                                │
└─────────────┴────────────────────────────────────────────────┘
* itens exibidos conforme permissões (AUTHZ-003)
```
- Link "Pular para o conteúdo" como primeiro elemento focável.
- Landmarks: `header`, `nav` (rótulo "Navegação da organização"), `main`, sem `aside` decorativo.
- Abaixo de 1024 px: navegação lateral vira `Sheet` (drawer) acionado pelo botão de menu; abaixo de 640 px, tabelas viram listas de cartões.
- Seletor de org (TEN-003): combobox com busca, lista orgs com papel, opção "Criar organização"; troca navega para `/o/{slug}` e limpa o cache das queries da org anterior.
- Menu do avatar: Perfil, Segurança, Privacidade, Sair.
- Banner global (abaixo do topo) para: org em `PendingDeletion`, assinatura `PastDue`, org acima do limite do plano, ambiente de desenvolvimento quando aplicável.

---

## UX-002 — Mapa de rotas e telas

Roteador: **TanStack Router** com rotas tipadas por arquivo. Rotas de org sob `/o/$orgSlug`; o loader resolve o slug para `orgId` via lista de orgs do usuário (cache) e, se o usuário não é membro ativo, mostra 404 (sem revelar existência — BR-11).

| Rota | Tela | Acesso | Specs |
|---|---|---|---|
| `/login` | Login (e-mail/senha, Google) | Anônimo | AUTH-003, AUTH-005 |
| `/signup` | Cadastro | Anônimo | AUTH-001 |
| `/signup/check-email` | "Verifique seu e-mail" + reenvio | Anônimo | AUTH-001, AUTH-002 |
| `/verify-email` | Confirmação de e-mail (token no fragmento) | Anônimo | AUTH-002 |
| `/forgot-password` | Esqueci a senha | Anônimo | AUTH-004 |
| `/reset-password` | Redefinir senha (token no fragmento) | Anônimo | AUTH-004 |
| `/invitations/accept` | Aceitar/recusar convite (token no fragmento) | Anônimo → autenticado | MEM-002 |
| `/onboarding` | Criar primeira organização | Autenticado, 0 orgs ou "nova org" | TEN-001 |
| `/orgs` | Seletor de organizações (2+ orgs) | Autenticado | TEN-003 |
| `/o/$orgSlug` | Dashboard da org | Membro | TEN-003 |
| `/o/$orgSlug/members` | Membros (lista, papel, suspender, remover) | Membro (ações por permissão) | MEM-003, MEM-004 |
| `/o/$orgSlug/members/$userId` | Detalhe do membro (equipes, papel, histórico resumido) | Membro | MEM-003 |
| `/o/$orgSlug/invitations` | Convites (pendentes/histórico, convidar, reenviar, cancelar) | `members.invite` | MEM-001 |
| `/o/$orgSlug/teams` | Equipes | Membro | TEAM-001 |
| `/o/$orgSlug/teams/$teamId` | Detalhe da equipe (membros, líderes) | Membro (ações por permissão) | TEAM-002 |
| `/o/$orgSlug/roles` | Papéis e permissões (matriz somente leitura) | Membro | AUTHZ-001, AUTHZ-003 |
| `/o/$orgSlug/audit` | Auditoria | `audit.read` | AUD-002 |
| `/o/$orgSlug/settings` | Configurações gerais (nome, slug, fuso, idioma) | `org.update` (leitura para demais) | TEN-004 |
| `/o/$orgSlug/settings/danger` | Transferir propriedade, sair da org, excluir org | Owner (sair: todos) | MEM-004, MEM-005, TEN-005 |
| `/o/$orgSlug/settings/plan` | Plano, uso e assinatura | `billing.read` (ações: `billing.manage`) | BIL-001, BIL-002 |
| `/account/profile` | Perfil (nome) | Autenticado | AUTH-003 |
| `/account/security` | Senha, métodos de login (Google), sessões | Autenticado | AUTH-004, AUTH-005, AUTH-008 |
| `/account/activity` | Minha atividade de segurança | Autenticado | AUD-002 |
| `/account/privacy` | Exportar dados, excluir conta | Autenticado | PRIV-002, PRIV-003 |
| `/dev-billing/checkout/$sessionId` | Checkout simulado (somente build dev) | Owner | BIL-004 |
| `*` | 404 | Todos | — |

Telas de autenticação usam layout centrado (cartão ≤ 420 px), logotipo, links entre si e mensagens genéricas (AUTH-007).

### Dashboard (conteúdo mínimo R1)
Cartões: nome da org e seu papel; uso do plano (membros/equipes, barras); convites pendentes (se `members.invite`); minhas equipes; atividade recente (últimos 5 eventos, se `audit.read`). Ações rápidas condicionadas a permissões: "Convidar membro", "Criar equipe".

---

## UX-003 — Estados e feedback por tela

### Padrões
| Estado | Padrão |
|---|---|
| Carregando | Skeletons com a forma do conteúdo (listas/tabelas/cartões); botões em envio mostram spinner + texto "Salvando…" e ficam `aria-disabled`; nunca bloquear a página inteira |
| Vazio | Ilustração leve opcional + texto explicativo + ação primária quando o usuário tem permissão (ex.: "Nenhuma equipe ainda — Criar equipe") e texto alternativo quando não tem |
| Erro de carga | Alerta inline com mensagem por `code`, `traceId` copiável ("Código de suporte") e botão "Tentar novamente" |
| Erro de formulário | Erros por campo (de Zod ou de `errors` do servidor), resumo no topo para 2+ erros, foco no primeiro campo inválido |
| Erro de regra de negócio (409) | Mensagem específica por `code` (ex.: `org.last_owner` → "A organização precisa de ao menos um proprietário. Transfira a propriedade antes.") |
| Sem permissão (403) | Ações escondidas na UI; se ocorrer (corrida de papéis), toast "Você não tem mais permissão para isso" + refetch das permissões |
| Não encontrado (404) | Página 404 dentro do shell sem revelar se o recurso existe |
| Sessão expirada | Redireciona ao login com `returnUrl` e mensagem "Sua sessão expirou" |
| Confirmação destrutiva | `AlertDialog`: título com a ação e o alvo ("Remover Bruno Lima da Acme?"), consequências, botão destrutivo com verbo explícito; para ações irreversíveis de alto impacto (excluir org, excluir conta, transferir propriedade), digitar o nome/e-mail para habilitar |
| Sucesso | Toast curto e específico ("Convite enviado para b***@…"); para criação, navega/realça o item criado |
| Conflito de edição (412) | Diálogo "Este item foi alterado por outra pessoa" com opção de recarregar |
| Limite do plano | Mensagem com uso/limite e, para Owner, link "Ver planos" |
| Offline/rede | Toast "Sem conexão" e retry automático do TanStack Query para leituras; mutações não são repetidas automaticamente |

### Matriz por tela (obrigatórios)
| Tela | Loading | Vazio | Erro | Confirmação | Sucesso |
|---|---|---|---|---|---|
| Login/Cadastro/Reset | botão | — | inline + genérico | — | navegação/tela |
| Onboarding | botão | — | inline (`org.slug_taken`) | — | toast + dashboard |
| Seletor de org | skeleton | "Você não participa de nenhuma organização" + criar | alerta | — | navegação |
| Dashboard | skeleton cartões | cartões com CTA | alerta por cartão | — | — |
| Membros | skeleton tabela | só o Owner → CTA convidar | alerta | papel, suspender, remover | toast |
| Convites | skeleton | "Nenhum convite pendente" + convidar | alerta | cancelar | toast (enviado/reenviado/cancelado) |
| Equipes / detalhe | skeleton | "Nenhuma equipe" + criar | alerta | excluir equipe, remover membro | toast |
| Papéis | skeleton | — | alerta | — | — |
| Auditoria | skeleton | "Nenhum evento no período" + limpar filtros | alerta | — | — |
| Configurações | skeleton form | — | inline + 412 | mudar slug (avisa que links mudam) | toast |
| Zona de perigo | — | — | inline | transferir, sair, excluir (digitar nome) | toast/navegação |
| Plano | skeleton | — | alerta, `billing.provider_unavailable` | cancelar assinatura | polling + toast |
| Segurança/Sessões | skeleton | — | alerta | encerrar sessão(ões), desvincular Google | toast |
| Privacidade | botão | — | inline | excluir conta (digitar e-mail + senha) | download / tela final |

---

## UX-004 — Acessibilidade e responsividade

### Requisitos
| ID | Requisito |
|---|---|
| UX-004.FR-01 | WCAG 2.2 AA nas telas da matriz acima (NFR-A11Y-01). |
| UX-004.FR-02 | Toda interação operável por teclado; ordem de foco lógica; diálogos com foco preso e retorno ao gatilho (Radix). |
| UX-004.FR-03 | Ao navegar entre rotas, o foco vai para o `h1` da página e o título do documento é atualizado (`Página — Org — Nexora`); mudança anunciada. |
| UX-004.FR-04 | Erros de formulário com `aria-invalid`, `aria-describedby` e resumo com links para os campos. |
| UX-004.FR-05 | Tabelas com `caption` (visualmente oculto se necessário), cabeçalhos `th` com `scope`; ordenação anunciada (`aria-sort`). |
| UX-004.FR-06 | Alvos de toque ≥ 24×24 px (WCAG 2.5.8), preferencialmente 44×44 em mobile. |
| UX-004.FR-07 | Layout de 320 px (reflow sem rolagem horizontal) a 1920 px; breakpoints `sm 640`, `md 768`, `lg 1024`, `xl 1280`. |
| UX-004.FR-08 | Não depender só de cor (estados com ícone/texto: "Suspenso", "Expirado"). |
| UX-004.FR-09 | Toasts não são o único meio de informar erro crítico; não somem enquanto focados/hover; duração ≥ 5 s. |
| UX-004.FR-10 | `prefers-reduced-motion` respeitado; nenhum conteúdo pisca. |
| UX-004.FR-11 | Idioma do documento `lang="pt-BR"`. |

### Critérios de aceite (UX)
- **UX.AC-01** — Cada rota da tabela UX-002 tem teste E2E com `@axe-core/playwright` sem violações *serious/critical* em tema claro e escuro.
- **UX.AC-02** — Jornada F-01→F-09 (cadastro, verificação, onboarding, convite, aceite) concluída **apenas com teclado** em teste E2E.
- **UX.AC-03** — Em viewport 360×740, todas as telas da matriz não têm rolagem horizontal (`document.documentElement.scrollWidth <= innerWidth`) e a navegação abre como drawer.
- **UX.AC-04** — Navegar entre rotas move o foco para o `h1` e atualiza `document.title` (teste de componente do layout).
- **UX.AC-05** — Todo diálogo destrutivo: foco inicial no botão de cancelar, Esc fecha e devolve o foco ao gatilho, ação descrita com o alvo (teste de componente).
- **UX.AC-06** — Itens de navegação e ações condicionadas a permissões aparecem/desaparecem conforme o papel (teste parametrizado com as permissões de AUTHZ-003).
- **UX.AC-07** — Cada tela da matriz UX-003 tem testes de componente para loading, vazio (quando aplicável) e erro com `traceId` exibido.
- **UX.AC-08** — Teste de tokens verifica contraste ≥ 4.5:1 dos pares `foreground/background`, `primary-foreground/primary`, `destructive-foreground/destructive`, `muted-foreground/background` nos dois temas.
- **UX.AC-09** — Mensagens de erro exibidas são mapeadas por `code` (teste que garante que todo `code` do catálogo API-000 §4 consumido pela SPA tem mensagem pt-BR).
- **UX.AC-10** — Bundle inicial ≤ 250 KB gzip, rotas de org carregadas sob demanda (NFR-PERF-05).

### Estratégia de testes
| Caso | Tipo |
|---|---|
| Componentes base (Form, DataTable, AlertDialog, OrgSwitcher) com axe | Vitest + RTL + vitest-axe |
| Estados por tela | Vitest + MSW |
| Navegação por teclado, reflow, temas | Playwright |
| Contraste dos tokens | Unit (TS) |

### Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
