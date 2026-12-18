# Implementation Plan: L5 — administração de contas pela interface, tema, responsivo e base compartilhada

**Branch Git**: `feat/l5-administracao` (criada a partir da `main` em 2026-12-15) | **Date**: 2026-12-15 |
**Spec**: [spec.md](spec.md) (clarificações de 2026-12-12 a 2026-12-14)
**Feature Context**: `002-administracao-contas-interface`, apontado por `.specify/feature.json`. O
campo `BRANCH` do setup é esse contexto, não a branch Git.
**Input**: spec da L5 (US8–US11, FR-035–FR-076, NFR-014–NFR-018, SC-010–SC-020), sobre a
fundação entregue na `main` (L1–L4, [001-fullstack-foundation](../001-fullstack-foundation/plan.md)).
**Status**: plano e design concluídos; nada implementado. Spec e plano vão num commit único
depois da revisão do mantenedor (decisão de 2026-12-15).
**Decisões aprovadas no diálogo de 2026-12-15**: gerador próprio de tipos (D52);
`@tanstack/react-form` 1.33.6 + `zod` 4.6.7 (D55); `@base-ui/react` 1.9.0 sem Select (D56);
contrato alvo na 002 com promoção por bloco (D60).

## Summary

A L5 tira a administração rotineira de contas do servidor e fixa os padrões de frontend antes
do primeiro módulo de negócio:

1. **US8 (P1) — contas pela interface.** Perfis de acesso fixos em código (Administrador =
   catálogo efetivo inteiro, Usuário = `foundation.context.read` + inclusões de módulos),
   permissões calculadas do perfil a cada operação e fim das concessões individuais (D57).
   Rotas `/api/v1/accounts` com comandos por ação, regras de escalada, própria conta, conta de
   suporte e último administrador com trava (D58, D60), histórico com autoria de conta
   autenticada (D62), senha provisória de 7 dias com filtro padrão-negar e troca da própria
   senha com sessão nova (D59), limite de taxa por conta (D61). Uma migration incremental
   (D63) e a CLI ajustada: perfil obrigatório, `conta trocar-perfil`, senha provisória em
   criar/redefinir/reativar, `permissao conceder/revogar` substituídos (D64). Revisão da ADR
   0002 (D65).
2. **US9 (P2) — tema.** Tokens CSS com valores claro/escuro, primeiro quadro pelo
   `prefers-color-scheme` (sem script inline), tema da conta aplicado pelo provedor de sessão
   enquanto a tela de carregamento está à vista, preferência salva no servidor (D67).
3. **US10 (P3) — responsivo e kit.** Telas como cascas finas, kit visual em
   `src/components/ui`, variante de celular × computador só quando a estrutura muda, montada
   uma por vez com `useFaixaLargura` (D68).
4. **US11 (P4) — base compartilhada.** ADR 0009 com categorias, lugares e regras de
   dependência, verificadas por teste de arquitetura no backend e por lint + teste no
   frontend (D66).
5. **Decisões de frontend (FR-071–FR-076).** Tipos gerados por script próprio (D52), guia de
   consultas (D53), tabela de estado (D54), formulários (D55), componentes compostos (D56),
   falhas simuladas no E2E (D69). Revisão L5 da ADR 0006.

Design em [research.md](research.md) (D52–D72), [data-model.md](data-model.md),
[contracts/](contracts/) ([openapi-alvo.json](contracts/openapi-alvo.json),
[operations.md](contracts/operations.md), [ui.md](contracts/ui.md)) e
[quickstart.md](quickstart.md).

## Technical Context

**Language/Version**: C# / .NET 10.0.16 (SDK do `global.json`); TypeScript 6.0.3, React 19.3.1,
Node de `frontend/.nvmrc`.

**Primary Dependencies**: backend inalterado (Minimal API, EF Core 10 + Npgsql, Identity,
FluentValidation, `Microsoft.AspNetCore.OpenApi`; limite de taxa com
`System.Threading.RateLimiting` nativo). Frontend: Vite 8, React Router, TanStack Query
5.108.4, Tailwind 4.3.5 e, **novas e aprovadas**, `@tanstack/react-form` 1.33.6, `zod` 4.6.7,
`@base-ui/react` 1.9.0 (MIT, pins exatos, peers compatíveis com React 19, sem `overrides`).

**Storage**: PostgreSQL por instalação; migration incremental `PerfisAdministracaoContas`
(colunas em `access.usuarios` e `access.operacoes_acesso`, remoção de
`access.permissoes_usuario`, GRANTs do runtime). Migration inicial continua congelada.

**Testing**: xUnit v3 (Microsoft.Testing.Platform) com Testcontainers; testes de arquitetura em
`Platform.UnitTests/Architecture`; carga em `Platform.IntegrationTests/Load`; Vitest + Testing
Library (HTTP simulado só por `simulacaoFetch`); Playwright + axe contra a stack real, com
`e2e/support/falhasApi.ts` para 503/429/409.

**Target Platform**: Linux (contêineres no Dokploy/VPS, um backend + um PostgreSQL por empresa);
navegadores atuais de computador e celular, 320–1920 px.

**Project Type**: aplicação web (API .NET que serve a SPA React, ADR 0004) + CLI de operação.

**Performance Goals**: primeira página e buscas da lista com 5.000 contas em p95 ≤ 1 s
(NFR-014); JS inicial abaixo de 200 KiB gzip (hoje 98.377 B; telas novas em chunks sob demanda).

**Constraints**: CSP `style-src 'self'` sem nonce; nada no armazenamento do navegador (D36);
`retry: false`; Problem Details com `code` e `traceId`; nenhum e-mail, nome, senha, IP ou id de
sessão em log (NFR-017); auditoria atômica; WCAG 2.2 AA nos dois temas.

**Scale/Scope**: 4 histórias, 42 FRs; 15 operações HTTP novas (contrato de 8 para 23); 6 telas
novas; 1 migration; 3 ADRs (0002 revisão, 0006 revisão, 0009 nova).

Nenhum item como NEEDS CLARIFICATION (ver [fechamento da pesquisa](research.md#fechamento-da-pesquisa-l5)).

## Constitution Check

*GATE: conferido antes da pesquisa e de novo depois do design.* Constituição
[2.3.0](../../.specify/memory/constitution.md). PASS refere-se ao desenho, não à execução.

| Princípio | Pré / pós | Evidência / gate de implementação |
|---|---|---|
| I. Arquitetura modular | PASS / PASS | Regras de conta em `Platform.Application/Access/Accounts` (casos de uso e portas), entidades e catálogos em `Platform.Domain/Access`, persistência em `Platform.Infrastructure`, endpoints enxutos em `App.Api/Accounts`. Perfis compostos com os módulos (`InclusoesPerfil`, ADR 0005). Frontend sem regra: ações vêm de `availableActions`. |
| II. Contratos explícitos | PASS / PASS | Contrato alvo completo revisado agora; promoção por bloco com teste de contrato (D60); tipos gerados do contrato (D52); `DeclaracaoModulo` estendida de forma opcional (módulo existente não muda). |
| III. Stack | PASS cond. T0 / PASS cond. T0 | Sem mudança na stack obrigatória. Três bibliotecas de frontend aprovadas no diálogo (2026-12-15) com pin exato; instalação só na fase T0, com `npm audit` limpo. |
| IV. Isolamento | PASS / PASS | Contas, perfis, preferências e histórico no banco da empresa; e-mail único por empresa; conta de suporte é uma por empresa (sem conta global); teste A×B (NFR-018). |
| V. API | PASS / PASS | REST com comandos por ação; mudanças aditivas no que já existe (`CurrentUser` ganha campos; códigos novos de plataforma); versão menor por promoção (2.4.0, 2.5.0); `no-store`; 400/403/404/409/422/429 conforme ADR 0003. |
| VI. Segurança | PASS cond. T0 / PASS cond. T0 | Negação por padrão: permissão do perfil lida do banco a cada operação, antes de qualquer leitura de conta; filtro padrão-negar da senha provisória com teste que enumera rotas; CSRF; sem escalada; último administrador com trava; limite de taxa; auditoria atômica; senha nunca em log, resposta ou argumento. **Privilégio novo** do runtime (`INSERT` em `usuarios` e `operacoes_acesso`) e PII (nome/e-mail anteriores) no histórico: justificados em D62 e registrados na revisão da ADR 0002 (gate T0). |
| VII. Qualidade | PASS / PASS | Testes por rota (sucesso e cada status com `code`), concorrência do último administrador, migração com dados (A migrada, B intacta), carga, E2E com axe nos dois temas e duas larguras, falhas simuladas. TDD por bloco. |
| VIII. Infraestrutura | PASS / PASS | Migration pela imagem `migrations`; `bps-reaplicar-privilegios.sql`, `preparar-acesso-local.ps1` e guia de publicação atualizados no mesmo conjunto de trabalho; `verificar-restauracao.sh` revalidado. |
| IX. Manutenibilidade | PASS / PASS | Português Técnico (`CodigoPerfil`, `SenhaProvisoriaAte`, `FiltroTrocaSenhaPendente`, `ErrosConta`); jargão em inglês onde universal; pastas físicas novas em inglês e na lista fechada (`ui`, `accounts`, `settings`; `Accounts`); campos persistidos com `<summary>` e `HasComment`; `Id*` UUID v7. |
| X. Evolução | PASS cond. T0 / PASS cond. T0 | Cada dependência com necessidade, alternativas, compatibilidade, licença e custo (D52, D55, D56); remoção de `permissoes_usuario` com migração explícita e plano de recuperação (D63); comandos antigos da CLI respondem com orientação (D64). Impactos arquiteturais em ADR (gate T0). |

### Gates T0 — L5 (bloqueiam os blocos B1 em diante)

1. **ADR 0002 — revisão L5** escrita e aceita pelo mantenedor (D65), com a nota de revisão no
   FR-033 da 001.
2. **ADR 0006 — revisão L5** escrita e aceita: §1 guia de consultas (D53), §2 tipos gerados
   por script (D52), §3 Base UI e regras de uso (D56), §4 tabela de estado (D54), formulários
   (D55).
3. **ADR 0009 — base compartilhada** escrita e aceita (D66).
4. **Dependências** instaladas com pin exato (`npm install --save-exact`), `npm audit
   --audit-level=high` limpo, `package-lock.json` revisado.
5. ~~Escolhas de tipos, formulários, componentes e promoção do contrato~~ — **resolvidas** no
   diálogo de 2026-12-15.

Não há violação constitucional aceita no design.

## Project Structure

### Documentation (this feature)

```text
specs/002-administracao-contas-interface/
├── spec.md
├── plan.md              # este arquivo
├── research.md          # D52–D72
├── data-model.md
├── quickstart.md        # roteiros de aceite
├── contracts/
│   ├── openapi-alvo.json   # contrato completo de destino (2.5.0), não servido
│   ├── operations.md       # API de contas, CLI, preparação e atualização
│   └── ui.md               # telas, estados, erros e E2E da L5
├── checklists/requirements.md
└── tasks.md             # /speckit-tasks (ainda não criado)
```

Arquivos da 001 atualizados **durante a implementação**, não agora:
`contracts/openapi.json` (promoção por bloco), `spec.md` (nota no FR-033), `data-model.md`
(apontador para a 002).

### Source Code (repository root)

```text
backend/
├── src/
│   ├── Platform.Domain/Access/          CodigosPerfil, PreferenciaTema, MotivoSituacaoConta,
│   │                                    TipoOperacaoAcesso (+6), PapelExecutorOperacao (+Usuario)
│   ├── Platform.Domain/{Results,Time,Identifiers}   base compartilhada (ADR 0009)
│   ├── Platform.Application/Access/     ErrosConta, regras de perfil/escalada/último admin
│   ├── Platform.Application/Access/Accounts/   casos de uso, Requisicao* e validadores
│   ├── Platform.Application/Validation/        base compartilhada (ADR 0009)
│   ├── Platform.Infrastructure/Access/         gerenciador de usuários, trava de último admin
│   ├── Platform.Infrastructure/Persistence/TenantAccess/Migrations/
│   │                                    + <timestamp>_PerfisAdministracaoContas
│   ├── Platform.Modules/                CatalogoPerfisEfetivo, InclusoesPerfil, validador
│   ├── Platform.Modules/Authorization/  FiltroExigirPermissao pelo perfil, FiltroTrocaSenhaPendente
│   ├── App.Api/Accounts/                endpoints, limite de taxa, contas.http
│   ├── App.Api/Access/                  /me (PATCH, tema, senha), login com provisória
│   └── Platform.Operations/             comandos novos e alterados (D64)
└── tests/
    ├── Platform.UnitTests/Architecture/ base compartilhada, lista permitida da senha provisória
    ├── Platform.UnitTests/Access/       regras de perfil, escalada, situação
    ├── Platform.IntegrationTests/Accounts/   rotas, concorrência, auditoria, isolamento A×B
    ├── Platform.IntegrationTests/Tenancy/    migração com dados, privilégios
    ├── Platform.IntegrationTests/Load/       NFR-014
    ├── Platform.IntegrationTests/Operations/ CLI
    └── Platform.ContractTests/          contrato promovido (2.4.0, 2.5.0)

frontend/
├── scripts/gerar-tipos-contrato.mjs     D52 (+ teste)
├── src/api/                             contrato.gen.ts, tipos.ts (apelidos), consultasContas.ts,
│                                        consultasPerfis.ts, seletores
├── src/session/                         estado trocaSenhaObrigatoria, aplicarTema.ts
├── src/components/ui/                   kit visual (base compartilhada) + useFaixaLargura
├── src/components/icons/                base compartilhada (existente)
├── src/screens/accounts/                lista, criação, detalhe e componentes de apresentação
├── src/screens/settings/                minha conta, trocar minha senha, troca obrigatória
├── src/styles/app.css                   tokens de tema
└── e2e/                                 contas, tema, responsivo; support/falhasApi.ts

docs/adr/                                0002 (revisão L5), 0006 (revisão L5), 0009 (nova)
docs/operacao/publicacao.md              preparação com cliente + suporte; atualização L5
infra/docker/bps-reaplicar-privilegios.sql   GRANTs novos
infra/scripts/preparar-acesso-local.ps1  perfil administrador, conta usuario, provisórias
```

**Structure Decision**: mantém a solução e os projetos existentes; nenhum projeto novo. Pastas
novas na lista fechada: `ui`, `accounts`, `settings` (frontend) e `Accounts` (backend).

## Phase 0 — pesquisa e decisões

Concluída em [research.md](research.md):

| Pedido do plano | Decisão |
|---|---|
| 1. Tipos do contrato (FR-071) | D52 — gerador próprio; hey-api bloqueado pelo `npm audit`; `openapi-typescript` sem TS 6 |
| 2. Guia de consultas e tabela de estado (FR-072, FR-073) | D53, D54 — fábrica de chaves por recurso; tema aplicado é efeito do provedor de sessão |
| 3. Formulários e componentes (FR-074, FR-075) | D55 — TanStack Form + Zod nos chunks novos; D56 — Base UI (Menu, Toast), React Aria reprovada pela CSP |
| 4. Perfis fixos e caminho para perfis por empresa (FR-035) | D57 — catálogo em código, comparação de conjuntos, coluna futura `FkIdPerfilPersonalizado` aditiva |
| 5. Migration e CLI (FR-059, FR-060) | D63, D64 |
| 6. ADR 0002 e limite de taxa (FR-056) | D61, D65 — 10/min por conta nas mutações de contas, 3/min na troca de senha (aprovado em 2026-12-17); sem reautenticação extra |
| 7. Base compartilhada (FR-069, FR-070) | D66 — ADR 0009, varredura de `using` no backend, lint + teste no frontend |
| 8. Tema, variantes e pastas (US9, US10) | D67, D68 — CSS `prefers-color-scheme` + `data-tema`; renderização condicional; `ui`, `accounts`, `settings`, `Accounts` |

Demais decisões: D58 (estado da conta), D59 (senha provisória), D60 (contrato e códigos),
D62 (histórico), D69 (falhas no E2E), D70 (lista e desempenho), D71 (rotas da interface),
D72 (troca obrigatória no provedor). Conflitos resolvidos listados no fim da pesquisa.

## Phase 1 — design e contratos

| Artefato | Conteúdo |
|---|---|
| [data-model.md](data-model.md) | perfis e enums em código; colunas, CHECKs e transições de `usuarios`; histórico; remoção de `permissoes_usuario`; privilégios |
| [contracts/openapi-alvo.json](contracts/openapi-alvo.json) | 23 operações (15 novas), esquemas e respostas; gerado do `openapi.json` 2.3.0 |
| [contracts/operations.md](contracts/operations.md) | promoção 2.4.0/2.5.0, ordem de validação, regras transversais, CLI, preparação e atualização, composição |
| [contracts/ui.md](contracts/ui.md) | rotas, casca, telas de contas, senha, tema, responsivo, E2E bloqueantes |
| [quickstart.md](quickstart.md) | gates, roteiros por história e por critério de sucesso |

### Blocos de implementação e ordem

Cada bloco vira uma fase do `tasks.md`, com branch própria a partir de
`feat/l5-administracao` e PR para ela, TDD, aceite completo e checkpoint registrado
(fluxo combinado das fases da L3 e L4); nenhum commit sem aprovação.

| Bloco | Conteúdo | Depende de | Contrato |
|---|---|---|---|
| **T0** | ADRs 0002 (revisão), 0006 (revisão), 0009; nota no FR-033; instalação das três dependências | — | — |
| **B1 — base e padrões** | gerador de tipos + `tipos:verificar` no CI; tokens de tema e kit `ui` aplicados às telas existentes (sem mudança de comportamento); `useFaixaLargura` movido; testes de arquitetura da ADR 0009 (backend e frontend); pastas novas na lista fechada; lint (Zod, Base UI, chaves de consulta, cores fixas) | T0 | — |
| **B2 — perfis, senha provisória e própria conta** | `CodigosPerfil`, `CatalogoPerfisEfetivo`, `InclusoesPerfil`; permissões pelo perfil; migration `PerfisAdministracaoContas` com validação v2; CLI (D64) e scripts/guia; login com provisória e `AUTH_PASSWORD_EXPIRED`; `FiltroTrocaSenhaPendente`; `GET /profiles`, `PATCH /me`, `PUT /me/theme`, `PUT /me/password` com o limite de 3/min (G50 do tasks.md); histórico com `Usuario`; frontend: estado `trocaSenhaObrigatoria`, `/trocar-senha`, minha conta, tema (US9) | B1 | promove **2.4.0** |
| **B3 — contas na API** | listagem (D70), detalhe com `availableActions`, criação, correção e sete comandos; escalada, própria conta, suporte, último administrador com trava; limite de taxa das mutações de contas (10/min); log sem PII; `contas.http`; isolamento A×B; carga | B2 | promove **2.5.0** |
| **B4 — telas de contas** | consultas (D53), filtros no endereço, lista tabela/cartões, criação (TanStack Form + Zod), detalhe com Menu, confirmações, Toast; erros por código; E2E de contas, falhas simuladas (D69), responsivo e axe nos dois temas | B3 | — |
| **B5 — aceite da etapa** | regressão SC-020 (E2E L3/L4 com preparo novo), quickstart completo, orçamento, `verificar-restauracao.sh`, ensaio de atualização numa cópia da v2; README e `copilot-instructions.md` atualizados (pastas, comandos `tipos:*`); PR `feat/l5-administracao` → `main` | B4 | — |

A atualização das homologações A e B segue o guia revisado depois do merge na `main`, como na
L4, e fica fora do aceite da etapa.

### Riscos

| Risco | Mitigação |
|---|---|
| Rota protegida nova escapa do filtro de senha provisória | filtro padrão-negar + teste de arquitetura que enumera endpoints (D59) |
| Corrida entre administradores deixa a empresa sem administrador | `pg_advisory_xact_lock` + teste de concorrência determinístico (D58) |
| Migração destrói concessões de que alguém dependia | listagem antes (guia), cópia do banco, promoção explícita pela CLI, ensaio na cópia da v2 (D63) |
| Flash de tema na recarga | tema aplicado antes de sair de `carregando`; E2E mede o primeiro quadro autenticado (D67) |
| Base UI viola o critério (c) de acessibilidade | axe e teclado no E2E de B4; se falhar, o componente sai antes do aceite (D56) |
| Orçamento estourado por importação indevida | lint de subpath e de `import * as z`; `npm run orcamento` em cada bloco; telas novas lazy (D55, D56, D68) |
| Contrato alvo diverge do implementado | promoção por bloco com teste de contrato e `tipos:verificar`; o alvo é ajustado no mesmo PR se a implementação mudar algo (D60) |
| E2E existentes quebram com a senha provisória | `preparar-acesso-local.ps1` e fixtures trocam a provisória no primeiro login (D64); regressão em B5 |

## Complexity Tracking

Nenhuma violação constitucional a justificar. Escolhas que pedem registro, sem violar a
constituição:

| Escolha | Por quê | Alternativa mais simples rejeitada porque |
|---|---|---|
| Gerador de tipos próprio (script) | elimina desvio contrato × frontend sem dependência | hey-api reprovado no `npm audit` sem `overrides`; à mão não escala para 23 operações |
| Advisory lock para o último administrador | garante FR-048 sob concorrência sem `SERIALIZABLE` global | trava de linha não cobre contas que viram administradoras na mesma janela |
| Remoção direta de `permissoes_usuario` | FR-059 manda remover; rollback por imagem já é impossível pela cadeia de migrations | manter a tabela não traz rollback e deixa esquema que o código não entende |
| Runtime com `INSERT` em `usuarios` e `operacoes_acesso` | criação de conta e auditoria pela interface (FR-040, FR-051) | delegar à CLI contraria o objetivo da etapa |
