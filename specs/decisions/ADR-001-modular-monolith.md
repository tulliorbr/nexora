# ADR-001 — Monólito modular e fronteiras de módulo

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | ARCH-000 §4–§9, NFR-MNT-01, DATA-000 §5 |

## Contexto
Produto de porte pequeno a médio, um desenvolvedor, execução local (D-003), forte necessidade de consistência transacional entre operação, auditoria e outbox (NFR-CON-01). Ao mesmo tempo, o projeto deve demonstrar separação de responsabilidades e fronteiras claras.

## Decisão
1. Um único deployable **ASP.NET Core 10** (`Nexora.Api`) contendo os módulos Identity, Organizations, Teams, Audit, Billing e Notifications, mais `Nexora.BuildingBlocks`.
2. **Um projeto por módulo**, com pastas `Domain/`, `Application/`, `Infrastructure/`, `Endpoints/`; projeto `*.Contracts` só para módulos consumidos por outros. Tudo `internal`, exceto o registro do módulo e os contratos.
3. Comunicação entre módulos só por `Contracts` (interfaces síncronas in-process) ou **eventos de domínio** despachados dentro da mesma transação. Proibido acessar entidades, DbContexts ou tabelas de outro módulo.
4. **Um DbContext por módulo em runtime**, compartilhando conexão e transação via unit of work. Um `MigrationsDbContext` agregado só para migrations (DATA-000 §5).
5. **Sem MediatR e sem AutoMapper**: ambos passaram a ter licença comercial em 2025 e a indireção não se paga neste porte. Os endpoints injetam handlers concretos; o mapeamento é explícito.
6. Fronteiras verificadas por **NetArchTest** no CI.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Microserviços | Escala/deploy independentes | Transações distribuídas, broker, observabilidade e infra muito maiores | Prematuro; contraria "sem infraestrutura complexa" |
| Monólito em camadas único (sem módulos) | Mais simples no início | Acoplamento cresce; fronteiras não demonstradas | Perde o objetivo de modularidade |
| Clean Architecture com 4 projetos por módulo | Separação física forte | ~24 projetos, cerimônia alta | Pastas + testes de arquitetura dão o mesmo controle |
| Um único DbContext para tudo | Transação trivial | Qualquer módulo enxerga todas as tabelas | Contexto por módulo + transação compartilhada preserva a fronteira |
| MediatR (versão antiga, OSS) | Pipeline behaviors | Versão congelada, dependência sem futuro | Endpoint filters cobrem os cross-cutting |

## Consequências
- **Positivas:** transações ACID simples; um processo para depurar; extração futura de um módulo é viável, porque os contratos já existem.
- **Negativas:** escala só vertical/horizontal do conjunto; disciplina de fronteira depende dos testes de arquitetura.
- **Verificar:** NetArchTest (sem referências a internals de outro módulo; Domain sem dependência de EF/ASP.NET; sem ciclos); teste que lista entidades mapeadas por DbContext de módulo.
