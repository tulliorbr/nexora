# NFR-000 — Requisitos não funcionais

| Campo | Valor |
|---|---|
| ID | NFR-000 |
| Status | Em revisão |
| Última revisão | 2026-12-15 |

Cada NFR tem uma **verificação** automatizável ou um procedimento documentado. Specs de funcionalidade referenciam estes IDs e podem acrescentar metas mais estritas.

## 1. Segurança (NFR-SEC)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-SEC-01 | Isolamento entre orgs em duas camadas: filtro na aplicação **e** RLS no PostgreSQL (D-002). | Suíte de isolamento por endpoint; testes de RLS com o filtro da aplicação desligado |
| NFR-SEC-02 | Autorização no backend em 100% dos endpoints; endpoint sem política declarada não sobe. | Teste que enumera endpoints e exige metadado de autorização |
| NFR-SEC-03 | Tokens de sessão nunca acessíveis ao JavaScript (cookies `HttpOnly`) nem guardados em `localStorage`/`sessionStorage`. | Teste de API (atributos dos cookies) + E2E que inspeciona o storage |
| NFR-SEC-04 | Proteção CSRF em todos os métodos que alteram estado, inclusive login (login CSRF). | Testes de API sem/com header antiforgery |
| NFR-SEC-05 | Senhas com hash adaptativo: PBKDF2-HMAC-SHA512 do ASP.NET Core Identity v3 com **≥ 210.000 iterações**, acima do padrão de 100.000 do Identity, conforme a recomendação OWASP vigente. Hashes antigos são re-hasheados no login. | Teste unitário do configurador |
| NFR-SEC-06 | Tokens de uso único (verificação, reset, convite, refresh) com ≥ 256 bits de entropia, guardados só como hash SHA-256. **Exceção documentada (ADR-007):** o link com token fica no payload da outbox apenas até o envio do e-mail e é removido em seguida. | Testes unitários + inspeção do schema + teste de que o payload é limpo após envio |
| NFR-SEC-07 | Respostas uniformes em fluxos sujeitos a enumeração (cadastro, esqueci a senha, reenvio de verificação, login). | Testes de API comparando corpo/status; teste de tempo com tolerância |
| NFR-SEC-08 | Headers de segurança: CSP restritiva, `X-Content-Type-Options`, `Referrer-Policy: strict-origin-when-cross-origin`, `frame-ancestors 'none'`, HSTS (fora de dev). | Teste de API |
| NFR-SEC-09 | Segredos fora do repositório (user-secrets/variáveis de ambiente/`.env` ignorado); varredura de segredos no CI. | Job de secret scanning |
| NFR-SEC-10 | Dependências sem vulnerabilidades conhecidas de severidade alta/crítica sem justificativa registrada. | `dotnet list package --vulnerable`, `npm audit`, Dependabot |
| NFR-SEC-11 | Revogação de sessão efetiva em ≤ 30 s (D-010). | Teste de integração com relógio controlado |
| NFR-SEC-12 | Referência de verificação: OWASP ASVS 5.0 nível 2 para autenticação, sessão, controle de acesso e validação. | Checklist em `14-testing` |

## 2. Consistência (NFR-CON)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-CON-01 | Operação de negócio, evento de auditoria e mensagens de outbox gravados na mesma transação. | Teste de integração que força falha após a escrita e verifica rollback total |
| NFR-CON-02 | Invariantes sob concorrência (último Owner, limites, convite único, rotação de refresh) garantidas por lock/constraint, não só por checagem na aplicação. | Testes de concorrência com N requisições paralelas |
| NFR-CON-03 | Atualizações concorrentes do mesmo recurso usam concorrência otimista; conflito → 409 `concurrency.conflict`. | Teste de API |
| NFR-CON-04 | POSTs sensíveis aceitam `Idempotency-Key`; repetição devolve a resposta original por 24 h. | Teste de API |

## 3. Performance (NFR-PERF)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-PERF-01 | p95 < 300 ms nas leituras paginadas, com dataset de referência de 10 mil membros e 1 milhão de eventos de auditoria numa org, na máquina local de referência. | Teste de carga leve (k6) sob demanda, não bloqueante no CI |
| NFR-PERF-02 | Listas potencialmente grandes usam paginação por cursor; `limit` padrão 25, máximo 100. | Testes de contrato |
| NFR-PERF-03 | Nenhuma consulta N+1 nos endpoints de lista. | Teste de integração contando comandos SQL por request |
| NFR-PERF-04 | Índices compostos começando por `organization_id` em todas as tabelas de tenant. | Teste de schema |
| NFR-PERF-05 | Bundle inicial do frontend ≤ 250 KB gzip; rotas carregadas sob demanda. | Verificação de tamanho no CI |

## 4. Acessibilidade e responsividade (NFR-A11Y)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-A11Y-01 | WCAG 2.2 nível AA nos fluxos críticos (autenticação, onboarding, membros, convites, equipes, auditoria, plano). | axe em testes de componente e E2E: zero violações *serious*/*critical* |
| NFR-A11Y-02 | Toda funcionalidade operável por teclado, com foco visível e ordem lógica; diálogos prendem e devolvem o foco. | Testes RTL/Playwright com teclado |
| NFR-A11Y-03 | Erros de formulário anunciados (associação `aria-describedby`, foco no primeiro erro). | Testes de formulário |
| NFR-A11Y-04 | Layout funcional de 360 px a 1920 px; sem rolagem horizontal em 320 px CSS (reflow). | E2E em viewports móvel e desktop |
| NFR-A11Y-05 | Respeita `prefers-reduced-motion` e contraste mínimo 4.5:1. | axe + revisão |

## 5. Disponibilidade e recuperação (NFR-AVL)

Contexto: desenvolvimento e execução **locais** (D-003). Não há SLA.

| ID | Requisito | Verificação |
|---|---|---|
| NFR-AVL-01 | API stateless (exceto cache em memória descartável); reinício não perde sessões. | Teste: reinicia a API e a sessão continua válida |
| NFR-AVL-02 | Worker de outbox com retry exponencial, limite de tentativas e dead-letter consultável. | Testes de integração |
| NFR-AVL-03 | Falha de dependência (SMTP fora) não quebra a operação principal. | Teste com SMTP indisponível |
| NFR-AVL-04 | Backup/restore local documentado (`pg_dump`/`pg_restore`) e testado uma vez por release. | Runbook em `15-deployment` |
| NFR-AVL-05 | Encerramento gracioso: requests em andamento concluem e o worker termina a mensagem atual. | Teste manual documentado |

## 6. Observabilidade (NFR-OBS)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-OBS-01 | Logs estruturados JSON com `trace_id`, `span_id`, `user_id` (quando houver), `org_id` (quando houver). | Teste que captura log de um request |
| NFR-OBS-02 | Traces OpenTelemetry cobrindo HTTP de entrada, banco, HTTP de saída e worker de outbox (propagando o contexto da operação de origem). | Teste com exportador em memória |
| NFR-OBS-03 | Métricas de negócio e segurança: logins (sucesso/falha), reuso de refresh, convites, limites atingidos, falhas de webhook, profundidade da outbox. | Teste com exportador em memória |
| NFR-OBS-04 | Nenhum segredo/token/senha/cookie em logs, traces ou auditoria; e-mails mascarados nos logs. | Teste que varre a saída de log de fluxos de autenticação |
| NFR-OBS-05 | `traceId` presente em toda resposta de erro (`ProblemDetails`). | Teste de contrato |

## 7. Manutenibilidade (NFR-MNT)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-MNT-01 | Fronteiras entre módulos verificadas por testes de arquitetura. | NetArchTest no CI |
| NFR-MNT-02 | Formatação e análise estática obrigatórias (`dotnet format`, analyzers com warnings como erro; ESLint + Prettier + `tsc --noEmit`). | CI |
| NFR-MNT-03 | Testes ignorados/desabilitados aparecem no relatório do CI e exigem referência a issue. | Script de verificação no CI |
| NFR-MNT-04 | Cliente TypeScript gerado do OpenAPI; CI falha se houver divergência. | Job de contrato |
| NFR-MNT-05 | Toda mudança comportamental tem spec atualizada e linha na matriz de rastreabilidade. | Revisão + checklist de PR |

## 8. Migrations e schema (NFR-MIG)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-MIG-01 | Migrations versionadas (EF Core), aplicadas por bundle/ferramenta dedicada, nunca automaticamente no startup em produção. | Revisão + CI |
| NFR-MIG-02 | CI aplica todas as migrations do zero num PostgreSQL real e verifica que o modelo não tem mudanças pendentes. | Job de migrations |
| NFR-MIG-03 | Mudanças incompatíveis seguem expand → migrate → contract. | Checklist de PR |
| NFR-MIG-04 | Políticas RLS, roles e grants versionados em migrations e testados. | Testes de RLS |
| NFR-MIG-05 | Seed de desenvolvimento idempotente e separado das migrations; dados de demonstração gerados por comando explícito. | Teste do seed |

## 9. Privacidade e LGPD (NFR-PRIV)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-PRIV-01 | Inventário de dados pessoais mantido (PRIV-001) e atualizado a cada mudança de schema com dado pessoal. | Checklist de PR |
| NFR-PRIV-02 | Retenções aplicadas por jobs: sessões encerradas (90 d), convites finalizados (30 d), contas não verificadas (7 d), auditoria por plano. | Testes de integração dos jobs |
| NFR-PRIV-03 | Exportação de dados do titular em JSON legível por máquina. | PRIV-002 |
| NFR-PRIV-04 | Exclusão de conta com anonimização dos vínculos históricos. | PRIV-003 |
| NFR-PRIV-05 | Nenhuma afirmação de conformidade jurídica na UI ou na documentação. | Revisão |

## 10. Ambiente local (NFR-ENV)

| ID | Requisito | Verificação |
|---|---|---|
| NFR-ENV-01 | Pré-requisitos: Docker, .NET SDK 10, Node 24. Um comando sobe as dependências; um comando sobe tudo. | CI executa o caminho do README |
| NFR-ENV-02 | Ambiente local sobre HTTPS com certificado de desenvolvimento (D-005). | Smoke test local |
| NFR-ENV-03 | Suíte padrão de testes sem serviços externos reais (Google, SMTP real, provedor de pagamento). | CI sem acesso a segredos externos |
| NFR-ENV-04 | Testes determinísticos: relógio (`TimeProvider`), geradores aleatórios e IDs injetáveis nos testes. | Revisão + execução repetida no CI |
