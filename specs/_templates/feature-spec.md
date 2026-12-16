# <ID> — <Título>

| Campo | Valor |
|---|---|
| ID | <ÁREA-NNN> |
| Status | Rascunho \| Em revisão \| Aprovada \| Em implementação \| Concluída \| Substituída |
| Release | R1 \| R2 \| Futuro |
| Milestone | M<n> |
| Dependências | <IDs de specs> |
| Última revisão | AAAA-MM-DD |

## 1. Objetivo
Uma ou duas frases: que problema resolve e para quem.

## 2. Contexto e escopo
- **Dentro do escopo:** …
- **Fora do escopo:** … (com destino: R2, outra spec, nunca)

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|

## 4. Requisitos funcionais
| ID | Requisito | Prioridade (MUST/SHOULD/COULD) |
|---|---|---|
| <ID>.FR-01 | … | MUST |

## 5. Regras de negócio
Referenciar `BR-xx` do catálogo ou definir regras locais `<ID>.BR-01`.

## 6. Requisitos não funcionais relevantes
Referenciar `NFR-xxx` e acrescentar metas específicas.

## 7. Fluxos
### 7.1 Fluxo principal
### 7.2 Fluxos alternativos
(diagrama de sequência Mermaid quando houver mais de dois participantes)

## 8. Cenários de erro e limites
| Situação | Resposta HTTP | Código de erro | Comportamento |
|---|---|---|---|

## 9. Critérios de aceite
Formato Dado/Quando/Então, cada um verificável por teste automatizado.
- **<ID>.AC-01** — Dado …, quando …, então ….

## 10. Contratos (API)
Método, rota, request, response, códigos de erro. O OpenAPI gerado é a fonte final; esta seção é o contrato de intenção.

## 11. Impacto no modelo de dados
Tabelas/colunas/índices/constraints novos ou alterados.

## 12. Autorização e segurança
Quem pode, como o tenant é aplicado, dados sensíveis, auditoria gerada, ameaças consideradas.

## 13. Estratégia e casos de teste
| Caso | Tipo (unit/integração/API/E2E/a11y) | Cobre |
|---|---|---|

## 14. Dependências e riscos
## 15. Histórico de mudanças
| Data | Mudança | Motivo |
|---|---|---|
