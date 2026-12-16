# ADR-002 — Modelo de autenticação

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | 06-authentication (README, AUTH-001…009), ARCH-000 §8, DATA-000 §3.1 |

## Contexto
Requisitos: access token curto, refresh com rotação e detecção de reuso, revogação rápida (D-010), nada sensível acessível a JS, login Google sem OAuth próprio, proteção contra abuso, caminho futuro para passkeys. SPA e API na mesma origem (ADR-005).

## Decisão

### 1. Transporte: cookies HttpOnly
Access token em `__Host-nx_at` e refresh token em `__Secure-nx_rt` (`Path=/api/v1/auth`), ambos `HttpOnly; Secure; SameSite=Strict` (06-authentication §2.1).

### 2. Access token: JWT **ES256**
- Emitido com `JsonWebTokenHandler` (Microsoft.IdentityModel), validado por `AddJwtBearer` com `OnMessageReceived` lendo o cookie. Claims: `sub`, `sid`, `iat`, `exp`, `jti`; `iss`/`aud` fixos; 10 min.
- **ES256 (ECDSA P-256)** em vez de HS256: separa a chave de assinatura da de verificação, o que permite que componentes futuros (gateway, outro serviço) verifiquem sem poder emitir; o segredo nunca precisa ser compartilhado; tokens são pequenos; o custo de CPU é irrelevante nesse volume. HS256 seria aceitável num serviço único, mas fecha essa porta sem ganho real.
- **Rotação por `kid`:** `Authentication:Jwt:SigningKeys[]` com status `Active` (uma) e `VerifyOnly` (zero ou mais). Procedimento: adicionar a nova como `VerifyOnly` → promover para `Active` → depois de 10 min (vida do access), remover a antiga. As chaves vêm em PEM de user-secrets/variáveis de ambiente; `Nexora.Tools keys generate` cria pares em dev. `alg` permitido fixado em `ES256` (rejeita `none`/HS*).
- Validação adicional por request: sessão `sid` ativa, com cache em memória de 30 s (`SessionValidationMiddleware`).

### 3. Refresh token opaco com família = sessão
256 bits, SHA-256 no banco, rotação com atualização condicional, janela de tolerância de 10 s e reuso → revogação da sessão (AUTH-006). Unicidade de "token vivo por família" garantida por índice parcial (DATA-000 §3.1).

### 4. Uso **parcial** do ASP.NET Core Identity
- **Reutilizamos:** `PasswordHasher<User>` (formato v3, PBKDF2-HMAC-SHA512, `IterationCount = 210_000`, rehash automático via `PasswordVerificationResult.SuccessRehashNeeded`); os handlers oficiais `JwtBearer`, `OpenIdConnect` e `Cookies` (só o esquema temporário `External`); `IAntiforgery`.
- **Não usamos** `AddIdentity`/`AddIdentityCore`, `UserManager`, `SignInManager` nem as tabelas `AspNet*`. Motivos: tokens do Identity são stateless (não são de uso único nem invalidáveis individualmente); o lockout do Identity não tem progressão; sessões e refresh tokens são próprios; as tabelas de roles/claims seriam inúteis (a autorização é por membership, ADR-004). O schema `identity` é nosso (DATA-000 §3.1).
- Normalização de e-mail própria (`EmailNormalizer`: trim, NFC, minúsculas invariantes, BR-14), em vez do `UpperInvariantLookupNormalizer`.

### 5. Login Google: `AddOpenIdConnect` genérico
Authority `https://accounts.google.com` com discovery, `ResponseType=code`, `UsePkce=true`, escopos `openid email profile`, `SaveTokens=false`, `SignInScheme="External"` (cookie temporário de 10 min). Após o handler validar o callback (`CallbackPath=/api/v1/auth/external/google/callback`), ele redireciona para `/api/v1/auth/external/google/complete`. Esse endpoint nosso lê o principal `External`, aplica as regras de AUTH-005.FR-04, cria a sessão, faz `SignOut("External")` e redireciona para a SPA. Usa-se o handler OIDC genérico (não o `AddGoogle`, que é OAuth 2.0 puro) para obter e validar o `id_token` com `email_verified` e `nonce`.

### 6. IdP fake para testes
**`ghcr.io/navikt/mock-oauth2-server`** via Testcontainers nos testes de integração e como perfil `oidc-mock` do Compose para dev sem credenciais Google. Ele implementa discovery, Authorization Code + PKCE, `nonce` e claims configuráveis por request (inclusive `email_verified=false`). A configuração `Authentication:Google:Authority` aponta para ele em `Test`/`Development`.

### 7. Rate limiting e lockout
`Microsoft.AspNetCore.RateLimiting` com políticas nomeadas e partições em memória (AUTH-007). Lockout progressivo implementado no domínio (`LockoutPolicy`) sobre colunas de `identity.users`.

### 8. Rótulo de dispositivo
Pacote **`UAParser`** (port C# do ua-parser, Apache-2.0) para derivar "Navegador no SO" (AUTH-008), encapsulado em `IUserAgentParser` para troca futura.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Sessão server-side pura (cookie opaco) | Revogação imediata, simples | Não atende o requisito explícito de access curto + refresh rotacionado | Requisito do produto |
| OpenIddict como authorization server | Padrões completos (OAuth/OIDC server) | Pesado para first-party; mais superfície | Só se surgir API pública para terceiros |
| `MapIdentityApi` (bearer do Identity) | Pronto | Token proprietário, sem rotação/detecção de reuso, normalmente em storage JS | Não atende |
| Identity completo (UserManager/SignInManager) | Muito pronto, passkeys do .NET 10 integrados | Tabelas e comportamentos que conflitam com nossas regras (tokens de uso único, lockout progressivo, sessões próprias) | Custo de contornar > benefício |
| HS256 | Simples | Chave simétrica compartilhada; fecha a porta para verificação por terceiros | ES256 tem o mesmo custo operacional |
| Keycloak / Auth0 / Clerk | Pouco código | Esconde as competências a demonstrar; container pesado ou serviço pago | Objetivo do projeto |
| `AddGoogle` (OAuth) | Mais curto | Sem `id_token`/`nonce`; depende de chamada ao userinfo | OIDC é mais forte e testável com o mock |

## Consequências
- **Positivas:** controle total das regras de sessão; nenhuma tabela ociosa; testes determinísticos com relógio e IdP fake.
- **Negativas:** mais código próprio de sessão, que exige testes rigorosos (AUTH-006 tem 12 ACs). Passkeys (AUTH-009) não virão "de graça" do Identity: usar `Fido2NetLib` ou adaptar o suporte do .NET 10 quando chegar a hora.
- **Verificar:** testes de atributos de cookie, `alg` rejeitado, rotação de chave (token assinado por chave `VerifyOnly` ainda válido; chave removida → 401), reuso, iteração do hash.
