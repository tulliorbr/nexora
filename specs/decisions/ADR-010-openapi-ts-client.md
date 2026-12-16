# ADR-010 — Cliente TypeScript gerado a partir do OpenAPI

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | 12-api-contracts, NFR-MNT-04, ARCH-000 §6 e §13 |

## Contexto
O contrato REST deve ser documentado em OpenAPI e consumido pelo frontend sem divergência silenciosa entre backend e frontend.

## Decisão
1. **Backend:** OpenAPI nativo do ASP.NET Core 10 (`Microsoft.AspNetCore.OpenApi`, documento 3.1) com transformers para: esquema de segurança por cookie, `ProblemDetails` padrão em todas as respostas de erro, enum como string, exemplos. UI **Scalar** (`Scalar.AspNetCore`) em `/api/docs`, só em `Development`.
2. **Geração no build:** `Microsoft.Extensions.ApiDescription.Server` gera `contracts/openapi.json` no `dotnet build`. O arquivo é **versionado**.
3. **Frontend:** `openapi-typescript` gera `src/shared/api/schema.d.ts` (só tipos, zero runtime); `openapi-fetch` (~6 KB) é o cliente tipado, com middlewares de CSRF e sessão (ARCH-000 §13). Hooks TanStack Query escritos à mão por feature sobre o cliente (controle de query keys e invalidação).
4. **Verificação no CI:** `dotnet build` + `npm run api:generate` → `git diff --exit-code contracts/ frontend/src/shared/api/`. Divergência falha o pipeline (NFR-MNT-04).
5. **Validação:** **FluentValidation** no backend (endpoint filter → `400 validation.failed` com `errors` por campo); **Zod** no frontend. Regras críticas duplicadas são verificadas por **vetores de teste compartilhados** em `contracts/test-vectors/*.json` (ex.: senhas válidas/inválidas da AUTH-001.BR-01), consumidos pelas duas suítes.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Orval (gera hooks TanStack Query) | Menos código manual | Hooks gerados engessam keys/invalidação; mais runtime | Controle explícito do cache |
| Kiota | Oficial Microsoft | Runtime pesado, ergonomia ruim em React | Bundle |
| Swashbuckle | Maduro | Substituído pelo OpenAPI nativo no .NET 9+ | Nativo basta |
| Zod gerado do OpenAPI | Uma fonte de validação | Mensagens/UX de formulário ruins; regras ricas não cabem no schema | Vetores compartilhados cobrem o risco |
| Validação nativa do .NET 10 (DataAnnotations) | Sem dependência | Regras condicionais e mensagens customizadas são verbosas | FluentValidation é Apache-2.0 e expressivo |

## Consequências
- **Positivas:** quebra de contrato detectada no CI; tipos de request/response sempre corretos no frontend.
- **Negativas:** `openapi.json` e `schema.d.ts` versionados geram diffs extras em PRs (aceito, porque tornam o contrato visível na revisão).
- **Verificar:** job de contrato; teste de que todo endpoint documenta respostas de erro `application/problem+json`.
