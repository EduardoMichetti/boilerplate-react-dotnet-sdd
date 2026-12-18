---

description: "Tasks L5 — administração de contas pela interface, tema, responsivo e base compartilhada (Phases 36–41, T269–T362)"
---

# Tasks: L5 — administração de contas pela interface, tema claro/escuro, layout responsivo e base compartilhada

**Input**: `/specs/002-administracao-contas-interface/` — [plan.md](plan.md) (seções "Gates T0" e "Blocos de implementação e ordem"), [spec.md](spec.md) (US8–US11, FR-035–FR-076, NFR-014–NFR-018, SC-010–SC-020; clarificações de 2026-12-12 a 2026-12-14), [research.md](research.md) D52–D72 e "Aprovações registradas", [data-model.md](data-model.md), [contracts/openapi-alvo.json](contracts/openapi-alvo.json) (2.5.0), [contracts/operations.md](contracts/operations.md), [contracts/ui.md](contracts/ui.md), [quickstart.md](quickstart.md). Base: [tasks da 001](../001-fullstack-foundation/tasks.md) (formato, checkpoints e registros das L3/L4).

**Tests**: incluídos e escritos **antes** da implementação em cada fase (TDD do plano, Constituição VII): xUnit v3 com PostgreSQL real (Testcontainers), `TimeProvider` controlável e barreiras de concorrência; Vitest + Testing Library com HTTP só por `src/api/simulacaoFetch.ts`; Playwright + axe contra a stack real, com `e2e/support/falhasApi.ts` para 503/429/409.

**Organization**: a 002 continua a numeração da 001, como a spec já faz (US8, FR-035, NFR-014, SC-010) e a pesquisa (D52): fases a partir de **36** e IDs a partir de **T269** (a 001 termina na Phase 35 e na T268), lacunas a partir de **G47** (a 001 termina na G46). Assim "T240" ou "Phase 33" continuam sem ambiguidade entre os dois arquivos. Uma fase por bloco do plano: **T0** → Phase 36, **B1** → Phase 37, **B2** → Phase 38, **B3** → Phase 39, **B4** → Phase 40, **B5** → Phase 41.

**Ordem obrigatória**: T0 → B1 → B2 → B3 → B4 → B5, cada fase aceita e registrada antes da seguinte. O gate T0 (T274) exige decisão do mantenedor registrada neste arquivo antes da Phase 37.

**Fluxo de cada fase** (combinado nas L3/L4): branch própria a partir de `feat/l5-administracao` atualizada, PR com base `feat/l5-administracao` (não `main`); testes da fase primeiro, vermelhos pelo motivo esperado; implementação; aceite completo; tarefas marcadas `[x]` e "Registro do checkpoint" preenchido abaixo do checkpoint; **nenhum commit sem aprovação do mantenedor**. Os workflows rodam só em PR para `main`: nos PRs de fase o aceite é local e o registro diz "CI pendente do PR da L5 para `main`" (precedente da L3); o CI completo roda no PR da Phase 41.

**Migration**: a inicial segue congelada por hash (T235 da 001); a L5 tem **uma** migration incremental, `PerfisAdministracaoContas` (D63), criada e validada na Phase 38.

## Decisões registradas na geração destas tasks (2026-12-17)

Lacunas encontradas na geração. G47–G49 e G57 foram decididas no diálogo; G50–G56 foram propostas na geração e aceitas no gate T0 (T274, 2026-12-17).

| # | Lacuna | Decisão |
|---|---|---|
| G47 (**aceita 2026-12-17, mantenedor**) | FR-054 e D71 mandam reservar `contas`, `minha-conta` e `trocar-senha` como ids de módulo, mas o `ValidadorComposicaoModulos` só reserva `foundation`; os seis ids da ADR 0007 §5 (`entrar`, `contexto`, `api`, `openapi`, `health`, `assets`) ficaram para "a partir dos módulos no frontend", e o frontend ainda não tem lista porque não há módulo de frontend | **Lista completa no backend na Phase 38**: uma constante única com `foundation`, os seis da ADR 0007 §5 e os três da L5, todos com `MODULO_ID_RESERVADO` e teste. A lista do frontend (com teste de igualdade entre as duas) fica para o primeiro módulo de frontend; nota na ADR 0007 §5 (T272) |
| G48 (**aceita 2026-12-17, mantenedor**) | B1 é "sem mudança de comportamento", mas tokens com os valores escuros já mudariam a aparência para quem usa o sistema em modo escuro, antes do seletor, da preferência salva e dos testes de flash (B2) | **B1 só com os valores claros atuais** (cores fixas trocadas por tokens, visual idêntico). Os valores escuros, `data-tema`, `color-scheme`, o seletor e os E2E de tema entram juntos na Phase 38 com a US9 |
| G49 (**aceita 2026-12-17, mantenedor**) | O E2E da L3 "sem permissão de contexto" (`frontend/e2e/acesso.spec.ts`, conta `contas.sem`) depende de uma conta sem permissão nenhuma. Com perfis, toda conta tem ao menos `foundation.context.read` e a CLI recusa perfil desconhecido; o estado só acontece quando o produto remove um perfil ainda gravado em contas (D57: conjunto vazio) | **Manter o cenário**: `infra/scripts/preparar-acesso-local.ps1` cria a conta "sem" como `usuario` pela CLI e depois grava, só no banco local do E2E e pelo owner, um `CodigoPerfil` válido no formato e desconhecido do catálogo (por exemplo `perfil-removido`), marcado no script como "só para E2E: imita perfil removido pelo produto". O `acesso.spec.ts` fica igual e o SC-020 inteiro |
| G50 (**aceita 2026-12-17, mantenedor, gate T0**) | `PUT /me/password` está no contrato 2.4.0 com 429, mas o plano põe o limite de taxa na B3 | O limite de 3/min da troca da própria senha entra na **Phase 38**, com a rota; `OpcoesLimiteContas` nasce ali com as três constantes e as duas políticas; a política de mutações de contas é aplicada às rotas na Phase 39 |
| G51 (**aceita 2026-12-17, mantenedor, gate T0**) | O teste do gerador de tipos (D52) fica em `frontend/scripts/`, mas o Vitest só inclui `src/**/*.test.{ts,tsx}` e roda em `jsdom`; o Prettier reformataria o arquivo gerado e o `tipos:verificar` compara bytes | `include` do `frontend/vitest.config.ts` ganha `scripts/**/*.test.mjs`, com `// @vitest-environment node` no arquivo de teste; `src/api/contrato.gen.ts` entra no `.prettierignore` (o ESLint continua sobre ele); a verificação do arquivo gerado é o `tipos:verificar` |
| G52 (**aceita 2026-12-17, mantenedor, gate T0**) | D66 pede "arquivo de exemplo proibido em fixture" para provar que cada regra de base compartilhada falha; um arquivo proibido versionado quebraria o lint e exigiria pasta nova fora da lista fechada | Casos negativos com **conteúdo sintético em memória** dentro do próprio teste (backend: texto `.cs` com `using` proibido; frontend: texto `.tsx` com importação proibida, passado à mesma função que varre os arquivos reais e ao `ESLint.lintText`) |
| G53 (**aceita 2026-12-17, mantenedor, gate T0**) | A remoção de `access.permissoes_usuario` atinge 17 arquivos que usam `PermissaoUsuario`, `ContasSinteticas.ConcederPermissaoDiretaAsync`, `RevogarPermissaoAsync` e `PermissoesAsync` | Helpers substituídos por `ContasSinteticas.DefinirPerfilAsync` na Phase 38 (T314); testes de concessão migram para perfil sem enfraquecer asserções; `TestesOperacoesContaPermissao` passa a cobrir `COMANDO_SUBSTITUIDO` |
| G54 (**aceita 2026-12-17, mantenedor, gate T0**) | D69 põe `falhasApi.ts` no bloco das telas de contas, mas o cenário de falha ao salvar o tema (US9, cenário 4) está na Phase 38 | `frontend/e2e/support/falhasApi.ts` completo (503, 429, 409, `limpar`) criado na **Phase 38** (T302); os cenários de contas o usam na Phase 40 |
| G55 (**aceita 2026-12-17, mantenedor, gate T0**) | D68 lista `MenuAcoes` (Base UI Menu) e `Avisos` (Base UI Toast) no kit, mas o kit da B1 é aplicado às telas existentes, que não os usam | Kit da Phase 37 só com componentes nativos; `Avisos` entra na Phase 38 (primeiro uso: minha conta e troca de senha) e `MenuAcoes` na Phase 40, cada um com o teste e o orçamento conferidos no bloco em que nasce |
| G56 (**aceita 2026-12-17, mantenedor, gate T0**) | O plano põe o teste da lista permitida da senha provisória em `Platform.UnitTests/Architecture`, mas enumerar os endpoints exige montar o roteamento de `App.Api` | Fica em `Platform.UnitTests/Architecture` (o projeto já referencia `App.Api`); se a enumeração exigir host com banco, o teste vai para `Platform.ContractTests/Architecture` com `FabricaApiContrato`, e o desvio é registrado no checkpoint da Phase 38 |
| G57 (**aceita 2026-12-17, mantenedor**) | D67 nomeia os tokens de tema, mas não define os valores escuros (achado U1 do `/speckit-analyze`); as cores atuais são as prontas do Tailwind (slate e blue), comuns em sistemas gerados | **Paleta E2 "papel claro e azul-tinta"**, escolhida entre sete opções com amostra da tela de contas nos dois temas: neutros levemente frios, cartões brancos e um único azul de ação. Valores próprios em hex, definidos como tokens no `app.css` (sem nomes de cor do Tailwind e sem dependência nova), na [tabela abaixo](#paleta-do-tema-g57). G48 continua valendo: a B1 só troca cores fixas por tokens com os valores atuais (visual idêntico); a troca do claro para a E2 e a entrada do escuro acontecem juntas na T324 |

### Paleta do tema (G57)

Valores da paleta E2 para a T324. Contraste WCAG 2.2 calculado sobre estes valores (mínimo 4,5 para texto, 3 para borda de campo e foco): claro, texto/fundo 15,14, texto secundário 7,41 (6,47 sobre `--cor-superficie-2`), botão principal 9,09, link 9,09, borda de campo 3,50, foco 8,32, erro 6,66, sucesso 6,77, aviso 6,06, informação 7,94; escuro, texto/fundo 15,03, texto secundário 6,90 (6,20), botão 9,72, link 8,99, borda de campo 3,79, foco 9,72, erro 9,91, sucesso 9,72, aviso 10,11, informação 10,12. Desabilitado usa `--cor-texto-suave` sobre `--cor-superficie-2`, sem opacidade. Os testes de contraste da T324 conferem estes pares; ajuste que leve um par abaixo do mínimo volta ao mantenedor.

| Token | Claro | Escuro |
|---|---|---|
| `--cor-fundo` | `#f4f5f3` | `#121519` |
| `--cor-superficie` | `#ffffff` | `#191d22` |
| `--cor-superficie-2` | `#eef0ed` | `#21262d` |
| `--cor-texto` | `#1b1f24` | `#e7e9ea` |
| `--cor-texto-suave` | `#50565e` | `#a1a6ab` |
| `--cor-borda` | `#dfe2de` | `#2c323a` |
| `--cor-borda-campo` | `#868a86` | `#717881` |
| `--cor-primaria` | `#24497a` | `#a3bfe6` |
| `--cor-primaria-hover` | `#1b3961` | `#c3d6f0` |
| `--cor-texto-sobre-primaria` | `#ffffff` | `#121519` |
| `--cor-link` | `#24497a` | `#a3bfe6` |
| `--cor-foco` | `#24497a` | `#a3bfe6` |
| `--cor-nav-ativo` | `#e4ebf4` | `#1f3150` |
| `--cor-nav-ativo-texto` | `#1b3961` | `#d8e4f5` |
| `--cor-perigo-fundo` | `#fbefec` | `#2b1714` |
| `--cor-perigo` | `#9a2f1f` | `#f0b9ad` |
| `--cor-perigo-borda` | `#efc2b8` | `#5e2a20` |
| `--cor-sucesso-fundo` | `#eef4ee` | `#15241a` |
| `--cor-sucesso` | `#2e5e3a` | `#acd2b3` |
| `--cor-sucesso-borda` | `#c2d8c5` | `#2e4f36` |
| `--cor-aviso-fundo` | `#faf3e3` | `#2a2213` |
| `--cor-aviso` | `#7a5512` | `#e6cd92` |
| `--cor-aviso-borda` | `#e8d3a0` | `#5c4a1e` |
| `--cor-info-fundo` | `#ebf0f7` | `#162236` |
| `--cor-info` | `#24497a` | `#bcd0e8` |
| `--cor-info-borda` | `#c3d1e3` | `#2e4566` |

## Format: `[ID] [P?] [Story] Description — Cobre: ...`

- **[P]**: pode rodar em paralelo (arquivos distintos, sem dependência de tarefa incompleta da mesma fase)
- **[Story]**: as fases seguem os blocos do plano, que misturam histórias; o rótulo é por tarefa: `[US8]` contas, perfis e senha (FR-035–FR-060), `[US9]` tema (FR-061–FR-065), `[US10]` responsivo e kit (FR-066–FR-068), `[US11]` base compartilhada (FR-069–FR-070). Tarefas de gate, decisões técnicas transversais (FR-071–FR-076 sem história) e aceite ficam sem rótulo
- **Cobre**: requisitos (FR, NFR, SC), decisões (D) e lacunas (G) atendidos pela tarefa; a matriz completa está em [Cobertura de requisitos](#cobertura-de-requisitos)
- Caminhos relativos à raiz do repositório; restrições do data-model citadas entre aspas não ficam a critério da implementação

## Aceite de fase L5 (itens usados nos checkpoints)

Cada fase fecha com a tarefa de aceite, que executa os itens marcados para ela e registra o resultado. Ordem das validações e regra de não rodar verificações pesadas em paralelo conforme `.github/copilot-instructions.md`.

| # | Item | Comando / evidência |
|---|---|---|
| A1 | Backend | `dotnet tool restore`; `dotnet restore backend/Boilerplate.slnx --locked-mode`; `dotnet build backend/Boilerplate.slnx --no-restore` com **0 avisos**; `dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore`; `dotnet test --solution backend/Boilerplate.slnx --no-restore` com **contagem por projeto** (Unit, Integration, Contract) e diferença para a fase anterior |
| A2 | Frontend | Em `frontend/` (unidade `C:` maiúscula): `npm ci`; `npm run formatar:verificar`, `lint`, `tipos`, `tipos:verificar` (a partir da Phase 37), `testar` (contagem), `build`, `orcamento` (bytes do JS inicial e diferença), `verificar:pastas`; `npm audit --audit-level=high` |
| A3 | E2E | `pwsh ./infra/scripts/preparar-acesso-local.ps1` e `npx playwright test` com contagem; stack encerrada com `-Encerrar`; escuta de console sem erro de CSP |
| A4 | Imagens | `docker build` de `api` e `operations` (e de `migrations`/`postgres` quando a fase muda migration ou scripts de banco); `infra/scripts/verificar-sc004.sh` |
| A5 | Banco | validação da migration (banco novo, atualização da v2 com dados em A e B intacto, privilégios) e `infra/scripts/verificar-restauracao.sh` |
| A6 | Contrato | versão do `openapi.json` promovido, `VersaoContratoVigente` e `tipos:verificar` sem diferença |
| A7 | Varredura | arquivos da fase sem token, senha, connection string, domínio real, IP ou e-mail pessoal (só `@exemplo.test`, `example.invalid`, placeholders) |

---

## Phase 36: Setup L5 — gate T0 (ADRs, nota no FR-033 e dependências)

**Purpose**: registrar as decisões arquiteturais da L5 e instalar as três dependências aprovadas antes de qualquer código (plan, "Gates T0"). Branch `chore/l5-t0-adrs-dependencias` a partir de `feat/l5-administracao`.

**Independent Test**: as três ADRs aceitas pelo mantenedor; `npm ci`, `npm audit --audit-level=high`, `build` e `orcamento` verdes com as dependências novas e JS inicial inalterado.

- [x] T269 Escrever a seção "Revisão L5 (2026-12)" em `docs/adr/0002-sessoes-e-operacao-acesso-local.md` (contexto, decisão, alternativas, consequências, verificação, como as revisões L2.1 e L3): administração rotineira também pela interface; superfície nova (rotas autenticadas que criam contas, trocam perfis e redefinem senhas) e mitigações — permissão por operação lida do banco, CSRF, sessão revalidada a cada operação, sem escalada por comparação de conjuntos, último administrador com `pg_advisory_xact_lock`, auditoria atômica com autoria de conta (`PapelExecutor = Usuario`), senha provisória de 7 dias com filtro padrão-negar, conta de suporte protegida, limite de taxa por conta (10 mutações/min nas contas, 3/min na troca da própria senha); **sem** reautenticação nas ações destrutivas (só diálogo de confirmação, aprovado em 2026-12-17); runtime ganha `INSERT` em `access.usuarios` e em `access.operacoes_acesso`; nome e e-mail anterior/novo no histórico, nunca em log; permissões só pelo perfil e fim das concessões individuais; CLI com `conta trocar-perfil`, `conta desbloquear` e `permissao conceder/revogar` substituídos — Cobre: FR-056, FR-038, FR-050, FR-060, D57–D59, D61, D62, D64, D65
- [x] T270 [P] Escrever a seção "Revisão L5 (2026-12)" em `docs/adr/0006-stack-de-crescimento-do-frontend.md`: §1 guia de consultas (fábrica de chaves por recurso começando pelo dono, `queryOptions` reutilizáveis, seletores puros testados, `keepPreviousData`, mutação que invalida só `listas()` e faz `setQueryData` do detalhe, 409 invalida o detalhe, sem otimista exceto o tema, `retry: false`, sem persistência — D53); §2 tipos gerados por `frontend/scripts/gerar-tipos-contrato.mjs` com a tabela de candidatas e o critério de reavaliação (D52); §3 avaliação curta com os três critérios bloqueantes (Base UI 1.9.0 aprovada sem `select`/`scroll-area`, React Aria reprovada no critério (a), critério (c) a confirmar no E2E da Phase 40) e regras de uso por subpath (D56); §4 tabela de decisão de estado (D54); formulários com `@tanstack/react-form` 1.33.6 + `zod` 4.6.7, `import * as z`, erros do servidor por campo, sem validação de resposta em runtime (D55) — Cobre: FR-071, FR-072, FR-073, FR-074, FR-075, D52–D56
- [x] T271 [P] [US11] Criar `docs/adr/0009-base-compartilhada-fundacao-e-modulos.md` (status "proposta"): as três categorias com lugares no backend (namespaces `Platform.Domain.Results`, `Platform.Domain.Time`, `Platform.Domain.Identifiers`, `Platform.Application.Validation` como lista fechada) e no frontend (`src/components/ui/`, `src/components/icons/`); regras de dependência (base não depende de fundação nem de módulo; `ui`/`icons` importam só `react`, `react-dom`, `@base-ui/react/*` e a própria base; fundação não depende de módulo fora de `App.Composition`/`src/app/composicao.ts`; código comum com regra de negócio vira módulo); verificações bloqueantes (varredura de `using` em `Platform.UnitTests/Architecture`, `no-restricted-imports` + teste Vitest de importações, caso negativo por regra); coerência com ADR 0005 e ADR 0007 §2 e §4 sem revisá-las; alternativas (projeto `Platform.Shared`, NetArchTest, só convenção) — Cobre: FR-069, FR-070, SC-017, D66
- [x] T272 [P] Nota de revisão no FR-033 de `specs/001-fullstack-foundation/spec.md` apontando para o FR-056 da 002 (administração rotineira também pela interface, permissões só pelo perfil, troca da própria senha); apontador para o [data-model da 002](data-model.md) em `specs/001-fullstack-foundation/data-model.md` (§ de `access.usuarios`, `operacoes_acesso` e `permissoes_usuario`); nota datada em `docs/adr/0007-casca-autenticada-e-modulos-no-frontend.md` §5 com G47 (lista completa no backend na L5; lista do frontend no primeiro módulo de frontend) — Cobre: FR-056, FR-054, G47
- [x] T273 Instalar em `frontend/` com `npm install --save-exact @tanstack/react-form@1.33.6 zod@4.6.7 @base-ui/react@1.9.0` (em `dependencies`): conferir peers compatíveis com React 19.3.1 sem `overrides` nem `--legacy-peer-deps`; revisar o diff de `frontend/package-lock.json` (só as três e os transitivos esperados, como `@tanstack/react-store` 0.11.4; campos `libc` dos binários opcionais preservados, achado da P1 da L4); `npm ci` limpo; `npm audit --audit-level=high` limpo; `npm run build && npm run orcamento` com JS inicial igual ao da `main` (nada importa as bibliotecas ainda) — Cobre: NFR-015, D55, D56, Constituição III e X
- [x] T274 **Gate T0**: o mantenedor aceita (ou ajusta) as ADRs de T269–T271 e as propostas G50–G56; registrar data e decisão em cada ADR (status "aceita"/"revisada") e na tabela de decisões acima; ajuste que mude o desenho volta a plan/research/data-model/contracts antes da Phase 37

**Checkpoint (T0)**: ADRs 0002 e 0006 revisadas e 0009 aceitas; nota no FR-033; G47–G56 decididas; três dependências fixadas com audit limpo. **Bloqueia a Phase 37.**

Aceite T0: A2 (dependências mudaram: gates completos do frontend), A4 só `docker build` de `api` (a imagem constrói o frontend com o lockfile novo), A7. A1, A3, A5 e A6 não se aplicam (nenhum código de backend, interface ou contrato muda); registrar o motivo.

**Registro do checkpoint T0** (2026-12-17, branch `chore/l5-t0-adrs-dependencias` a partir de `feat/l5-administracao` em `a8ceb27`)

| Item | Resultado |
|---|---|
| T269–T272 | ADR 0002 com a seção "Revisão L5 (2026-12)" e ADR 0006 com a "Revisão L5 (2026-12)" (§1 guia de consultas, §2 tipos gerados por script próprio, §3 Base UI 1.9.0 com o critério (c) pendente da T355, §4 tabela de estado, formulários), ambas com status "proposta"; ADR 0009 nova ("proposta"); nota de revisão no FR-033 da 001 apontando para o FR-056 da 002; apontadores L5 nas seções `access.usuarios`, `permissoes_usuario` e `operacoes_acesso` do data-model da 001; nota datada G47 na ADR 0007 §5. Links e âncoras conferidos por script |
| T273 | `npm install --save-exact` das três em `dependencies`; peers React 17–19 (Base UI também `react-dom`; `date-fns` opcional, não instalado); sem `overrides` nem `--legacy-peer-deps`. Lockfile: as três + 11 transitivas (`@base-ui/utils` 0.5.0, `@floating-ui/*`, `@tanstack/form-core` 1.33.6, `@tanstack/react-store` 0.11.4, `@tanstack/store` 0.11.3, `@tanstack/devtools-event-client` 0.5.2, `@tanstack/pacer-lite` 0.1.1, `reselect` 5.3.0, `use-sync-external-store` 1.7.0); `@babel/runtime` e `zod`, já presentes como transitivas de desenvolvimento, perderam `dev: true` (agora de produção). **Achado**: o `npm install` no Windows apagou o `libc` de 14 binários opcionais do Linux (rolldown, oxide, lightningcss), como na P1 da L4; restaurado por script copiando a entrada anterior, só onde a única diferença era o `libc` |
| T274 (gate) | Mantenedor aceitou em 2026-12-17, no diálogo, as ADRs 0002 (Revisão L5), 0006 (Revisão L5) e 0009 e as propostas G50–G56 como estavam; status atualizados nas três ADRs e na tabela de decisões. Nenhum ajuste muda o desenho: plan, research, data-model e contracts ficam como estão |
| Frontend (A2) | Windows, Node 26.13.1: `npm ci` OK; `npm audit --audit-level=high` 0 vulnerabilidades; `formatar:verificar` acusa 69 arquivos só por CRLF da cópia de trabalho (`core.autocrlf=true`, índice e CI em LF, condição anterior, mesmo registro da Phase 31 da 001), `prettier --check . --end-of-line auto` OK; `lint`, `tipos` e `verificar:pastas` OK; `testar` **85/85** (10 arquivos); `build` OK; `orcamento` **98 375 bytes gzip** de 204 800, um único chunk inicial e nenhum vestígio de Base UI, Zod ou TanStack Form no `dist` (nada importa as bibliotecas ainda). `tipos:verificar` só existe a partir da Phase 37 |
| Imagem `api` (A4) | `docker build -f infra/docker/Dockerfile.api -t bps-api:ci .` OK (o estágio Node roda `npm ci` no Linux com o lockfile novo) |
| Não executado e por quê | A1, A3, A5 e A6: nenhum código de backend, interface, banco ou contrato mudou. `docker build` de `operations`: a imagem não usa o frontend. CI: os workflows só rodam em PR para `main` (pendente do PR da L5 para `main`) |
| Passa adiante | Critério (c) do Base UI na T355 (Phase 40). Para não repetir o achado do `libc`: depois de qualquer `npm install` no Windows, conferir o diff do lockfile e restaurar o campo (vale para as Phases 37–41). O valor de base do orçamento da T359 (98.377 B) difere em 2 bytes da medida local (98 375 B), o valor registrado nos checkpoints da 001: a T359 compara com a medida da `main` feita na hora |

---

## Phase 37: B1 — base e padrões (sem mudança de comportamento)

**Goal**: gerador de tipos com `tipos:verificar` no CI; tokens de cor (só os valores claros, G48) e kit `ui` aplicados às telas existentes; `useFaixaLargura` movido; testes de arquitetura da ADR 0009 no backend e no frontend; pastas novas na lista fechada; regras de lint (Zod, Base UI, chaves de consulta, cores fixas, base compartilhada). Branch `feat/l5-b1-base-padroes` a partir de `feat/l5-administracao`. Depende da Phase 36.

**Independent Test**: os E2E da L3/L4 passam sem alteração de asserção; `tipos:verificar` falha quando um esquema do `openapi.json` muda sem regenerar; introduzir de propósito uma dependência proibida na base faz o teste de arquitetura falhar no backend e no frontend (quickstart §5, §6).

### Tests (escrever primeiro; devem falhar antes da implementação)

- [ ] T275 [P] Teste do gerador em `frontend/scripts/gerar-tipos-contrato.test.mjs` (`// @vitest-environment node`; `include` de `frontend/vitest.config.ts` ampliado com `scripts/**/*.test.mjs`, G51), sobre documentos OpenAPI sintéticos em memória: um `export type` por esquema com JSDoc de `description`; cabeçalho com `info.version` e "arquivo gerado: não editar"; `object` com `required` (fora de `required` → `campo?: T`), `additionalProperties: false` e mapa tipado; `array`; `string`/`integer`/`number`/`boolean`; `enum` de strings; `$ref`; `allOf` com um único `$ref`; `nullable`; `writeOnly` como campo comum; `format` só como JSDoc; `not` ignorado; palavra-chave fora da lista → falha com o caminho do esquema; saída determinística (duas execuções, bytes iguais); modo de verificação falha quando o arquivo versionado difere — Cobre: FR-071, D52, G51
- [ ] T276 [P] [US11] Teste de arquitetura em `backend/tests/Platform.UnitTests/Architecture/TestesBaseCompartilhada.cs` (estilo de `LayerDependencyTests`): varre os `.cs` de `backend/src/Platform.Domain/Results`, `Time`, `Identifiers` e `backend/src/Platform.Application/Validation` e falha, citando arquivo e namespace, em `using` de qualquer `Platform.*`/`App.*` fora da base; o conjunto de namespaces da base é exatamente a lista fechada da ADR 0009; caso negativo com texto `.cs` sintético em memória (`using Platform.Application.Access;`) que a mesma função recusa (G52) — Cobre: FR-070, SC-017, D66, G52
- [ ] T277 [P] [US11] Teste de importações da base em `frontend/src/baseCompartilhada.test.ts` (`// @vitest-environment node`): lê os arquivos de `src/components/ui/` e `src/components/icons/`, extrai importações (alias e relativas) e falha com qualquer origem fora de `react`, `react-dom`, `@base-ui/react/*` e da própria base; casos negativos em memória (`@/api/ClienteApi`, `../../session/ProvedorSessao`, `@modules/x/publico`) recusados pela mesma função (G52) — Cobre: FR-070, SC-017, D66, G52
- [ ] T278 [P] [US10] Testes do kit em `frontend/src/components/ui/Kit.test.tsx` e do hook em `frontend/src/components/ui/useFaixaLargura.test.ts` (asserções nativas do Vitest, sem `jest-dom`): `Botao` (variantes, `disabled`, `type` padrão `button`); `Campo` (rótulo associado, ajuda e erro por `aria-describedby`, `aria-invalid`); `Selecao` (`<select>` nativo com rótulo); `Cartao`; `Tabela` (`<caption>`, `<th scope="col">`, cabeçalho de linha `<th scope="row">`); `SeloSituacao` (texto sempre presente, não só cor); `DialogoConfirmacao` (`<dialog>`, foco inicial em "Cancelar", Esc cancela, foco volta ao gatilho); `Paginacao` ("Página N de M", anterior/próxima desabilitadas nas pontas); `EstadoVazio`; `useFaixaLargura` com `matchMedia` simulado (faixas `md`/`lg`, mudança dispara nova renderização) — Cobre: FR-066, FR-067, FR-068, D68
- [ ] T279 [P] Teste das regras de lint em `frontend/src/regrasLint.test.ts` (`// @vitest-environment node`, `ESLint.lintText` com a configuração do projeto sobre trechos sintéticos): `import { z } from 'zod'` recusado e `import * as z from 'zod'` aceito; `@base-ui/react` (raiz), `@base-ui/react/select` e `@base-ui/react/scroll-area` recusados, `@base-ui/react/menu` aceito; importar `@/api/contrato.gen` fora de `src/api/tipos.ts` recusado; chave de consulta literal (`queryKey: ['foundation', …]`) fora de `src/api/consultas*.ts` recusada; classe de cor fixa (`bg-slate-100`, `text-blue-700`) em `src/screens/**`, `src/components/**` e `src/app/shell/**` recusada; `@/api`, `@/session`, `@/app`, `@/screens`, `@modules/*` dentro de `src/components/ui/**` recusados; `@modules/*` na fundação fora de `src/app/composicao.ts` recusado — Cobre: FR-070, FR-071, FR-074, FR-075, D52, D53, D55, D56, D66, D67

### Implementation

- [ ] T280 Implementar `frontend/scripts/gerar-tipos-contrato.mjs` (só módulos nativos do Node, lê `specs/001-fullstack-foundation/contracts/openapi.json`, escreve `frontend/src/api/contrato.gen.ts`) e os scripts `tipos:gerar` e `tipos:verificar` em `frontend/package.json`; gerar o arquivo a partir do contrato vigente **2.3.0**; `frontend/src/api/tipos.ts` passa a reexportar os tipos gerados e manter só apelidos e derivados (`CodigoProblema = ProblemDetails['code']`, `ComposedModuleContract`), sem mudar os consumidores além das importações; `src/api/contrato.gen.ts` no `frontend/.prettierignore` (G51) (T275 verde) — Cobre: FR-071, D52
- [ ] T281 Passo `npm run tipos:verificar` em `.github/workflows/frontend-ci.yml` logo depois de `npm run tipos` (actions continuam fixadas por SHA; regras de `.github/instructions/pipeline-review.instructions.md`) — Cobre: FR-071, D52
- [ ] T282 [US10] Tokens semânticos em `frontend/src/styles/app.css` (`--cor-fundo`, `--cor-superficie`, `--cor-texto`, `--cor-texto-suave`, `--cor-borda`, `--cor-primaria`, `--cor-perigo`, `--cor-sucesso`, `--cor-aviso`, `--cor-foco` e os necessários aos estados existentes) registrados no `@theme` do Tailwind 4 (`bg-fundo`, `text-texto`…), **só com os valores claros atuais em `:root`** (G48); nenhuma cor nova — Cobre: FR-065, D67, G48
- [ ] T283 [US10] Mover `frontend/src/app/shell/faixaLargura.ts` para `frontend/src/components/ui/useFaixaLargura.ts` (`matchMedia` + `useSyncExternalStore`) e atualizar as importações da casca (`LayoutPrincipal.tsx`, `NavegacaoPrincipal.tsx`, `Cabecalho.tsx`) (T278 verde no hook) — Cobre: FR-067, D68
- [ ] T284 [US10] Kit visual em `frontend/src/components/ui/`: `Botao.tsx`, `Campo.tsx`, `Selecao.tsx`, `Cartao.tsx`, `Tabela.tsx`, `SeloSituacao.tsx`, `DialogoConfirmacao.tsx` (`<dialog>` nativo, padrão do diálogo de nova entrada da ADR 0004 §5), `Paginacao.tsx`, `EstadoVazio.tsx`; só visual (sem `ClienteApi`, sessão, consulta ou regra), só tokens, sem prop `style` (G55) (T278 verde) — Cobre: FR-068, D66, D68, G55
- [ ] T285 [US10] Aplicar kit e tokens às telas e componentes existentes **sem mudança de comportamento**: `frontend/src/screens/` (`TelaContexto.tsx`, `TelaEntrada.tsx`, `TelaIndisponivel.tsx`, `TelaEmpresaIndisponivel.tsx`, `TelaSemPermissaoContexto.tsx`, `PaginaNaoEncontrada.tsx`), `frontend/src/components/` (`FormularioEntrada.tsx` mantém a estrutura, D55; `MensagemErro`, `DialogoNovaEntrada`, `ListaPermissoes`, `ValidadeSessao`, `AvisoNovaVersao`, `IndicadorCarregamento`, `ReferenciaCopiavel`, `TituloTela`, `AreaProtegida`) e a casca (`frontend/src/app/shell/*`, `frontend/src/app/LayoutSimples.tsx`); testes Vitest existentes verdes sem mudar asserção (só importações) — Cobre: FR-066, FR-068, US10
- [ ] T286 Regras em `frontend/eslint.config.js`: `no-restricted-imports` por pasta (base sem `@/api`, `@/session`, `@/app`, `@/screens`, `@modules/*`; fundação sem `@modules/*` fora de `src/app/composicao.ts`; `contrato.gen` só em `src/api/tipos.ts`; `@base-ui/react` raiz, `select` e `scroll-area` vetados); `no-restricted-syntax` para `import { z } from 'zod'`, chave de consulta literal fora de `consultas*.ts` e literais de classe de cor fixa (`slate-`, `gray-`, `blue-`, `red-`, `green-`, `amber-`… com prefixos `bg-`/`text-`/`border-`/`ring-`) em telas, kit e casca (T277 e T279 verdes; `npm run lint` sem achado nas telas migradas em T285) — Cobre: FR-070, FR-074, FR-075, D52, D53, D55, D56, D66, D67
- [ ] T287 Pastas novas na lista fechada: `ui`, `accounts`, `settings` em `NOMES_PERMITIDOS` de `frontend/scripts/verificar-nomes-pastas.mjs`; `Accounts` em `TestesNomesPastas.NomesPermitidos` (`backend/tests/Platform.UnitTests/Architecture/TestesNomesPastas.cs`) — Cobre: FR-068, D68, Constituição IX
- [ ] T288 Aceite B1: A1, A2 (com `tipos:verificar`; provar que alterar um esquema do `openapi.json` sem regenerar faz o `tipos:verificar` falhar e desfazer), A3 (suíte E2E existente, axe sem violação nova), A4 (`api` e `operations`), A6 (contrato 2.3.0 inalterado; `contrato.gen.ts` igual ao gerado), A7; provar os casos negativos de SC-017 numa cópia descartável (quickstart §5 passos 2 e 3: `using Platform.Application.Access;` em `Platform.Domain/Results` e `@/api/ClienteApi` em `src/components/ui/Botao.tsx`); A5 não se aplica (sem migration)

**Checkpoint (B1)**: base e padrões no lugar, telas existentes no kit e nos tokens claros, sem mudança de comportamento; verificações da ADR 0009 ativas.

**Registro do checkpoint B1** (*a preencher*: data, branch e commit base; sem segredos, domínio nem IP)

| Item | Resultado |
|---|---|
| Ordem (TDD) | |
| Backend (A1) | |
| Frontend (A2) | |
| E2E (A3) | |
| Imagens (A4) | |
| Contrato e tipos (A6) | |
| SC-017 (casos negativos) | |
| Orçamento (JS inicial) | |
| Decisões de implementação | |
| Varredura (A7) | |
| CIs | pendente do PR da L5 para `main` |
| Não executado e por quê | |
| Passa adiante | |

---

## Phase 38: B2 — perfis, senha provisória, própria conta e tema (promove o contrato 2.4.0)

**Goal**: perfis em código com permissões calculadas a cada operação e fim das concessões individuais; migration `PerfisAdministracaoContas` validada como na v2; CLI com perfil, troca de perfil, desbloqueio e senhas provisórias; login com provisória e `AUTH_PASSWORD_EXPIRED`; filtro padrão-negar `FiltroTrocaSenhaPendente`; `GET /profiles`, `PATCH /me`, `PUT /me/theme`, `PUT /me/password`; histórico com autoria `Usuario`; no frontend, estado `trocaSenhaObrigatoria`, `/trocar-senha`, minha conta, troca da própria senha e tema (US9). Scripts, guia e E2E ajustados no mesmo bloco. Branch `feat/l5-b2-perfis-senha-tema` a partir de `feat/l5-administracao`. Depende da Phase 37.

**Independent Test**: empresa preparada pelo script com administrador do cliente, suporte e uma conta `usuario`, todas com senha provisória; a pessoa entra, cai em `/trocar-senha`, troca e chega a "Meu acesso"; qualquer outra rota antes da troca → 403 `PASSWORD_CHANGE_REQUIRED`; tema da conta aplicado sem flash; migração de um banco v2 com dados deixa todas as contas como `usuario` e B intacto (quickstart §2.1, §2.2 passos 1, 3 e 4, §2.5, §3).

### Tests — backend (escrever primeiro; devem falhar antes da implementação)

- [ ] T289 [P] [US8] Testes de unidade em `backend/tests/Platform.UnitTests/Access/TestesCodigosPerfil.cs` e `TestesRegrasSenhaProvisoria.cs`, e extensão de `TestesCodigosPermissao.cs`: `CodigosPerfil` com `administrador` ("Administrador") e `usuario` ("Usuário"), formato "`^[a-z][a-z0-9-]*$`, 1–64"; `RegrasSenhaProvisoria.Validade == TimeSpan.FromDays(7)`; situação da senha "`definitive` se `SenhaProvisoriaAte` nulo; `provisional` se futuro; `provisionalExpired` se passado" com `RelogioControlavel` no limite (±1 s); `foundation.accounts.read` "Listar e consultar as contas da empresa" e `foundation.accounts.manage` "Criar contas e alterar perfil, situação, senha e sessões" no catálogo da fundação; mapeamento `PreferenciaTema` (`Sistema`/`Claro`/`Escuro` ↔ `system`/`light`/`dark`) e `MotivoSituacaoConta` (`Desligamento`/`Afastamento`/`SuspeitaUsoIndevido`/`Outro` ↔ `dismissal`/`leave`/`suspectedMisuse`/`other`) — Cobre: FR-035, FR-036, FR-037, FR-057, D57, D59
- [ ] T290 [P] [US8] Testes de unidade em `backend/tests/Platform.UnitTests/Modules/TestesCatalogoPerfisEfetivo.cs`: Administrador = todo o catálogo efetivo (fundação + módulos compostos), sem lista; Usuário = `foundation.context.read` + inclusões declaradas pelos módulos; produto sem módulo → perfis só com a fundação; código desconhecido → conjunto vazio; comparação de conjuntos para escalada ("autor contém o conjunto do perfil-alvo") e para "administrador ativo" ("perfil cujo conjunto contém todo o catálogo efetivo"), inclusive com um perfil hipotético de teste com tudo — Cobre: FR-035, FR-036, FR-038, FR-039, FR-048, D57
- [ ] T291 [P] [US8] Estender `backend/tests/Platform.UnitTests/Modules/TestesValidadorComposicaoModulos.cs`: `InclusoesPerfil` com perfil não declarado → `PERFIL_DESCONHECIDO`; permissão que não é do próprio módulo → `PERFIL_PERMISSAO_INVALIDA`; inclusão no `administrador` → `PERFIL_ADMINISTRADOR_IMPLICITO`; módulo sem `InclusoesPerfil` continua válido; cada id reservado de G47 (`foundation`, `entrar`, `contexto`, `api`, `openapi`, `health`, `assets`, `contas`, `minha-conta`, `trocar-senha`) → `MODULO_ID_RESERVADO` — Cobre: FR-036, FR-054, D57, D71, G47
- [ ] T292 [P] [US8] Testes de unidade em `backend/tests/Platform.UnitTests/Access/TestesValidadoresMinhaConta.cs`: `ValidadorRequisicaoTrocarPropriaSenha` (senha atual obrigatória; nova com a política de FR-042 — 12 a 128, maiúscula, minúscula, dígito e símbolo — erro por campo sem ecoar valor); `ValidadorRequisicaoAtualizarMinhaConta` (nome de exibição 1 a 120 depois de aparar); `ValidadorRequisicaoPreferenciaTema` (só `system`, `light`, `dark`); chaves de erro camelCase pelo `ResolvedorNomePropriedadeJson` — Cobre: FR-042, FR-058, FR-063
- [ ] T293 [P] [US8] Estender `backend/tests/Platform.UnitTests/Operations/TestesInterpretadorComandos.cs`: `conta criar` exige `--perfil` e aceita `--suporte`; `conta trocar-perfil --id-usuario --perfil`; `conta desativar [--motivo desligamento|afastamento|suspeita-uso-indevido|outro]` (valor fora → `MOTIVO_DESCONHECIDO`); `conta desbloquear --id-usuario`; `conta reativar` sem parâmetro de senha; `permissao conceder` e `permissao revogar` reconhecidos só para `COMANDO_SUBSTITUIDO` ("use conta trocar-perfil"); parâmetros desconhecidos ou duplicados recusados — Cobre: FR-060, D64
- [ ] T294 [P] [US8] Teste de arquitetura em `backend/tests/Platform.UnitTests/Architecture/TestesListaPermitidaSenhaProvisoria.cs` (G56): enumera todos os endpoints de `App.Api` (fundação e rotas de módulos) e falha se alguma rota protegida não tiver o `FiltroTrocaSenhaPendente` ou se o metadado de permissão com senha provisória estiver fora de exatamente `GET /api/v1/me`, `GET /api/v1/tenant`, `GET /api/v1/antiforgery-token`, `DELETE /api/v1/sessions/current` e `PUT /api/v1/me/password`; saúde e interface estática não protegidas ficam fora — Cobre: FR-057, SC-018, D59, G56
- [ ] T295 [P] [US8] Testes de migration em `backend/tests/Platform.IntegrationTests/Tenancy/TestesMigracaoPerfisAdministracaoContas.cs` (padrão da T254 da 001): **banco novo** com a cadeia completa e reaplicação sem efeito; **atualização** de A migrado até `20261208125622_PermissoesAgendadorSessoes`, com dados sintéticos (contas ativas e desativadas, concessões, sessões, registros de todos os tipos, inclusive `ConcederPermissao`) e privilégios capturados → migrar só A: contagens preservadas, toda conta com `CodigoPerfil = 'usuario'`, `PreferenciaTema = 'Sistema'`, `ContaSuporte = false`, `PrimeiroAcessoConcluido = true`, `SenhaProvisoriaAte` nulo (senhas existentes não viram provisórias), `DesativadaEm` = `AtualizadoEm` (ou `CriadoEm`) nas contas com `EstaAtivo = false` e motivo nulo, `access.permissoes_usuario` inexistente, registros antigos válidos nos CHECKs novos, privilégios exatamente os de data-model §5, **B intacto**; readiness da versão atual recusa banco sem a migration; `TestesMigracaoInicialCongelada` verde; nenhuma migration contém `INSERT` em `access.usuarios` (SC-019) — Cobre: FR-059, SC-019, D63
- [ ] T296 [P] [US8] Estender `backend/tests/Platform.IntegrationTests/Tenancy/TestesPrivilegiosERestricoes.cs` com os CHECKs do data-model, cada um com caso aceito e recusado: `ck_usuarios_codigo_perfil`, `ck_usuarios_preferencia_tema`, `ck_usuarios_desativacao` ("`"EstaAtivo" = ("DesativadaEm" IS NULL)` e `"MotivoDesativacao" IS NULL OR "DesativadaEm" IS NOT NULL`"), `ck_usuarios_bloqueio`, `ck_usuarios_suporte_administrador` ("`NOT "ContaSuporte" OR "CodigoPerfil" = 'administrador'`"), `ck_usuarios_motivo_bloqueio`/`ck_usuarios_motivo_desativacao`, `ck_operacoes_acesso_papel_executor` (`Usuario` exige `IdUsuarioAutor` e `LoginOperador` nulo e tipo fora de `LimparSessoes`, `RevogarTodasSessoes`, `RevisarAcesso`, `ConcederPermissao`, `RevogarPermissao`), `ck_operacoes_acesso_perfil`, `ck_operacoes_acesso_motivo`, `ck_operacoes_acesso_correcao`, `ck_operacoes_acesso_tipo_operacao`; runtime com `SELECT, INSERT, UPDATE` em `usuarios` e só `INSERT` em `operacoes_acesso`; nenhuma identidade com `UPDATE`/`DELETE` em `operacoes_acesso` — Cobre: FR-051, data-model §2, §3, §5, D58, D62
- [ ] T297 [P] [US8] Testes HTTP em `backend/tests/Platform.IntegrationTests/Http/TestesSenhaProvisoria.cs`: login com provisória vigente cria sessão e `/me` devolve `passwordStatus = provisional`; com ela, `GET /context`, `PATCH /me`, `PUT /me/theme` e `GET /profiles` → 403 `PASSWORD_CHANGE_REQUIRED` sem renovar a sessão, e as cinco rotas da lista permitida funcionam; `RelogioControlavel` em +7 dias e 1 s: provisória **correta** → 401 `AUTH_PASSWORD_EXPIRED` sem sessão e sem contar falha, senha errada → `AUTH_INVALID` e conta falha; sessão aberta com provisória vencida: `PUT /me/password` → 409 `CONTA_SENHA_PROVISORIA_VENCIDA`; `BloqueadaEm` preenchido → login `AUTH_INVALID` genérico e sessão existente → 401 `AUTH_REQUIRED`; `UltimoAcessoEm` gravado no login bem-sucedido e não em requisição comum; conflito na gravação repetido até 3 vezes antes de 503 — Cobre: FR-043, FR-057, SC-018, D58, D59
- [ ] T298 [P] [US8] Testes HTTP em `backend/tests/Platform.IntegrationTests/Http/TestesTrocaPropriaSenha.cs`: sucesso → 204 com `Set-Cookie`, sessão atual substituída (cookie novo vale, o antigo → 401), outras sessões da conta revogadas, `SenhaProvisoriaAte` nulo, `PrimeiroAcessoConcluido = true`, um registro `TrocarPropriaSenha` com `PapelExecutor = Usuario`, `IdUsuarioAutor` = a própria conta e nenhuma senha/hash; atual errada → 422 `CONTA_SENHA_ATUAL_INCORRETA` e uma falha contada; quinta falha → bloqueio temporário que revoga todas as sessões, inclusive a atual; nova igual → 422 `CONTA_SENHA_IGUAL_ATUAL`; fora da política → 400 por campo sem ecoar; sem CSRF → 400 `CSRF_INVALID` sem efeito nem registro; 4ª troca no minuto → 429 `RATE_LIMITED` com `Retry-After` e sem renovar a sessão (G50); sem sessão → 401 `AUTH_REQUIRED`, instalação inativa → 409 `TENANT_UNAVAILABLE` e falha simulada de persistência → 503, validando o `code`; log capturado sem e-mail, nome, senha ou id de sessão — Cobre: FR-051, FR-056, FR-058, NFR-017, SC-011, D59, D61, G50
- [ ] T299 [P] [US8] [US9] Testes HTTP em `backend/tests/Platform.IntegrationTests/Http/TestesMinhaContaETema.cs`: `GET /me` com `profile`, `themePreference` e `passwordStatus`; `PATCH /me` com nome válido → 200 `CurrentUser` e um registro `CorrigirProprioNome` com `NomeAnterior`/`NomeNovo`; campo `email` no corpo → 400 (desserialização rígida); `PUT /me/theme` → 204, persistido, devolvido no `/me` seguinte, **sem** registro no histórico; CSRF exigido nas três mutações; `GET /profiles` → 200 com os perfis, nomes pt-BR e `assignable` calculado pela comparação de conjuntos do autor; sem `foundation.accounts.read` → 403 `TENANT_ACCESS_DENIED` sem dado; `/context` com `permissions` do perfil; permissão do módulo sintético incluída no `usuario` chega à conta sem migração; conta com perfil desconhecido do catálogo → permissões vazias, 403 no `/context` e aviso no log sem dado pessoal; para `GET /me`, `PATCH /me`, `PUT /me/theme` e `GET /profiles`, cada status declarado no 2.4.0: 401 `AUTH_REQUIRED` sem sessão, 409 `TENANT_UNAVAILABLE` com instalação inativa e 503 com falha simulada de persistência, validando o `code` (os de `PUT /me/password` ficam na T298, com o 401, 409 e 503 acrescentados lá) — Cobre: FR-036, FR-038, FR-039, FR-058, FR-061, FR-063, D57, D60, G49
- [ ] T300 [P] [US8] Testes de integração em `backend/tests/Platform.IntegrationTests/Operations/TestesOperacoesPerfis.cs` (e `TestesOperacoesContaPermissao.cs` reescrito, G53): `conta criar --perfil` (perfil desconhecido → `PERFIL_DESCONHECIDO`; `--suporte` com `usuario` → `SUPORTE_EXIGE_ADMINISTRADOR`; senha por pipe gravada como provisória +7 dias, `PrimeiroAcessoConcluido = false`, registro `CriarConta` com `CodigoPerfilNovo`); `conta trocar-perfil` (encerra sessões; `PERFIL_JA_APLICADO`; rebaixar o último administrador ativo → `ULTIMO_ADMINISTRADOR` com registro `Negado`; suporte só com `administrador`); `conta desativar` (último administrador; `--motivo` gravado em `MotivoSituacao` ou nulo); `conta reativar` (lê a senha provisória nova por pipe; a anterior deixa de valer; bloqueio administrativo mantido); `conta desbloquear` (limpa `BloqueadaEm`, `MotivoBloqueio`, `LockoutEnd`, `AccessFailedCount`; sem bloqueio → `SITUACAO_JA_APLICADA`); `conta redefinir-senha` (provisória +7 dias, remove lockout); `permissao conceder/revogar` → `COMANDO_SUBSTITUIDO`, saída não zero, **sem conectar ao banco** e sem registro; `acesso revisar` com `contas[]` no formato de operations §5 (perfil, `perfilConhecido`, situação, motivo, `contaSuporte`, `senhaProvisoria`, `ultimoAcessoEm`, `bloqueadaAte`, sem `permissoes`); a CLI faz tudo sobre a conta de suporte — Cobre: FR-048, FR-050, FR-059, FR-060, SC-019, D58, D64, G53
- [ ] T301 [P] Testes de contrato: `VersaoContratoVigente = "2.4.0"` em `backend/tests/Platform.ContractTests/Health/TestesContratoHealthEOpenApi.cs` (vermelho até a promoção em T320) e o catálogo `ErrosConta` incluído em `backend/tests/Platform.ContractTests/Architecture/TestesArquiteturaValidacaoErros.cs` (códigos únicos entre catálogos e no padrão; `NaoAutenticado` só em `ErrosAcesso`) — Cobre: FR-053, FR-055, D60

### Tests — frontend e E2E (escrever primeiro)

- [ ] T302 [P] Apoio de E2E `frontend/e2e/support/falhasApi.ts` (G54, D69): `simularIndisponivel(page, padrao)` (503 `DEPENDENCY_UNAVAILABLE`), `simularLimiteTaxa(page, padrao, segundos)` (429 `RATE_LIMITED` com `Retry-After`), `simularConflito(page, padrao, code)` (409 com o código pedido), todos com Problem Details válido (`traceId` de 32 hexadecimais) via `page.route` sobre `/api/v1/**`, só a resposta simulada, e `limpar()` com `page.unroute` — Cobre: FR-076, D69, G54
- [ ] T303 [P] [US8] [US9] Estender `frontend/src/session/ProvedorSessao.test.tsx` e `frontend/src/api/ClienteApi.test.ts`: `/me` com `passwordStatus` `provisional` ou `provisionalExpired` → estado `trocaSenhaObrigatoria`, casca e consultas protegidas não montam; 403 `PASSWORD_CHANGE_REQUIRED` em qualquer resposta → evento `aoTrocaSenhaExigida` do ouvinte de sessão → mesmo estado; sucesso da troca → refaz `/me` e vai a `autenticado` sem nova entrada; `aplicarTema(preferencia)` chamado **antes** de sair de `carregando` (ordem verificada); "Sair" e troca de conta removem `data-tema`; revalidação de `/me` com outro tema aplica o novo (outras abas) — Cobre: FR-057, FR-063, FR-064, D67, D72
- [ ] T304 [P] [US8] Testes de tela com `simulacaoFetch` em `frontend/src/screens/settings/TelaTrocaSenhaObrigatoria.test.tsx`, `TelaTrocarMinhaSenha.test.tsx` e `TelaMinhaConta.test.tsx`: campos senha atual, nova e confirmação; regras visíveis antes do envio; validação Zod igual à do servidor (confirmação diferente, fora da política); 400 `INPUT_INVALID` ligado aos campos; 422 `CONTA_SENHA_ATUAL_INCORRETA` no campo senha atual ("Senha atual incorreta."); 422 `CONTA_SENHA_IGUAL_ATUAL` no campo nova; campos de senha limpos depois de qualquer falha; 429 com prazo de `Retry-After`; `provisionalExpired` mostra só a orientação e "Sair"; sucesso obrigatório → `/contexto`; sucesso voluntário → aviso "Senha trocada. As outras sessões foram encerradas." e permanece; minha conta: nome editável com "Salvar" (sucesso atualiza o cabeçalho), e-mail como texto, sem campo — Cobre: FR-042, FR-057, FR-058, FR-074, D55, ui.md §4
- [ ] T305 [P] [US9] Testes em `frontend/src/session/aplicarTema.test.ts` e `frontend/src/app/shell/LayoutPrincipal.test.tsx`: `aplicarTema('Claro'|'Escuro')` grava `data-tema` (`claro`/`escuro`) no `<html>` e `'Sistema'` remove o atributo; seletor "Tema" (`<select>` nativo, rótulo visível, opções Sistema/Claro/Escuro, valor atual) na barra do usuário e no topo do painel "Menu" abaixo de `md`; troca otimista com `PUT /me/theme`; falha → volta ao anterior e aviso `role="alert"` "Não foi possível salvar o tema. Tente de novo."; telas sem sessão sem seletor; nome do usuário como link para "Minha conta" — Cobre: FR-061, FR-062, FR-063, D67, ui.md §2, §5
- [ ] T306 [P] [US8] Estender `frontend/src/screens/TelaEntrada.test.tsx` e `frontend/src/components/DialogoNovaEntrada.test.tsx`: 401 `AUTH_PASSWORD_EXPIRED` → "Sua senha provisória venceu. Peça uma nova senha ao administrador da empresa." na entrada e no diálogo de nova entrada — Cobre: FR-057, ui.md §4
- [ ] T307 [P] [US8] [US9] E2E `frontend/e2e/senha-provisoria.spec.ts` e `frontend/e2e/tema.spec.ts` (escuta de console falhando em erro de CSP; axe): conta nova com provisória entra e vê só `/trocar-senha` e "Sair"; `GET /api/v1/context` pelo contexto da página → 403 `PASSWORD_CHANGE_REQUIRED`; troca → "Meu acesso" sem nova entrada, tempo da entrada à chegada registrado (≤ 1 min, SC-018); "Trocar minha senha" encerra outra sessão da mesma conta e mantém a aba; senha atual errada mostra o erro no campo. Tema: `colorScheme: 'dark'` → entrada escura sem seletor; conta "Sistema" acompanha a mudança de esquema sem recarregar; escolher "Claro" muda na hora; recarga com sistema escuro e conta "Claro" → `data-tema` e cor computada do `<main>` claros no primeiro quadro com o cabeçalho visível; contexto novo (outro navegador) → claro; `simularIndisponivel` no `PUT /me/theme` → volta ao anterior com aviso; axe nos dois esquemas em todas as telas existentes e nas novas desta fase — Cobre: FR-057, FR-058, FR-061–FR-065, NFR-016, SC-014, SC-018, D67, D69

### Implementation — backend

- [ ] T308 [US8] Domínio em `backend/src/Platform.Domain/Access/`: `CodigosPerfil.cs` (catálogo fechado, código e nome pt-BR), `PreferenciaTema.cs`, `MotivoSituacaoConta.cs`, `RegrasSenhaProvisoria.cs` (`Validade = TimeSpan.FromDays(7)` com `/// <summary>`, usada pela interface e pela CLI; derivação de `SituacaoSenha`), `TipoOperacaoAcesso.cs` (+`BloquearConta`, `DesbloquearConta`, `TrocarPerfil`, `TrocarPropriaSenha`, `CorrigirDadosConta`, `CorrigirProprioNome`), `PapelExecutorOperacao.cs` (+`Usuario`), `CodigosPermissao.cs` (`foundation.accounts.read`, `foundation.accounts.manage` com as descrições de D57) (T289 verde) — Cobre: FR-035, FR-036, FR-037, FR-057, D57, D59, D62
- [ ] T309 [US8] Catálogo `backend/src/Platform.Application/Access/ErrosConta.cs` com **todos** os códigos `CONTA_*` de D60 (404 `CONTA_NAO_ENCONTRADA`; 409 `CONTA_EMAIL_JA_CADASTRADO`, `CONTA_ULTIMO_ADMINISTRADOR`, `CONTA_SITUACAO_JA_APLICADA`, `CONTA_ALTERACAO_CONCORRENTE`, `CONTA_PRIMEIRO_ACESSO_CONCLUIDO`, `CONTA_DESATIVADA`, `CONTA_SENHA_PROVISORIA_VENCIDA`; 422 `CONTA_PROPRIA_ACAO_VEDADA`, `CONTA_PERFIL_DESCONHECIDO`, `CONTA_ESCALADA_VEDADA`, `CONTA_SUPORTE_PROTEGIDA`, `CONTA_SENHA_ATUAL_INCORRETA`, `CONTA_SENHA_IGUAL_ATUAL`), usados nas Phases 38 e 39; `AUTH_PASSWORD_EXPIRED` (401) e `PASSWORD_CHANGE_REQUIRED` (403) em `backend/src/Platform.Application/Access/ErrosAcesso.cs` (T301 verde no catálogo) — Cobre: FR-053, FR-057, D60
- [ ] T310 [US8] Composição em `backend/src/Platform.Modules/`: `DeclaracaoModulo.InclusoesPerfil` opcional (código do perfil → permissões do próprio módulo); `CatalogoPerfisEfetivo.cs` (singleton montado ao lado do `CatalogoPermissoesEfetivo`, registrado em `ConfiguracaoModulos.cs`); códigos `PERFIL_DESCONHECIDO`, `PERFIL_PERMISSAO_INVALIDA`, `PERFIL_ADMINISTRADOR_IMPLICITO` em `ExcecaoComposicaoModulos.cs` e validação em `ValidadorComposicaoModulos.cs`; constante única de ids reservados com a lista de G47; módulo sintético `backend/tests/Modules/Teste.ModuloSintetico/ModuloSintetico.cs` com uma inclusão no `usuario` (T290, T291 verdes) — Cobre: FR-035, FR-036, FR-038, FR-054, D57, D71, G47
- [ ] T311 [US8] Persistência em `backend/src/Platform.Infrastructure/Persistence/TenantAccess/`: `Entities/UsuarioAplicacao.cs` com `CodigoPerfil`, `PreferenciaTema`, `ContaSuporte`, `PrimeiroAcessoConcluido`, `SenhaProvisoriaAte`, `UltimoAcessoEm`, `BloqueadaEm`, `MotivoBloqueio`, `DesativadaEm`, `MotivoDesativacao` (cada uma com `/// <summary>`); `Configurations/ConfiguracaoModeloAcesso.cs` com `.HasComment(...)` e as regras do data-model: `CodigoPerfil` "`character varying(64)` não nulo; CHECK `ck_usuarios_codigo_perfil` (`^[a-z][a-z0-9-]*$`)", `PreferenciaTema` "`character varying(16)` não nulo; CHECK `ck_usuarios_preferencia_tema` (`Sistema`, `Claro`, `Escuro`)", `MotivoBloqueio`/`MotivoDesativacao` "`character varying(32)` anulável; CHECK do enum", `SenhaProvisoriaAte`/`UltimoAcessoEm`/`BloqueadaEm`/`DesativadaEm` `timestamptz` anuláveis, os CHECKs `ck_usuarios_desativacao`, `ck_usuarios_bloqueio`, `ck_usuarios_suporte_administrador`, `ck_usuarios_motivo_*` e os índices `ix_usuarios_codigo_perfil`, `ix_usuarios_ultimo_acesso_em`, `ix_usuarios_nome_exibicao`; `Entities/RegistroOperacaoAcesso.cs` e `Configurations/ConfiguracaoRegistroOperacaoAcesso.cs` com `IdUsuarioAutor` (UUID anulável, sem FK), `LoginOperador` anulável, `CodigoPerfilAnterior`/`CodigoPerfilNovo` "`character varying(64)` anuláveis", `MotivoSituacao` "`character varying(32)` anulável", `NomeAnterior`/`NomeNovo` "`character varying(120)` anuláveis", `EmailAnterior`/`EmailNovo` "`character varying(254)` anuláveis", os CHECKs de data-model §3 e o índice `ix_operacoes_acesso_id_usuario_autor_registrada_em`; `Validar()` da entidade coerente com os CHECKs; remover `Entities/PermissaoUsuario.cs`, sua configuração e o `DbSet` de `AcessoTenantDbContext.cs` — Cobre: FR-043, FR-044, FR-046, FR-051, FR-063, data-model §2–§4, D58, D62
- [ ] T312 [US8] Gerar a migration incremental com `dotnet ef migrations add PerfisAdministracaoContas --project backend/src/Platform.Infrastructure --startup-project backend/src/App.Api --context AcessoTenantDbContext --output-dir Persistence/TenantAccess/Migrations --namespace Platform.Infrastructure.Persistence.TenantAccess.Migrations` (sem tocar a inicial nem a do agendador) e completá-la na ordem de D63: colunas com os valores das linhas existentes (`'usuario'`, `'Sistema'`, `false`, `true`, demais nulas; `DesativadaEm` = `AtualizadoEm` ou `CriadoEm` onde `EstaAtivo = false`); CHECKs e índices; colunas e CHECKs de `operacoes_acesso`; `DROP TABLE access.permissoes_usuario`; GRANTs do runtime (`INSERT` em `usuarios` e em `operacoes_acesso`) e retirada dos privilégios sobre a tabela removida; `Down` para desenvolvimento (não é caminho de recuperação, D63); arquivo em LF (T295, T296 verdes) — Cobre: FR-059, D63
- [ ] T313 [US8] `infra/docker/bps-reaplicar-privilegios.sql` com os privilégios de data-model §5 (runtime `SELECT, INSERT, UPDATE` em `usuarios` e `INSERT` em `operacoes_acesso`; nada sobre `permissoes_usuario`) no mesmo conjunto da migration; `infra/scripts/verificar-restauracao.sh` verde com a cadeia nova (privilégios do banco restaurado iguais aos de um recém-migrado) — Cobre: FR-059, D62, D63, Constituição VIII
- [ ] T314 [US8] Helpers e testes existentes (G53): `backend/tests/Platform.IntegrationTests/Http/Support/ContasSinteticas.cs` ganha `DefinirPerfilAsync` e perde `ConcederPermissaoDiretaAsync`, `RevogarPermissaoAsync` e `PermissoesAsync`; ajustar `Fixtures/FixtureInstalacaoPostgres.cs`, `Support/*` e os testes que usam `PermissaoUsuario` ou concessão direta (entre eles `Http/TestesContextoModulosEPermissoes.cs`, `Load/SuporteCargaSintetica.cs`, `Access/TestesPersistenciaUsuarioTenant.cs`, `Operations/TestesOperacoesContaPermissao.cs`) sem enfraquecer asserções; contagem de testes removidos/migrados registrada no checkpoint — Cobre: FR-038, G53
- [ ] T315 [US8] Permissões pelo perfil a cada operação: a validação da sessão (`backend/src/Platform.Application/Access/UseCases/ValidacaoSessaoAtual.cs`, `backend/src/Platform.Infrastructure/Access/RepositorioSessoes.cs`) lê também `CodigoPerfil`, `BloqueadaEm` e `SenhaProvisoriaAte` na mesma consulta da conta; `BloqueadaEm` invalida como conta bloqueada; `backend/src/Platform.Infrastructure/Access/ConsultaContextoAcesso.cs`, `backend/src/Platform.Modules/Authorization/FiltroExigirPermissao.cs` e `FiltroPermissaoRotaModulo.cs` perguntam ao `CatalogoPerfisEfetivo`; nenhuma permissão copiada para sessão ou claim; perfil desconhecido → conjunto vazio com aviso no log (código, sem dado pessoal) (T299 verde) — Cobre: FR-038, FR-052, D57, D58, D61, G49
- [ ] T316 [US8] Login em `backend/src/Platform.Application/Access/UseCases/CasoUsoLogin.cs`, `backend/src/Platform.Infrastructure/Access/ServicoCredenciaisIdentity.cs` e `GerenciadorUsuariosAplicacao.cs`: `BloqueadaEm` → `AUTH_INVALID` genérico; provisória correta e vencida (instante do `TimeProvider`) → 401 `AUTH_PASSWORD_EXPIRED`, sem sessão e sem contar falha; senha errada segue `AUTH_INVALID` e conta falha; `UltimoAcessoEm` gravado na mesma transação da emissão da sessão, com até 3 tentativas em conflito antes de 503 (T297 verde) — Cobre: FR-043, FR-057, D58, D59
- [ ] T317 [US8] `backend/src/Platform.Modules/Authorization/FiltroTrocaSenhaPendente.cs` (padrão **negar**: 403 `PASSWORD_CHANGE_REQUIRED` enquanto `SenhaProvisoriaAte` não for nulo) e o metadado de endpoint que libera a lista permitida, aplicado só às cinco rotas de D59 em `backend/src/App.Api/Access/EndpointsAcesso.cs`; registrado em toda rota protegida da fundação e de módulos (`backend/src/App.Api/Modules/EndpointsModulos.cs`), na posição 6 da ordem de D61 (depois de `FiltroInstalacaoAtiva`, antes de `FiltroExigirPermissao` e de `FiltroRegistroUsoSessao`) (T294, T297 verdes) — Cobre: FR-057, SC-018, D59, D61
- [ ] T318 [US8] [US9] Casos de uso da própria conta em `backend/src/Platform.Application/Access/Accounts/`: `CasoUsoTrocarPropriaSenha.cs`, `CasoUsoAtualizarMinhaConta.cs`, `CasoUsoAtualizarPreferenciaTema.cs`, `CasoUsoListarPerfis.cs`, com `RequisicaoTrocarPropriaSenha`, `RequisicaoAtualizarMinhaConta`, `RequisicaoPreferenciaTema` e validadores `Validador<Requisicao...>` (sem banco nem relógio); porta em `backend/src/Platform.Application/Access/Ports/` e adaptador `backend/src/Platform.Infrastructure/Access/Accounts/RepositorioMinhaConta.cs`: troca da senha na transação de D59 (confere a atual com `CheckPasswordAsync` e `AccessFailedAsync`, política, diferença, hash, `SecurityStamp`, revogação de todas as sessões com versão conferida, sessão nova pelo caminho do login, registro `TrocarPropriaSenha`); correção do nome com `CorrigirProprioNome`; tema sem registro; falha ao gravar o registro → rollback e 503 (T292, T298, T299 verdes) — Cobre: FR-051, FR-058, FR-063, D59, D62
- [ ] T319 [US8] [US9] Endpoints: `PATCH /api/v1/me`, `PUT /api/v1/me/theme`, `PUT /api/v1/me/password` e os campos novos de `GET /me` em `backend/src/App.Api/Access/EndpointsAcesso.cs` e `ModelosRespostaAcesso.cs`; `GET /api/v1/profiles` em `backend/src/App.Api/Accounts/EndpointsPerfis.cs`; ordem de D61, `Cache-Control: no-store`, CSRF nas mutações; `backend/src/App.Api/Accounts/OpcoesLimiteContas.cs` no padrão de `OpcoesLimiteLogin` (`MutacoesContasPorJanela = 10`, `TrocasSenhaPorJanela = 3`, `Janela = TimeSpan.FromMinutes(1)`, nomes `PoliticaMutacoesContas` e `PoliticaTrocaSenha`, cada um com `/// <summary>`; fixos em produção, só a fábrica de testes troca a instância, G11) e a política `PoliticaTrocaSenha` (`PartitionedRateLimiter` nativo, partição pelo `IdUsuario`, janela fixa, fila zero, 429 `RATE_LIMITED` com `Retry-After`, sem renovar a sessão) aplicada a `PUT /me/password` (G50) (T297–T299 verdes) — Cobre: FR-056, FR-058, FR-061, FR-063, D60, D61, G50
- [ ] T320 [US8] Promover o contrato **2.4.0** no mesmo conjunto das rotas: copiar de `specs/002-administracao-contas-interface/contracts/openapi-alvo.json` para `specs/001-fullstack-foundation/contracts/openapi.json` as operações `listProfiles`, `updateCurrentUser`, `updateThemePreference`, `changeOwnPassword`, o `CurrentUser` com `profile`, `themePreference` e `passwordStatus`, os esquemas usados e os códigos `PASSWORD_CHANGE_REQUIRED` e `AUTH_PASSWORD_EXPIRED` (`info.version = 2.4.0`); ajustar `backend/src/App.Api/OpenApi/TransformadorDocumentoOpenApi.cs` se preciso; `npm run tipos:gerar` (→ `frontend/src/api/contrato.gen.ts`) e apelidos em `frontend/src/api/tipos.ts`; divergência entre implementado e alvo corrigida no alvo no mesmo PR (D60) (T301 verde; `tipos:verificar` verde) — Cobre: FR-055, D52, D60
- [ ] T321 [US8] CLI (D64) em `backend/src/Platform.Operations/` (`InterpretadorComandos.cs`, `Program.cs`, `SaidaResultadoJson.cs`) e `backend/src/Platform.Application/Access/Operations/`: `CasoUsoCriarConta.cs` (perfil obrigatório, `--suporte`, provisória +7 dias, `PrimeiroAcessoConcluido = false`), `CasoUsoTrocarPerfil.cs` (novo), `CasoUsoDesbloquearConta.cs` (novo), `CasoUsoDesativarConta.cs` (motivo, último administrador), `CasoUsoReativarConta.cs` (senha provisória nova por `ITerminalSenha`, mantém bloqueio administrativo), `CasoUsoRedefinirSenha.cs` (provisória), `CasoUsoRevisarAcesso.cs` e `ContaRevisada.cs` (formato novo); remover `CasoUsoConcederPermissao.cs` e `CasoUsoRevogarPermissao.cs` (os comandos respondem `COMANDO_SUBSTITUIDO` no interpretador, sem banco); adaptadores `backend/src/Platform.Infrastructure/Access/Operations/ManutencaoContasIdentity.cs` e `LeituraRevisaoAcesso.cs`; trava do último administrador em `backend/src/Platform.Infrastructure/Access/TravaUltimoAdministrador.cs` (`pg_advisory_xact_lock` com chave fixa da fundação, contagem dos administradores ativos **depois** do lock; reutilizada na Phase 39) (T293, T300 verdes) — Cobre: FR-048, FR-050, FR-059, FR-060, D58, D64
- [ ] T322 [US8] Scripts, guia e preparo do E2E no mesmo conjunto (D64): `infra/scripts/preparar-acesso-local.ps1` cria o administrador do cliente (`--perfil administrador`), a conta de suporte (`--perfil administrador --suporte`) e contas `usuario`, sem `permissao conceder`, e a conta "sem" com o perfil inexistente gravado pelo owner só no banco local do E2E (G49); gera para cada conta a senha provisória e a definitiva e as exporta ao Playwright; `frontend/e2e/support/ambiente.ts` e `fixtures.ts` com as contas novas e a troca da provisória no primeiro login pelo mesmo caminho da interface (`/trocar-senha`), mantendo `entrarAteContexto` para os specs da L3/L4; `docs/operacao/publicacao.md` com a preparação de empresa (cliente + suporte, conferência por `acesso revisar`) e a "Atualização para a L5" de operations §6 (listagem antes, cópia, migration, comparação, `conta trocar-perfil`, suporte, reativação; consulta do histórico com `PapelExecutor = 'Usuario'`); varredura sem e-mail, senha ou domínio real — Cobre: FR-050, FR-059, FR-060, SC-019, SC-020, D64, G49

### Implementation — frontend

- [ ] T323 [US8] [US9] Sessão: evento `aoTrocaSenhaExigida` no ouvinte de sessão de `frontend/src/api/ClienteApi.ts`; estado `trocaSenhaObrigatoria` em `frontend/src/session/estadosSessao.ts` e `ProvedorSessao.tsx` (de `passwordStatus` ou do 403); `frontend/src/session/aplicarTema.ts` chamado antes de sair de `carregando` e removido em "Sair"/troca de conta; `frontend/src/app/Roteador.tsx` mostra só `/trocar-senha` nesse estado (e `/trocar-senha` com senha definitiva redireciona a `/contexto`) (T303 verde) — Cobre: FR-057, FR-063, FR-064, D67, D72
- [ ] T324 [US9] Tema: paleta E2 da [tabela G57](#paleta-do-tema-g57) em `frontend/src/styles/app.css` (os valores claros substituem os atuais da B1 e os escuros entram) (`@media (prefers-color-scheme: dark) { :root:not([data-tema='claro']) { … } }` e `:root[data-tema='escuro']`), contraste AA nos dois para texto, bordas de campo, foco, erro, desabilitado, selos e diálogos; `<meta name="color-scheme" content="light dark">` em `frontend/index.html` (sem script nem estilo inline); seletor "Tema" em `frontend/src/app/shell/Cabecalho.tsx` e no painel abaixo de `md` (`NavegacaoPrincipal.tsx`/`LayoutPrincipal.tsx`); mutação otimista `PUT /me/theme` pelo `ClienteApi` em `frontend/src/api/consultasFundacao.ts`, com volta ao anterior e aviso `role="alert"` (T305 verde) — Cobre: FR-061, FR-062, FR-063, FR-064, FR-065, D67, G48, G57
- [ ] T325 [US8] Telas em `frontend/src/screens/settings/`: `TelaTrocaSenhaObrigatoria.tsx` (em `LayoutSimples`, só nome da empresa e da conta, formulário e "Sair"; `provisionalExpired` só com a orientação), `TelaMinhaConta.tsx` e `TelaTrocarMinhaSenha.tsx`, com TanStack Form + esquema Zod no arquivo da tela (`import * as z from 'zod'`, mesmas regras do servidor, mensagens pt-BR) e erros do servidor por campo; rotas `/minha-conta` e `/minha-conta/senha` por `React.lazy` com `IndicadorCarregamento` no `Suspense` e `/trocar-senha` fora da casca, em `frontend/src/app/Roteador.tsx`; `frontend/src/components/ui/Avisos.tsx` (`@base-ui/react/toast`, provedor dentro do chunk de `settings`, `role="status"`, G55); mensagem de `AUTH_PASSWORD_EXPIRED` em `TelaEntrada.tsx` e `DialogoNovaEntrada.tsx`; TanStack Form, Zod e Base UI fora do chunk inicial (T304, T306 verdes) — Cobre: FR-042, FR-057, FR-058, FR-074, NFR-015, D55, D56, D71, G55
- [ ] T326 Aceite B2: A1 (contagem por projeto e testes migrados de T314), A2, A3 (suíte E2E inteira com o preparo novo: L3/L4 + `senha-provisoria` + `tema`; o `acesso.spec.ts` "sem permissão" verde pela G49), A4 (`api`, `operations`, `migrations`, `postgres`), A5 (resultados de T295/T296 e `verificar-restauracao.sh`), A6 (**2.4.0**), A7; orçamento com o JS inicial e confirmação de que TanStack Form, Zod e Base UI não estão no chunk inicial; desvio de G56, se houver; SC-018 (tempo do E2E) registrado

**Checkpoint (B2)**: contrato 2.4.0 servido e promovido; perfis, senha provisória, própria conta e tema funcionando de ponta a ponta; migration validada em banco novo e na atualização da v2; CLI, script de preparo e guia atualizados.

**Registro do checkpoint B2** (*a preencher*: data, branch e commit base; sem segredos, domínio nem IP)

| Item | Resultado |
|---|---|
| Ordem (TDD) | |
| Backend (A1) | |
| Testes migrados (G53) | |
| Frontend (A2) | |
| E2E (A3) | |
| Imagens (A4) | |
| Migration e restauração (A5) | |
| Contrato e tipos (A6) | |
| Orçamento (JS inicial; chunks de `settings`) | |
| SC-018 (tempo) | |
| Decisões de implementação | |
| Varredura (A7) | |
| CIs | pendente do PR da L5 para `main` |
| Não executado e por quê | |
| Passa adiante | |

---

## Phase 39: B3 — contas na API (promove o contrato 2.5.0)

**Goal**: listagem com busca, filtros, ordenação e paginação no banco (D70); detalhe com `availableActions`; criação, correção e os sete comandos; regras de escalada, própria conta, suporte e último administrador com trava; limite de taxa das mutações; log sem PII; `contas.http`; isolamento A×B; carga com 5.000 contas. Branch `feat/l5-b3-contas-api` a partir de `feat/l5-administracao`. Depende da Phase 38.

**Independent Test**: cada rota de contas com sucesso afirmando o conteúdo e cada status declarado com o `code`; duas ações simultâneas sobre os dois últimos administradores deixam ao menos um ativo; 5.000 contas com p95 ≤ 1 s (quickstart §2.3–§2.7).

### Tests (escrever primeiro; devem falhar antes da implementação)

- [ ] T327 [P] [US8] Testes de unidade em `backend/tests/Platform.UnitTests/Access/TestesRegrasAcoesConta.cs` para o serviço de regras: ordem que decide o código quando várias se aplicam (conta existe 404 → própria conta 422 → suporte protegida 422 → escalada 422 → perfil desconhecido 422 → desativada 409 → situação já aplicada 409 → primeiro acesso concluído 409 → último administrador 409 → e-mail em uso 409); escalada pela comparação de conjuntos sobre o perfil-alvo e o perfil atual da conta-alvo (inclusive perfil futuro de teste); `availableActions` para cada combinação (sem `foundation.accounts.manage` → nenhuma; própria conta → nenhuma; suporte → só `block`/`unblock`/`deactivate`; desativada → só `reactivate`; `correct` só com `PrimeiroAcessoConcluido = false`; `unblock` só com algum bloqueio; `changeProfile` só com perfis atribuíveis) — Cobre: FR-039, FR-044, FR-046, FR-049, FR-053, D57, D58
- [ ] T328 [P] [US8] Testes de unidade em `backend/tests/Platform.UnitTests/Access/TestesEstadoConta.cs`: situação "`deactivated` se `DesativadaEm`; senão `blocked` se `BloqueadaEm` ou `LockoutEnd > agora`; senão `active`"; `temporaryBlockUntil` = `LockoutEnd` vigente; `administrativeBlock` coexistindo com desativada; último acesso "`recorded` com `UltimoAcessoEm`; `never` se nulo e `PrimeiroAcessoConcluido = false`; `unknown` se nulo e `PrimeiroAcessoConcluido = true`"; filtros `over30`/`over90` = "`UltimoAcessoEm < agora - 30/90 dias`" com `unknown` fora dos dois — Cobre: FR-043, FR-046, data-model §2
- [ ] T329 [P] [US8] Testes de unidade em `backend/tests/Platform.UnitTests/Access/TestesValidadoresContas.cs`: criação (nome 1 a 120; e-mail até 254, formato válido, aparado; código de perfil no formato; senha na política de FR-042), correção (nome e/ou e-mail, ao menos um), motivo obrigatório e só os quatro valores do contrato, troca de perfil, senha provisória de reativar e redefinir; parâmetros da lista (`search`, `status`, `profile`, `lastAccess`, `sort`, `page ≥ 1`, `pageSize` nos limites do contrato alvo) com 400 por campo — Cobre: FR-040, FR-042, FR-043, FR-044
- [ ] T330 [P] [US8] Testes HTTP em `backend/tests/Platform.IntegrationTests/Accounts/TestesListagemContas.cs`: busca por parte do nome ou do e-mail (sem distinção de maiúsculas; `%`, `_` e `\` escapados), filtros de situação, perfil e último acesso (`never`, `over30`, `over90`), ordem por nome e por último acesso com desempate por `IdUsuario`, paginação (20 por padrão), página além da última → lista vazia com total; cada item com nome, e-mail, perfil, situação (com término do bloqueio temporário), marca de suporte, senha provisória pendente/vencida, criada em e último acesso (`unknown` nas contas anteriores à L5); detalhe com motivo, prazo da provisória, primeiro acesso, última alteração e `availableActions`; `GET /accounts/{id}` inexistente → 404 `CONTA_NAO_ENCONTRADA` — Cobre: FR-043, FR-044, FR-057, US8 cenários 4 e 23, D70
- [ ] T331 [P] [US8] Testes HTTP em `backend/tests/Platform.IntegrationTests/Accounts/TestesAcoesConta.cs`, cada ação com sucesso afirmando o `AccountDetail` devolvido e **exatamente um** registro com o tipo, `PapelExecutor = Usuario`, `IdUsuarioAutor`, `IdUsuarioAlvo` e as colunas do tipo: criação (201; e-mail duplicado em qualquer caixa, inclusive desativada → 409 `CONTA_EMAIL_JA_CADASTRADO` no campo; duas criações simultâneas com barreira → uma 201 e uma 409, nunca 500; senha fora da política → 400 sem ecoar); correção antes do primeiro acesso (pessoa entra com o e-mail novo; `NormalizedEmail`, `UserName` e `SecurityStamp` atualizados; e-mail de outra conta → 409) e depois (409 `CONTA_PRIMEIRO_ACESSO_CONCLUIDO`); trocar perfil, bloquear (motivo obrigatório), desativar (motivo obrigatório), redefinir senha e encerrar sessões encerram as sessões da conta-alvo na mesma operação; desbloquear e reativar não restauram sessões; reativar exige senha provisória nova, a anterior não entra, bloqueio administrativo mantido; desbloquear não reativa; redefinir depois do primeiro acesso não reabre a correção; ação repetida → 409 `CONTA_SITUACAO_JA_APLICADA` sem registro; ação sobre desativada (exceto reativar) → 409 `CONTA_DESATIVADA`; concorrência na gravação → 409 `CONTA_ALTERACAO_CONCORRENTE`; própria conta → 422 `CONTA_PROPRIA_ACAO_VEDADA`; suporte (redefinir, corrigir, trocar perfil, encerrar sessões, reativar) → 422 `CONTA_SUPORTE_PROTEGIDA`; escalada → 422 `CONTA_ESCALADA_VEDADA`; perfil fora do catálogo → 422 `CONTA_PERFIL_DESCONHECIDO`; falha ao gravar o registro → rollback e 503; nenhuma rota de exclusão definitiva — Cobre: FR-040, FR-041, FR-042, FR-044, FR-045, FR-046, FR-047, FR-049, FR-051, FR-053, SC-011, US8 cenários 1, 2, 5, 6, 8, 18, 21, 22
- [ ] T332 [P] [US8] Testes HTTP em `backend/tests/Platform.IntegrationTests/Accounts/TestesSegurancaContas.cs`: para as 11 operações de `/api/v1/accounts` e o `GET /api/v1/profiles`, conta sem `foundation.accounts.read` → 403 `TENANT_ACCESS_DENIED` **idêntico** com id existente e inexistente, sem nenhum dado de conta (nenhuma leitura antes do passo 7 de D61); só com `read` → mutações 403; mutação sem CSRF → 400 `CSRF_INVALID` sem efeito nem registro; instalação inativa → 409 `TENANT_UNAVAILABLE`; recusa não gera registro e não renova a sessão; 11ª mutação no minuto (somando as rotas de contas) → 429 `RATE_LIMITED` com `Retry-After`; captura de log de todas as rotas sem e-mail, nome, senha, IP, cookie ou id de sessão (valores sintéticos procurados) e com rota, código, `IdOperacao` e `traceId`; histórico sem senha, hash, ticket, cookie ou dado de sessão — Cobre: FR-051, FR-052, FR-056, NFR-017, SC-011, SC-013, US8 cenários 9, 10, 12, D61
- [ ] T333 [P] [US8] Testes em `backend/tests/Platform.IntegrationTests/Accounts/TestesUltimoAdministrador.cs`: rebaixar, bloquear ou desativar o último administrador ativo → 409 `CONTA_ULTIMO_ADMINISTRADOR` e nada muda; dois administradores rebaixando/desativando um ao outro ao mesmo tempo (barreira, repetido várias vezes) → no máximo uma ação sucede e ao menos um administrador ativo no fim; interface × CLI simultâneas sobre os dois últimos → idem; bloqueio temporário por tentativas não tira a condição de administrador ativo — Cobre: FR-048, SC-012, US8 cenário 7, D58
- [ ] T334 [P] [US8] Testes em `backend/tests/Platform.IntegrationTests/Accounts/TestesIsolamentoContas.cs` com A e B reais: o mesmo e-mail criado nas duas com sucesso e cada conta só entra na própria empresa; `GET /accounts/{id}` de A com id de B → 404; listas, perfis e preferências de tema de uma empresa não aparecem nem são alteráveis pela outra — Cobre: NFR-018, FR-041, US8 cenário 3
- [ ] T335 [P] [US8] Teste de carga em `backend/tests/Platform.IntegrationTests/Load/TestesCargaListaContas.cs` (reutiliza `SuporteCargaSintetica.cs`): 5.000 contas sintéticas, 100 medições da primeira página e de buscas variadas pela API, p95 ≤ 1 s na stack de teste (PostgreSQL do Testcontainers), que é o ambiente de validação desta meta; não se criam contas sintéticas na homologação; resultado (p50, p95) registrado no checkpoint; se falhar, a decisão de índice (`pg_trgm`) volta ao mantenedor (D70) — Cobre: NFR-014, D70
- [ ] T336 [P] Testes de contrato: `VersaoContratoVigente = "2.5.0"` em `backend/tests/Platform.ContractTests/Health/TestesContratoHealthEOpenApi.cs` (vermelho até T342) — Cobre: FR-055, D60

### Implementation

- [ ] T337 [US8] Derivações de estado em `backend/src/Platform.Domain/Access/EstadoConta.cs` (situação, bloqueio temporário, último acesso e filtros de tempo, sempre com o instante recebido do `TimeProvider`) (T328 verde) — Cobre: FR-043, FR-046
- [ ] T338 [US8] Em `backend/src/Platform.Application/Access/Accounts/`: serviço de regras `RegrasAcoesConta.cs` (ordem de operations §4 e `availableActions`, para a interface não manter regra própria); casos de uso de listar, consultar, criar, corrigir e um por comando (`trocar perfil`, `bloquear`, `desbloquear`, `desativar`, `reativar`, `redefinir senha`, `encerrar sessões`), com nomes `CasoUso<Acao>` distintos dos da CLI em `Access/Operations`; `Requisicao*` e validadores; portas em `backend/src/Platform.Application/Access/Ports/` (T327, T329 verdes) — Cobre: FR-039–FR-049, FR-053, D57, D58
- [ ] T339 [US8] Adaptador `backend/src/Platform.Infrastructure/Access/Accounts/RepositorioContas.cs`: consulta única da lista (filtros, `ILIKE` com escape em `NomeExibicao` e `NormalizedEmail`, contagem na mesma transação, `ORDER BY` + `IdUsuario`, `OFFSET/LIMIT`); mutações com revogação das sessões vigentes (versão conferida) e troca do `SecurityStamp` quando a ação encerra sessões, registro no histórico na mesma transação, `TravaUltimoAdministrador` só nas ações que podem reduzir administradores; violação do índice único de `NormalizedEmail` → `CONTA_EMAIL_JA_CADASTRADO`; `DbUpdateConcurrencyException` → `CONTA_ALTERACAO_CONCORRENTE`; falha do registro → rollback e 503 (T330, T331, T333 verdes) — Cobre: FR-041, FR-043, FR-047, FR-048, FR-051, D58, D62, D70
- [ ] T340 [US8] Endpoints em `backend/src/App.Api/Accounts/EndpointsContas.cs` (`listAccounts`, `getAccount`, `createAccount`, `correctAccount`, `changeAccountProfile`, `blockAccount`, `unblockAccount`, `deactivateAccount`, `reactivateAccount`, `resetAccountPassword`, `endAccountSessions`) e modelos `AccountPage`/`AccountDetail` em `backend/src/App.Api/Accounts/ModelosRespostaContas.cs`; filtros na ordem de D61, `PoliticaMutacoesContas` (10/min por conta somando as rotas de contas) nas mutações, `no-store`, CSRF; log de sucesso e recusa só com rota, código, `IdOperacao` e `traceId` (T332, T334 verdes) — Cobre: FR-040–FR-053, FR-056, NFR-017, NFR-018, D60, D61
- [ ] T341 [P] [US8] `backend/src/App.Api/Accounts/contas.http` com uma requisição por operação de contas e perfis, variáveis `{{base}}`, `{{tenantId}}`, `{{csrf}}`, e-mails `@exemplo.test` e senha como variável sem valor; sem cookie, token ou domínio real — Cobre: FR-055
- [ ] T342 [US8] Promover o contrato **2.5.0**: operações de contas e esquemas do alvo para `specs/001-fullstack-foundation/contracts/openapi.json` (`info.version = 2.5.0`); `npm run tipos:gerar` e apelidos em `frontend/src/api/tipos.ts`; o alvo ajustado no mesmo PR se a implementação mudou algo (D60) (T336 verde; `tipos:verificar` verde) — Cobre: FR-055, D52, D60
- [ ] T343 Aceite B3: A1 (com o resultado da carga T335), A2 (só tipos mudaram: `tipos`, `tipos:verificar`, `lint`, `testar`, `build`, `orcamento`), A4 (`api` e `operations`), A6 (**2.5.0**), A7; A3 não exigido (sem mudança de interface; registrar), A5 não se aplica (sem migration)

**Checkpoint (B3)**: contrato 2.5.0 servido e promovido; contas administráveis pela API com todas as regras, auditoria, limite e isolamento comprovados; NFR-014 medido.

**Registro do checkpoint B3** (*a preencher*: data, branch e commit base; sem segredos, domínio nem IP)

| Item | Resultado |
|---|---|
| Ordem (TDD) | |
| Backend (A1) | |
| Carga NFR-014 (p50, p95) | |
| Frontend (A2) | |
| Imagens (A4) | |
| Contrato e tipos (A6) | |
| Decisões de implementação | |
| Varredura (A7) | |
| CIs | pendente do PR da L5 para `main` |
| Não executado e por quê | |
| Passa adiante | |

---

## Phase 40: B4 — telas de contas (lista, criação, detalhe), responsivo e falhas simuladas

**Goal**: consultas pelo guia (D53), filtros no endereço (D54), lista em tabela/cartões, criação com TanStack Form + Zod, detalhe com `MenuAcoes` e confirmações, avisos por Toast, erros por código; E2E de contas, falhas simuladas, responsivo e axe nos dois temas; critério (c) da Base UI confirmado. Branch `feat/l5-b4-telas-contas` a partir de `feat/l5-administracao`. Depende da Phase 39.

**Independent Test**: com um administrador, criar uma conta pela interface e a pessoa entrar em outra janela, trocar a senha e chegar a "Meu acesso"; executar todas as ações conferindo o efeito na conta-alvo; "Contas" e detalhe em 320 px e 1280 px sem rolagem horizontal e com cada ação anunciada uma vez (spec US8 e US10, Independent Test; ui.md §7).

### Tests (escrever primeiro; devem falhar antes da implementação)

- [ ] T344 [P] [US8] Testes em `frontend/src/api/consultasContas.test.ts`: `chavesContas.todas` = `['foundation', 'accounts']`, `listas()`, `lista(filtros)`, `detalhes()`, `detalhe(id)` e `chavesPerfis.todos` = `['foundation', 'profiles']`; mesma visão gera a mesma chave (filtros normalizados, sem `undefined`); `opcoesListaContas` com `placeholderData: keepPreviousData`; mutação de sucesso faz `setQueryData` do `detalhe(id)` e invalida **só** `listas()`; 409 invalida o `detalhe(id)`; `retry: false` — Cobre: FR-072, D53
- [ ] T345 [P] [US8] Testes puros em `frontend/src/api/seletoresContas.test.ts` (rótulos de situação com "até 14:35" no bloqueio temporário, selos "Suporte", "Senha provisória pendente"/"vencida", último acesso "15/12/2026"/"Nunca entrou"/"Sem registro") e `frontend/src/screens/accounts/filtrosContas.test.ts` (normalização de `?busca=&situacao=&perfil=&acesso=&ordem=&pagina=`: valor inválido vira o padrão, página inválida vira 1, mudar filtro volta à página 1, serialização estável) — Cobre: FR-043, FR-072, FR-073, D53, D54
- [ ] T346 [P] [US8] [US10] Testes em `frontend/src/screens/accounts/TelaListaContas.test.tsx` (`simulacaoFetch` e `matchMedia` simulado): filtros e página no endereço (voltar e recarregar mantêm); página anterior esmaecida com `aria-busy` enquanto a nova carrega; vazio "Nenhuma conta encontrada" + "Limpar filtros" e "Esta página não existe" + "Ir para a primeira página"; "Nova conta" e menu de ações só com `foundation.accounts.manage`; 403 ou sem `read` → "Sem permissão"; 503 → mensagem com referência e "Tentar de novo" manual; ≥ `lg` tabela com `<caption>` oculta e `<th scope>`, < `lg` cartões (`<ul>`/`<li>`/`<article>`), só uma variante montada; mudar a largura preserva busca digitada, filtros e página — Cobre: FR-043, FR-054, FR-066, FR-067, FR-068, FR-072, FR-073, D53, D54, D68
- [ ] T347 [P] [US8] Testes em `frontend/src/screens/accounts/TelaCriarConta.test.tsx`: nome, e-mail, perfil (`<select>` só com perfis `assignable`), senha e confirmação; regras e aviso de 7 dias visíveis; Zod igual ao servidor; 400 por campo; 409 `CONTA_EMAIL_JA_CADASTRADO` no campo e-mail com o texto de ui.md §3.4; foco no primeiro campo com erro; campos de senha limpos depois da falha; sucesso → aviso "Conta criada" e navegação ao detalhe — Cobre: FR-040, FR-041, FR-042, FR-074, ui.md §3.2
- [ ] T348 [P] [US8] Testes em `frontend/src/screens/accounts/TelaDetalheConta.test.tsx`: ações só conforme `availableActions`; própria conta sem ações e com "Para alterar a sua conta, use Minha conta"; suporte só com bloquear, desbloquear e desativar; cada ação com a interação e o texto de confirmação de ui.md §3.3 (toda troca de perfil pede confirmação, sem comparar permissões no navegador; motivo obrigatório no bloquear e desativar; reativar e redefinir com senha provisória nova e confirmação; corrigir dados inline); erros de ui.md §3.4 (409 com mensagem e detalhe recarregado, 422 por regra, 404 "Conta não encontrada" com link, 403 aviso sem diálogo, 429 com prazo de `Retry-After` sem reenvio, 503 com "Tentar de novo"); sucesso com aviso `role="status"` e detalhe atualizado pela resposta — Cobre: FR-044, FR-046, FR-047, FR-049, FR-053, ui.md §3.3–§3.4
- [ ] T349 [P] [US8] Estender `frontend/src/app/shell/LayoutPrincipal.test.tsx`: item "Contas" depois de "Meu acesso" só com `foundation.accounts.read` em `permissions`, nas três faixas da 001 — Cobre: FR-054, ui.md §2
- [ ] T350 [P] [US8] E2E `frontend/e2e/contas.spec.ts` (escuta de CSP, axe nas telas de contas nos dois esquemas): (1) criação ponta a ponta com tempo total registrado (SC-010, ≤ 3 min) e a pessoa trocando a provisória em contexto anônimo (SC-018); conta na lista com senha definitiva e último acesso de hoje; (2) bloquear com motivo, desbloquear, trocar perfil, redefinir senha, encerrar sessões, desativar e reativar, com a aba da conta-alvo indo à nova entrada (ou recusa) na próxima operação; (3) conta `usuario` não vê "Contas" e `/contas` direto mostra "Sem permissão"; (4) própria conta sem ações e suporte só com as três; (5) filtros no endereço, voltar, recarregar e página inválida; (6) com `falhasApi.ts`: lista com 503 e "Tentar de novo", ação com 429 e prazo, ação com 409 e detalhe recarregado — Cobre: FR-040–FR-054, FR-076, SC-010, SC-013, SC-018, ui.md §7 cenários 1–6
- [ ] T351 [P] [US10] E2E `frontend/e2e/responsivo.spec.ts`: "Meu acesso", "Contas", detalhe, criação, "Minha conta" e troca de senha em 320 px e 1280 px — `scrollWidth <= clientWidth`; mesma lista de nomes acessíveis nas duas larguras; ações e cabeçalhos principais encontrados uma única vez por `getByRole`; em `/contas`, mudar de 1280 para 320 px e voltar preserva filtro, busca digitada e página (tabela ↔ cartões); viewport de 640 px com `deviceScaleFactor: 2` com todas as ações alcançáveis; axe nos dois esquemas; critério (c) da Base UI: `MenuAcoes` com setas, Home/End e Esc devolvendo o foco ao botão, avisos `role="status"`/`role="alert"` — Cobre: FR-065, FR-066, FR-067, FR-075, NFR-016, SC-014, SC-015, D56, D68

### Implementation

- [ ] T352 [US8] `frontend/src/api/consultasContas.ts` (fábrica `chavesContas`, `opcoesListaContas`, `opcoesConta`, mutações por ação), `frontend/src/api/consultasPerfis.ts` (`chavesPerfis`, `opcoesPerfis`), `frontend/src/api/seletoresContas.ts` e as funções das operações de contas e perfis no `frontend/src/api/ClienteApi.ts` (tipos de `tipos.ts`) (T344, T345 verdes) — Cobre: FR-072, D53
- [ ] T353 [US8] `frontend/src/components/ui/MenuAcoes.tsx` sobre `@base-ui/react/menu` (só visual, recebe itens e callbacks; rótulo "Ações da conta de <nome>" vindo da tela) (G55) — Cobre: FR-075, D56, G55
- [ ] T354 [US8] [US10] Telas em `frontend/src/screens/accounts/`: `TelaListaContas.tsx` (casca fina: dados, estados, orquestração), `BarraFiltrosContas.tsx`, `ListaContasTabela.tsx`, `ListaContasCartoes.tsx` (variante por `useFaixaLargura`, corte `lg`), `filtrosContas.ts`, `TelaCriarConta.tsx` (TanStack Form + Zod), `TelaDetalheConta.tsx`, `AcoesConta.tsx` (diálogos de confirmação do kit, motivo por `<select>` nativo) e `mensagensErroConta.ts` (código → mensagem e campo); rotas `/contas`, `/contas/nova` e `/contas/:id` por `React.lazy` em `frontend/src/app/Roteador.tsx`; item "Contas" em `frontend/src/app/shell/NavegacaoPrincipal.tsx`; provedor de `Avisos` dentro do chunk de contas; apresentação sem chamada de API; a tela não decide regra: ações e perfis oferecidos vêm de `availableActions` e `assignable` (Constituição I) (T346–T349 verdes) — Cobre: FR-040–FR-049, FR-054, FR-066, FR-067, FR-068, D53–D56, D68, D71
- [ ] T355 Critério (c) da Base UI (D56): com T350 e T351 verdes (axe e teclado no `MenuAcoes` e nos avisos), registrar o resultado na seção da revisão L5 da `docs/adr/0006-stack-de-crescimento-do-frontend.md` §3; se falhar, trocar o componente por nativo ou kit próprio antes do aceite e registrar a troca — Cobre: FR-075, D56
- [ ] T356 Aceite B4: A1 (backend inalterado: `build` e `format`; testes só se algo do backend mudou), A2 (com o orçamento: JS inicial dentro do limite e chunks de contas separados), A3 (suíte E2E inteira, inclusive `contas`, `responsivo`, `senha-provisoria`, `tema` e os da L3/L4), A4 (`api`, que embute a interface), A6 (2.5.0 inalterado), A7; SC-010, SC-014 e SC-015 registrados

**Checkpoint (B4)**: US8 de ponta a ponta pela interface; US10 aplicada às telas de contas; falhas simuladas cobertas; Base UI aprovada (ou substituída) no critério (c).

**Registro do checkpoint B4** (*a preencher*: data, branch e commit base; sem segredos, domínio nem IP)

| Item | Resultado |
|---|---|
| Ordem (TDD) | |
| Backend (A1) | |
| Frontend (A2) | |
| Orçamento (JS inicial; chunks de contas) | |
| E2E (A3) | |
| SC-010 / SC-014 / SC-015 | |
| Base UI, critério (c) | |
| Imagem `api` (A4) | |
| Decisões de implementação | |
| Varredura (A7) | |
| CIs | pendente do PR da L5 para `main` |
| Não executado e por quê | |
| Passa adiante | |

---

## Phase 41: B5 — aceite da etapa L5

**Purpose**: regressão SC-020, quickstart completo, orçamento, ensaio de atualização numa cópia da v2, `verificar-restauracao.sh`, documentação do repositório e PR `feat/l5-administracao` → `main`. Branch `feat/l5-b5-aceite` a partir de `feat/l5-administracao`. Depende da Phase 40.

**Independent Test**: [quickstart.md](quickstart.md) §1–§8 com todos os resultados esperados; CIs verdes no PR para `main`.

- [ ] T357 Regressão SC-020: suíte E2E inteira com o preparo novo (cenários da L3 e da L4 com perfil `administrador`, troca da provisória e conta "sem" pela G49) e, pelos testes de integração e de contrato, os roteiros de quickstart da 001 §6, §7.1, §10–§12 e §14; registrar SC-001–SC-009 um a um com a evidência — Cobre: SC-020
- [ ] T358 Quickstart da 002 completo (§1–§7), executado pelo mantenedor: §2.1 preparação de empresa com `acesso revisar` (duas contas `administrador`, ambas `pendente`, uma com `contaSuporte`); §2.2 cronometrado (SC-010 ≤ 3 min; SC-018 ≤ 1 min); §2.3 ações com um registro por ação no histórico (consulta de `publicacao.md`); SC-019: busca no repositório (`git grep` por e-mails e senhas fora de `@exemplo.test` e placeholders), nas imagens (`docker run --rm --entrypoint sh` listando arquivos de configuração e semente) e nas migrations (nenhum `INSERT` em `access.usuarios`) — Cobre: SC-010, SC-011, SC-018, SC-019, FR-050
- [ ] T359 Orçamento final (SC-016): `npm run build && npm run orcamento` com o JS inicial em bytes e a diferença desde a `main` de 2026-12-17 (98.377 B); manifesto do `dist` sem TanStack Form, Zod ou Base UI no chunk inicial — Cobre: SC-016, NFR-015
- [ ] T360 Ensaio de atualização numa cópia local da v2 (`sha-ac449938286a`) com dados sintéticos, seguindo `docs/operacao/publicacao.md` "Atualização para a L5": `acesso revisar` antes (contas e concessões guardadas fora do repositório), cópia, migration pela imagem de `infra/docker/Dockerfile.migrations` da L5, `acesso revisar` depois (todas `usuario`, contagem igual, concessões ausentes), `conta trocar-perfil --perfil administrador`, conta de suporte criada, entrada do administrador pela interface; `infra/scripts/verificar-restauracao.sh` verde sobre a cópia; trechos do guia corrigidos com os achados — Cobre: FR-059, FR-060, D63, D64
- [ ] T361 Documentação: `README.md` (pastas `ui`, `accounts`, `settings` e `Accounts`; comandos `tipos:gerar`/`tipos:verificar`; perfis e administração de contas pela interface; CLI alterada e comandos substituídos; senha provisória; tema; ADR 0009 e revisões L5 das ADRs 0002 e 0006 na tabela de referências; status da L5); `.github/copilot-instructions.md` (tipos gerados por script e `tipos:verificar` em lugar de "tipos à mão"; regras de Zod e Base UI; kit `src/components/ui` como base compartilhada; perfis no lugar de concessões; comandos canônicos com `tipos:verificar`); `.github/instructions/react-typescript-review.instructions.md`, `tests-frontend-review.instructions.md` e `csharp-review.instructions.md` só onde a L5 mudou uma regra (ADR 0009, `falhasApi.ts`, lista permitida da senha provisória); status em [plan.md](plan.md); `specs/001-fullstack-foundation/architecture.md` com perfis, contas pela interface e base compartilhada — Cobre: FR-068, FR-069, FR-071, SC-017, Constituição IX
- [ ] T362 Fechamento: conferir a [matriz de cobertura](#cobertura-de-requisitos) contra os registros das Phases 36–41; aceite completo (A1–A7) sobre `feat/l5-administracao`; com autorização do mantenedor, PR `feat/l5-administracao` → `main` (link de compare e descrição, sem `gh`), Backend CI e Frontend CI verdes; depois do merge, `publicacao-imagens.yml` verde e a tag das imagens (**v3**) registrada; a atualização de A e B na homologação fica fora deste aceite (plan) — Cobre: SC-010–SC-020

**Checkpoint (B5)**: L5 aceita na `main`; SC-010–SC-020 com evidência; imagens v3 publicadas.

**Registro do checkpoint B5** (*a preencher*: data, branch e commit base; sem segredos, domínio nem IP)

| Item | Resultado |
|---|---|
| Regressão SC-020 (SC-001–SC-009) | |
| Quickstart da 002 | |
| SC-010 / SC-018 (tempos) | |
| SC-019 (busca) | |
| SC-016 (orçamento) | |
| Ensaio de atualização (cópia da v2) | |
| `verificar-restauracao.sh` | |
| Documentação | |
| Aceite A1–A7 | |
| CIs do PR para `main` | |
| Imagens (tag v3) | |
| Não executado e por quê | |
| Passa adiante | |

---

## Dependencies & Execution Order (L5)

- **Phase 36 (T0)**: depende da spec e do plano em `feat/l5-administracao` (`4e57988`). T269–T273 (T270–T272 em paralelo) → T274 (gate) **bloqueia** a Phase 37.
- **Phase 37 (B1)**: T275–T279 → T280 → T281; T282 → T283 → T284 → T285; T286 depois de T285 (o lint das telas migradas); T287 a qualquer momento; T288 por último.
- **Phase 38 (B2)**: testes T289–T307 primeiro. Backend: T308 → T309 → T310 → T311 → T312 (T311 e T312 no mesmo commit: o modelo e a migration andam juntos) → T313 → T314 → T315 → T316 → T317 → T318 → T319 → T320 (mesmo conjunto das rotas) → T321 → T322. Frontend: T323 depois de T320 (tipos 2.4.0) → T324 → T325. T326 por último. Entre T311 e T312 o IntegrationTests fica vermelho por `PendingModelChangesWarning` (esperado, precedente da Phase 33).
- **Phase 39 (B3)**: T327–T336 → T337 → T338 → T339 → T340 → T342 (mesmo conjunto das rotas); T341 em paralelo a T340; T343 por último.
- **Phase 40 (B4)**: T344–T351 → T352 → T353 → T354 → T355 → T356.
- **Phase 41 (B5)**: T357 → T358 → T359 → T360 → T361 → T362.

### Parallel Opportunities (L5)

- Phase 36: T270, T271 e T272.
- Phase 37: T275–T279 (arquivos distintos).
- Phase 38: os testes de backend T289–T301 e os de frontend T302–T307 entre si; no frontend, T323–T325 podem começar depois de T320 enquanto T321–T322 seguem no backend.
- Phase 39: T327–T336; T341 junto de T340.
- Phase 40: T344–T351.

### Parallel Example: Phase 38 (testes)

```text
T289 TestesCodigosPerfil/TestesRegrasSenhaProvisoria   T295 TestesMigracaoPerfisAdministracaoContas
T290 TestesCatalogoPerfisEfetivo                        T297 TestesSenhaProvisoria
T294 TestesListaPermitidaSenhaProvisoria                T303 ProvedorSessao.test.tsx
T304 telas de settings                                  T307 senha-provisoria.spec.ts / tema.spec.ts
```

## Implementation Strategy (L5)

1. **T0** (T269–T274): decisões e dependências; nada de código.
2. **B1** (T275–T288): padrões e verificações antes das telas novas; nenhuma mudança visível.
3. **MVP L5 — B2 + B3** (T289–T343): perfis, senha provisória, própria conta e tema (US9 entregue) e a API de contas completa; já permite administrar contas pela API e prova as regras de segurança (SC-011–SC-013, SC-018, SC-019).
4. **B4** (T344–T356): US8 pela interface e US10 nas telas de contas (SC-010, SC-014, SC-015).
5. **B5** (T357–T362): regressão, ensaio de atualização, documentação e PR para `main`.

## Cobertura de requisitos

Cada requisito com as tarefas que o testam (T) e o implementam (I).

| Requisito | Tarefas |
|---|---|
| FR-035 | T: T289, T290 · I: T308, T310 · doc: plan (D57) |
| FR-036 | T: T289, T290, T291, T299 · I: T308, T310 |
| FR-037 | T: T289 · I: T308 |
| FR-038 | T: T290, T299 · I: T310, T314, T315 · doc: T269 |
| FR-039 | T: T290, T299, T327 · I: T338 |
| FR-040 | T: T329, T331, T347, T350 · I: T338, T340, T354 |
| FR-041 | T: T331, T334, T347 · I: T339 |
| FR-042 | T: T292, T304, T329, T331, T347 · I: T318, T325, T338, T354 |
| FR-043 | T: T297, T328, T329, T330, T345, T346 · I: T311, T316, T337, T339, T354 |
| FR-044 | T: T327, T329, T330, T331, T348 · I: T338, T354 |
| FR-045 | T: T331 · I: T340 (sem rota de exclusão) |
| FR-046 | T: T327, T328, T331, T348 · I: T337, T338 |
| FR-047 | T: T331, T348, T350 · I: T339 |
| FR-048 | T: T290, T300, T333 · I: T321, T339 |
| FR-049 | T: T327, T331, T348 · I: T338, T354 |
| FR-050 | T: T300, T358 · I: T321, T322 |
| FR-051 | T: T296, T298, T331, T332 · I: T311, T318, T339 |
| FR-052 | T: T332 · I: T315, T340 |
| FR-053 | T: T301, T327, T331, T348 · I: T309, T338 |
| FR-054 | T: T291, T346, T349, T350 · I: T310, T354 · doc: T272 (G47) |
| FR-055 | T: T301, T336 · I: T320, T341, T342 |
| FR-056 | T: T298, T332 · I: T319, T340 · doc: T269, T272 |
| FR-057 | T: T289, T294, T297, T303, T304, T306, T307 · I: T308, T316, T317, T323, T325 |
| FR-058 | T: T292, T298, T299, T304, T307 · I: T318, T319, T325 |
| FR-059 | T: T295 · I: T312, T313, T322 · ensaio: T360 |
| FR-060 | T: T293, T300 · I: T321, T322 · ensaio: T360 |
| FR-061 | T: T299, T305, T307 · I: T319, T324 |
| FR-062 | T: T305, T307 · I: T324 |
| FR-063 | T: T292, T299, T303, T305 · I: T318, T319, T323, T324 |
| FR-064 | T: T303, T307 · I: T323 |
| FR-065 | T: T307, T351 · I: T282, T324 |
| FR-066 | T: T278, T346, T351 · I: T284, T285, T354 |
| FR-067 | T: T278, T346, T351 · I: T283, T354 |
| FR-068 | T: T278, T346 · I: T284, T285, T287, T354 · doc: T361 |
| FR-069 | doc: T271, T361 |
| FR-070 | T: T276, T277, T279 · I: T286 |
| FR-071 | T: T275 · I: T280, T281 · doc: T270 |
| FR-072 | T: T344, T345, T346 · I: T352 · doc: T270 |
| FR-073 | T: T345, T346 · I: T354 · doc: T270 |
| FR-074 | T: T279, T304, T347 · I: T286, T325, T354 · doc: T270 |
| FR-075 | T: T279, T351 · I: T286, T353, T355 · doc: T270 |
| FR-076 | T: T307, T350 · I: T302 |
| NFR-014 | T335 |
| NFR-015 | T273, T325, T356, T359 |
| NFR-016 | T307, T351 |
| NFR-017 | T298, T332 · I: T340 |
| NFR-018 | T334 · I: T340 |
| SC-010 | T350, T358 |
| SC-011 | T298, T331, T332, T358 |
| SC-012 | T333 |
| SC-013 | T332, T350 |
| SC-014 | T307, T351 |
| SC-015 | T351 |
| SC-016 | T359 |
| SC-017 | T271, T276, T277, T279, T288 |
| SC-018 | T294, T297, T307, T350, T358 |
| SC-019 | T295, T300, T322, T358 |
| SC-020 | T322 (preparo), T326, T356, T357 |

### Fora destas tasks (e por quê)

| Item | Motivo |
|---|---|
| Atualização das homologações A e B para a L5 | Fora do aceite da etapa (plan): segue o guia revisado depois do merge na `main`, como na L4 |
| Lista de ids reservados no frontend | G47: nasce com o primeiro módulo de frontend, com teste de igualdade com a do backend |
| Perfis personalizados por empresa (tabela `access.perfis`, `FkIdPerfilPersonalizado`) | Fora de escopo da spec; o caminho fica preservado por FR-035 (D57) e é garantido pela comparação de conjuntos testada em T290 e T327 |
| Consulta do histórico pela interface, exclusão definitiva, recuperação por e-mail, convite, SSO/MFA | Fora de escopo da spec |
| Zustand | Nenhum estado compartilhado entre telas na L5 (D54) |
| Repetição do SC-007 por operador sem assistência | Pendência da L4, anterior à produção de um produto derivado; não muda com a L5 |

## Notes (L5)

- IDs L5: T269–T362; fases 36–41; lacunas G47–G56. Nunca reutilizar.
- A migration inicial e a do agendador não mudam; toda mudança de esquema da L5 está em `PerfisAdministracaoContas`.
- Contrato: o alvo (`openapi-alvo.json`) não é servido; cada bloco promove as próprias operações com `VersaoContratoVigente` e `tipos:gerar` no mesmo conjunto da rota (2.4.0 na Phase 38, 2.5.0 na Phase 39).
- Frontend: HTTP simulado só por `simulacaoFetch` nos testes de componente; `falhasApi.ts` só nos E2E; nada no armazenamento do navegador; sem prop `style`; `retry: false`.
- Evidências sem segredo, domínio, IP ou e-mail real; valores da homologação só no registro privado.
