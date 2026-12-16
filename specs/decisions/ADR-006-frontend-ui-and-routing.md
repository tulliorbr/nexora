# ADR-006 — Biblioteca de componentes e roteador do frontend

| Campo | Valor |
|---|---|
| Status | Proposta (recomendação aceita como premissa em D-006) |
| Data | 2026-12-15 |
| Specs relacionadas | UX-001, NFR-A11Y-01…05, NFR-PERF-05, ARCH-000 §13 |

## Contexto
O frontend precisa de componentes acessíveis e consistentes (WCAG 2.2 AA), visual profissional, bundle enxuto e roteamento com contexto de org na URL (`/o/$orgSlug/...`). Stack obrigatória: React + TS + Vite, TanStack Query, React Hook Form + Zod.

## Decisão
1. **shadcn/ui** sobre **Radix UI primitives** + **Tailwind CSS v4**:
   - os primitives Radix implementam padrões WAI-ARIA (diálogo, menu, combobox, tabs) com foco e teclado corretos;
   - os componentes são **copiados para o repositório** (`src/shared/ui`), versionados e ajustáveis, sem dependência de tema fechado;
   - complementos: `lucide-react` (ícones), `sonner` (toasts com `aria-live`), TanStack Table (tabelas de membros/auditoria).
2. **TanStack Router** com rotas **file-based** e tipadas (plugin Vite):
   - parâmetros e search params tipados e validados com Zod (filtros de auditoria na URL);
   - `beforeLoad`/`loader` integrados ao `QueryClient` (`ensureQueryData`), sem waterfall;
   - code splitting automático por rota (NFR-PERF-05).
3. Tema claro/escuro com tokens CSS; contraste validado por axe.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Mantine | Muito completo, rápido de usar | Estilo próprio, dependência maior, menos controle do markup | shadcn dá controle e acessibilidade equivalentes |
| MUI | Maduro | Pesado, estética marcada, customização trabalhosa | Bundle e visual |
| React Aria Components | Acessibilidade de referência | Mais trabalho visual do zero | Prazo; Radix basta para AA |
| React Router v7 | Popular, estável | Tipagem de params/search menos forte no modo SPA | TanStack Router integra melhor com TanStack Query e tipos |

## Consequências
- **Positivas:** componentes acessíveis sob nosso controle; URLs tipadas; integração natural com o cache.
- **Negativas:** componentes copiados exigem manutenção manual em atualizações; TanStack Router tem comunidade menor que React Router.
- **Verificar:** axe sem violações *serious/critical* nos fluxos críticos; testes de teclado nos diálogos; limite de bundle no CI.
