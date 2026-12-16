# ADR-005 — Mesma origem SPA/API e proteção CSRF

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | 06-authentication §2.4–2.5, D-003, D-004, D-005, NFR-SEC-03/04/08 |

## Contexto
A sessão vive em cookies HttpOnly (ADR-002). Cookies em contexto cross-site exigem `SameSite=None`, CORS com credenciais e expõem mais superfície a CSRF. O desenvolvimento é só local (D-003), sem domínio. Navegadores tratam `localhost` de forma inconsistente para cookies `Secure` sem HTTPS.

## Decisão
1. **Mesma origem sempre:**
   - dev: SPA no Vite `https://localhost:5173` com `server.proxy['/api'] → https://localhost:5001` (`changeOrigin: false`, `secure: false` para o certificado dev). Cookies são emitidos para `localhost:5173` do ponto de vista do navegador.
   - Compose `full`: a API serve os estáticos da SPA (`UseStaticFiles` + fallback `index.html` para rotas fora de `/api`) em `https://localhost:8443`.
   - futuro deploy: mesmo domínio (API serve a SPA ou proxy reverso reescreve `/api`).
2. **CORS desabilitado** (nenhuma política registrada).
3. **HTTPS local** com o certificado de desenvolvimento do .NET (`dotnet dev-certs https --trust`), exportado em PEM para o Vite e montado no container da API (`infra/scripts/export-dev-cert`).
4. **CSRF em duas camadas:** `SameSite=Strict` nos cookies de sessão + **ASP.NET Core Antiforgery** com cookie interno HttpOnly e token de request exposto no cookie legível `XSRF-TOKEN`; a SPA envia `X-XSRF-TOKEN` em `POST/PUT/PATCH/DELETE`. Validação por middleware próprio (`IAntiforgery.ValidateRequestAsync`) para todo `/api` com métodos inseguros, inclusive login/signup/refresh (login CSRF), exceto endpoints marcados `[SkipAntiforgery]` (webhooks com HMAC). O par é renovado em `GET /auth/csrf`, após login e após logout, porque o token antiforgery é vinculado à identidade.
5. **Headers de segurança** (NFR-SEC-08): CSP `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'` (necessário para Radix/Tailwind em runtime; reavaliado depois), `img-src 'self' data:`, `connect-src 'self'`, `frame-ancestors 'none'`, `base-uri 'self'`, `form-action 'self' https://accounts.google.com`; em dev, o Vite precisa de `ws:` para HMR, então usa CSP relaxada só no dev server.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Origens separadas + CORS com credenciais + `SameSite=None` | Deploys independentes (CDN) | Mais superfície CSRF, bloqueio de cookies de terceiros | Perde a principal barreira |
| HTTP em `localhost` | Sem certificado | `Secure`/`__Host-` com comportamento inconsistente entre navegadores (Safari) | D-005 |
| Só SameSite, sem token | Simples | Depende do navegador; subdomínios irmãos são same-site | Defesa em profundidade |
| Token CSRF no corpo / double-submit próprio | — | Reimplementar o que o Antiforgery já faz | Biblioteca consolidada |

## Consequências
- **Positivas:** cookies first-party, CSP simples, sem CORS.
- **Negativas:** passo extra de certificado no setup local (documentado e automatizado por script); SPA e API acopladas no deploy (aceito).
- **Verificar:** testes de API sem/com `X-XSRF-TOKEN`; teste de que nenhum header CORS é emitido; E2E em Chromium, Firefox e WebKit sobre HTTPS local.
