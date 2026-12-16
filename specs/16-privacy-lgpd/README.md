# 16 — Privacidade e LGPD: visão geral

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |

> **Aviso:** estas specs descrevem medidas técnicas de privacidade e minimização de dados. **Não constituem parecer jurídico nem afirmam conformidade com a LGPD** ou qualquer outra norma (NFR-PRIV-05). Classificações de base legal são preliminares e devem ser revisadas por profissional habilitado antes de qualquer uso real.

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [PRIV-001](PRIV-001-personal-data-inventory.md) | Inventário de dados pessoais e retenções | R1 | M10 (mantido desde M1) |
| [PRIV-002](PRIV-002-data-export.md) | Exportação de dados do titular | R1 | M10 |
| [PRIV-003](PRIV-003-account-deletion.md) | Exclusão de conta e anonimização | R1 | M10 |

## 2. Princípios aplicados
1. **Minimização:** coletar apenas o necessário (sem telefone, endereço, data de nascimento, geolocalização).
2. **Limitação de retenção:** cada categoria tem prazo e job de expurgo/anonimização (NFR-PRIV-02).
3. **Transparência ao titular:** o usuário vê suas sessões (AUTH-008), sua atividade de segurança (AUD-002) e pode exportar seus dados (PRIV-002).
4. **Controlador vs. operador:** dados de membros dentro de uma org são, em grande parte, tratados no interesse da organização cliente (controladora); a Nexora atua como operadora nesses casos. Dados de conta (identidade) são tratados pela Nexora. Essa distinção orienta o que a exclusão de conta remove e o que é pseudonimizado (PRIV-003).
5. **Privacidade nos logs:** redação centralizada (OBS-003).
