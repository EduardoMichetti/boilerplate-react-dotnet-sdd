# Implementation Plan: L2.1 (sessão por inatividade + teto absoluto) e L3 (interface web de acesso e extensão modular)

**Branch Git**: `main` | **Date**: 2026-11-24 | **Spec**: [spec.md](spec.md) (clarificações de 2026-11-22 e 2026-11-23)
**Feature Context**: `001-fullstack-foundation`, resolvido por `SPECIFY_FEATURE_DIRECTORY`
(não há `.specify/feature.json`). O campo `BRANCH` retornado pelo setup é esse contexto,
não uma troca de branch Git.
**Input**: atualizar o plano para os esclarecimentos de 2026-11-23: primeiro a reabertura
da L2 (sessão por inatividade + teto absoluto, recorte **L2.1**), depois a L3 sobre o novo
modelo de sessão, registrando somente o delta.
**Status**: **L2.1 concluída** (R0–R3, Phases 19–22 de [tasks.md](tasks.md); aceite
registrado no checkpoint R3 e Backend CI verde no PR #1 e no merge em `main`,
2026-11-25). **L3**: implementada no branch `feat/l3-interface-modulos` (Q0–Q5, Phases
23–28, PRs #2–#7, com aceite local registrado em cada checkpoint de [tasks.md](tasks.md));
documentação e aceite final na Phase 29 — Backend CI e Frontend CI verdes e SC-001 manual
pendentes do PR da L3 para `main`. L3 corresponde a I3 nos artefatos anteriores.
**Revisões**: 2026-11-23 (plano L3); **2026-11-24** (L2.1 prioritária; deltas L3 de
permissões com descrição, validade da sessão na tela, nova entrada no próprio local,
várias abas, nenhum armazenamento no navegador; migration inicial regenerada);
**2026-11-24, clarificações finais** (revalidação por evento renova a inatividade; motivo
da negação de sessão só no log — D37; 409 no diálogo de nova entrada resolvido por uma
revalidação — D38); **2026-11-26** (ADRs 0006/0007 aceitas, G37: TanStack Query sobre o
`ClienteApi` e husky + lint-staged na L3 — revisões de D24/D35; casca autenticada na L3 e
desenho dos módulos de frontend para o primeiro módulo de negócio — D39).
**L4 (2026-12-01)**: L3 entregue na `main` (PR #9, `6776afb`). O plano da L4 — publicação e
recuperação (US7) — está na seção [Plano L4](#plano-l4--publicação-e-recuperação-us7) ao fim
deste arquivo; as seções acima ficam como registro da L2.1 e da L3. **L4 concluída na
homologação em 2026-12-08** (Phases 30–35; status na seção do Plano L4).
**Plano anterior**: o plano L2 (revisão 2026-11-08) permanece no histórico Git
(`c33acbe`). Decisões vigentes em [research.md](research.md) D14–D20, D21 (revisada por
D31), [data-model.md](data-model.md), [operations.md](contracts/operations.md) e ADRs 0002/0003.

## Summary

A L2 está entregue e validada (quickstart §1–§7, Backend CI verde). A spec reabre a L2
e define a ordem:

1. **L2.1 — modelo de sessão (FR-006, SC-002), prioridade bloqueante.** A sessão expira
   no que ocorrer primeiro: **inatividade** (padrão 30 min, faixa 5–240) ou **teto
   absoluto** contado da criação (padrão 600 min, faixa 30–720). Cada requisição
   autenticada aceita renova a inatividade, nunca o teto; negadas não renovam; sem
   remember-me ou refresh. Teto e janela são fixados na emissão. Inclui novas chaves de
   configuração, colunas e CHECKs da sessão, registro de uso limitado a 1 escrita/minuto,
   regeneração da migration inicial única, campos aditivos na API, SC-002 e regressão
   revisados. **Implementada e validada antes de iniciar qualquer bloco da L3.**
2. **L3 — interface web de acesso (FR-004) e extensão modular (FR-017 a FR-019)**, já
   sobre o modelo da L2.1. O plano L3 de 2026-11-23 continua válido com os deltas:
   permissões com descrição pt-BR declarada em código e devolvida por `/context`; tela de
   contexto com teto e regra de inatividade em texto estático; **nova entrada no próprio
   local** (conteúdo escondido, estado da aba preservado em memória, diálogo de
   credenciais; mesma conta restaura, outra conta ou sair descarta); aviso entre abas só no
   logout explícito; nenhum dado gravado no armazenamento do navegador; E2E bloqueantes
   adicionais. Desde 2026-11-26 (D39): **casca autenticada** (cabeçalho com empresa,
   usuário e Sair; navegação com "Meu acesso"; conteúdo; "Pular para o conteúdo") e
   leituras de tela (`/context`) por TanStack Query sobre o `ClienteApi` (revisão de D35).

Mantém **1 backend + 1 PostgreSQL por cliente**. Publicação/recuperação (Dokploy/VPS,
HSTS, backups, restauração) continua L4.

Design orientado por [research.md](research.md) (L2.1: D31–D33 e D37; L3: D22–D30, D34–D36, D38 e D39),
[ADRs 0004–0007](../../docs/adr/),
[data-model.md §6–§9](data-model.md), [operations.md §4 (L2.1) e §7–§9](contracts/operations.md)
e [ui.md](contracts/ui.md).

## Technical Context

**Language/Version**: backend inalterado — C# 14 / `net10.0`, SDK-base `10.0.405`
(`rollForward=latestFeature`, sem preview), ASP.NET Core/EF Core/Identity `10.0.16` (G36, G46).
Frontend (L3): **TypeScript 6.0.3** estrito sobre **Node.js 26.13.1 LTS** (G35; revisão
[D24](research.md#d24--stack-do-frontend-e-pins-reverificados-2026-11-23) do pin D01).

**Primary Dependencies**:
- **L2.1**: nenhuma dependência nova (Options, EF Core, cookie handler e filtros de
  endpoint são do framework já referenciado).
- **L3**: backend sem pacote NuGet novo. Frontend com pins exatos sem ranges
  (verificados no registro npm em 2026-11-23, D24):

| Uso | Pacotes |
|---|---|
| Runtime | `react`/`react-dom` 19.3.1, `react-router` 8.5.3, `@tanstack/react-query` 5.108.4 (ADR 0006, G37) |
| Build/estilo | `vite` 8.3.8, `@vitejs/plugin-react` 6.3.0, `tailwindcss`/`@tailwindcss/vite` 4.3.5 |
| Tipos | `typescript` 6.0.3, `@types/react` 19.3.3, `@types/react-dom` 19.3.0, `@types/node` 26.6.10 (só `scripts/` e configuração; G34/G35) |
| Qualidade | `eslint` 10.15.0, `typescript-eslint` 8.74.0, `eslint-plugin-react-hooks` 7.1.1, `@tanstack/eslint-plugin-query` 5.108.4, `prettier` 3.10.1, `husky` 9.1.7, `lint-staged` 17.6.2 (ADR 0006, G37) |
| Testes | `vitest` 5.1.2, `jsdom` 31.0.1, `@testing-library/react` 16.3.3, `@testing-library/dom` 10.4.2, `@testing-library/user-event` 14.6.13, `@playwright/test` 1.65.1, `@axe-core/playwright` 4.14.1 |

**Estado e consultas no cliente (D35, revista em 2026-11-26 pela [ADR 0006](../../docs/adr/0006-stack-de-crescimento-do-frontend.md))**:
a preservação do estado na nova entrada continua usando a árvore React mantida montada
sob `hidden` + `inert` (agora a casca inteira, D39), `<dialog>` nativo com `showModal()`
(foco preso, fundo inerte) e uma fila de leituras pendentes no `ClienteApi` sobre
`fetch`. **TanStack Query** entra **sobre** o `ClienteApi` para leituras de tela
(`/context` na L3; leituras de módulo depois): um `QueryClient` por aba com `retry: false`,
sem refetch no foco/reconexão/intervalo, sem persistência, `invalidateQueries` após o
provedor revalidar `/me` e `clear()` na troca de conta, no "Sair" e no logout por outra
aba; `/tenant` e `/me` ficam no provedor de sessão. Tipos da fundação escritos à mão em
`frontend/src/api/tipos.ts` com a versão do contrato no cabeçalho (gerador adiado:
`openapi-typescript` 7.13.0 exige TypeScript 5). **husky + lint-staged** (`pre-commit`
com Prettier e ESLint nos arquivos em stage de `frontend/`; `HUSKY=0` no CI e no estágio
Node do `Dockerfile.api`) são conveniência; o CI continua a garantia. Sem cliente HTTP,
UI kit, biblioteca de componentes, store global, CSS-in-JS, biblioteca de modal/foco,
i18n, service worker, telemetria ou gerador de tipos OpenAPI na L3 (biblioteca headless,
Zustand e gerador têm padrão aprovado para o primeiro uso, ADR 0006 §2–§4). Dependências
novas exigem aprovação (Constituição X) — gate Q0 e G37.

**Storage**: PostgreSQL `18.7` (G36), banco exclusivo.
- **L2.1**: `access.sessoes_autenticacao` troca `ExpiraEm` por `TetoAbsolutoEm` e ganha
  `JanelaInatividadeMinutos` e `UltimoUsoEm`, com CHECKs de teto (30–720), janela (5–240,
  ≤ teto) e último uso (`[CriadoEm, TetoAbsolutoEm)`) e índices revisados
  ([data-model §7](data-model.md#sessaoautenticacao--accesssessoes_autenticacao)).
  **Migration inicial única regenerada**, sem migration incremental ([D32](research.md#d32--migration-inicial-única-regenerada-em-vez-de-migration-incremental)).
- **L3**: nenhuma tabela/coluna nova; CHECK de `CodigoPermissao` com hífen entra numa
  nova regeneração da migration inicial (revisa D28). Módulos sem dados.
- Interface: **nada** no armazenamento do navegador, nem marcador de recarga (D36).

**Testing**: backend mantém xUnit v3 4.0.3/MTP/Testcontainers 4.17.0 (G36) e os três projetos,
com `TimeProvider` controlável. L2.1 acrescenta a matriz de sessão (fronteiras de
inatividade/teto, negadas não renovam, limitação de escrita, faixas de configuração,
CHECKs, concorrência registro de uso × revogação, limpeza pela expiração efetiva,
revalidação por `/me` renovando, motivo da negação no log capturado por `CapturaLogs`). L3:
ESLint (tipos), `tsc --noEmit`, Prettier, Vitest + Testing Library, Playwright (Chromium)
+ axe contra a stack local com a API servindo a interface. Todos bloqueantes.

**Target Platform**: API ASP.NET Core em Linux (Compose v2; PowerShell no Windows para
o roteiro). Navegadores (L3): duas últimas versões estáveis de Chrome, Edge e Firefox
desktop (todas com `<dialog>` e `inert` nativos); E2E bloqueante só em Chromium.

**Project Type**: monólito modular web. L2.1 não cria projeto. L3: dois projetos novos
de backend (`Platform.Modules`, `App.Composition`), um projeto `frontend/` e o módulo
sintético de SC-004 sob `backend/tests/`.

**Performance Goals**: L2.1 — no máximo 1 escrita de uso por minuto por sessão; nenhuma
escrita em requisições negadas; sem `Set-Cookie` em requisições normais. L3 — JavaScript
inicial ≤ **200 KiB gzip** (NFR-013, bloqueante), SC-001 ≤ 45 min.

**Constraints**: Português Técnico também no TypeScript; pastas físicas em inglês. CSP
sem `'unsafe-inline'`, nonce ou hash para scripts e estilos. Sem `localStorage`/
`sessionStorage`/IndexedDB. Sem temporizador de expiração no cliente, requisição periódica
ou login silencioso. Regras L2 (cookies `__Host-`, CSRF, ordem G2, ADR 0003, nomes,
`TimeProvider`, UUID v7, sem `ExecuteUpdate`/`ExecuteDelete` em entidade auditável)
inalteradas.

**Scale/Scope**: L2.1 — 2 chaves de configuração (1 obsoleta rejeitada), 3 colunas/3
CHECKs, 1 filtro de endpoint + 1 caso de uso, 2 campos aditivos de contrato
(`idleTimeoutMinutes`, `sessionIdleTimeoutMinutes`), `openapi.json` 2.1.0. L3 — 1 operação
nova (`GET /api/v1/tenant`), 2 campos aditivos em `/context` (`modules`,
`permissionDetails`), SPA com casca autenticada (cabeçalho, navegação com um item,
conteúdo), sete estados + diálogo de nova entrada, grupo de rotas de módulos, módulo
sintético de teste. Módulos no frontend só a partir do primeiro módulo de negócio (D39).

## Constitution Check

*GATE: conferir antes da pesquisa e depois do design.*

Constituição [2.3.0](../../.specify/memory/constitution.md). PASS refere-se ao
**desenho**, não a execução comprovada.

| Princípio | L2.1 (pré / pós) | L3 (pré / pós) | Evidência / gate de implementação |
|---|---|---|---|
| I. Arquitetura modular | PASS / PASS | PASS / PASS | L2.1: regra de validade em Application (`ValidacaoSessaoAtual`, `CasoUsoRegistrarUsoSessao`), filtro HTTP em App.Api, persistência em Infrastructure. L3: módulos como projetos próprios compostos em `App.Composition`; frontend sem regra de negócio. |
| II. Contratos explícitos | PASS / PASS | PASS / PASS | Campos de sessão e `permissionDetails` documentados; descrições declaradas junto do código da permissão; dependências de módulos por contrato com versão maior. |
| III. Stack | PASS / PASS | PASS cond. Q0 / PASS cond. Q0 | L2.1 sem dependência. L3: pins exatos, TS estrito, desvio TS 7.0.2 → 6.0.3 (D24); nenhuma lib de estado/modal acrescentada (D35); TanStack Query, plugin ESLint da Query, husky e lint-staged aprovados pela ADR 0006 (G37), sem `overrides`. |
| IV. Isolamento | PASS / PASS | PASS / PASS | Sessão, uso e limpeza no banco da própria instalação; cookie host-only. Interface sem armazenamento no navegador; mesmo bundle para qualquer instalação. A×B segue provado por testes de backend. |
| V. API | PASS / PASS | PASS / PASS | Mudanças aditivas (FR-021): `expiresAt`/`sessionExpiresAt` mantêm o nome e passam a significar explicitamente o teto; `openapi.json` 2.1.0 promovido **com** a implementação (teste de contrato compara a versão servida). L3: cada promoção aditiva incrementa a versão menor (2.2.0, 2.3.0; G33). `no-store` em toda a API. |
| VI. Segurança | PASS / PASS | PASS / PASS | Expiração verificada no servidor a cada requisição; negadas não renovam; uso nunca estende o teto; chave obsoleta impede a inicialização (sem mudança silenciosa de política); registro de uso nunca reativa sessão revogada; 401 genérico sem motivo ao cliente, motivo só no log sem id de sessão/conta, cookie ou IP (D37). L3: conteúdo protegido escondido e inerte atrás do diálogo; sem login silencioso, timer ou keep-alive; gravação nunca reenviada sem ação do usuário; senha do host operacional por prompt sem eco ou, com entrada padrão redirecionada, por duas linhas da entrada padrão sem eco (G32) — argumento, variável de ambiente e arquivo continuam proibidos. |
| VII. Qualidade | PASS / PASS | PASS / PASS | Matriz L2.1 com fronteiras 4/5, 240/241, 29/30, 720/721, não inteiro, janela > teto; PostgreSQL real; concorrência determinística. Migration: validada em banco novo; "atualização de versão anterior suportada" não se aplica porque nenhuma versão foi publicada (clarificação 2026-11-06; FR-015 esclarecido em 2026-11-24). L3: E2E adicionais (expiração com conteúdo escondido, troca de conta, gravação não reenviada, várias abas, axe do diálogo). |
| VIII. Infraestrutura | PASS / PASS | PASS / PASS | L2.1: Compose e `.env.example` com as duas chaves; bancos locais recriados pelo roteiro existente. L3: estágio Node fixado na imagem da API; roteiro SC-001 automatizado. |
| IX. Manutenibilidade | PASS / PASS | PASS / PASS | Nomes em Português Técnico (`TetoAbsolutoEm`, `UltimoUsoEm`, `JanelaInatividadeMinutos`, `FiltroRegistroUsoSessao`); solução mais simples (sem sliding do handler, sem lib de estado); ADR 0002 revisada; ADRs 0004/0005 na L3; ADRs 0006/0007 (padrão de bibliotecas e casca/módulos no frontend) aceitas em 2026-11-26. |
| X. Evolução | PASS / PASS | PASS cond. Q0 / PASS cond. Q0 | L2.1 explicita a migração de comportamento (chave antiga rejeitada, quickstart §7.1, campos aditivos). L3: cada dependência com necessidade/alternativa (D24–D26, D35; revisões de D24/D35 pela ADR 0006); casca e desenho de módulos do frontend fixados antes do primeiro módulo (D39). |

### Gates R0 — L2.1 (bloqueiam a implementação da L2.1)

1. **ADR 0002 revisada** pelo mantenedor: inatividade + teto, registro de uso limitado,
   chave obsoleta rejeitada, limpeza pela expiração efetiva.
2. ~~Precisão da limitação de escrita~~ — **resolvido** na clarificação de 2026-11-24
   (FR-006/SC-002 aceitam negação até 60 s antes, nunca depois).
3. ~~Migration regenerada~~ — **resolvido** na clarificação de 2026-11-24 (FR-015:
   "estado anterior suportado" = versão publicada; regenerar até a L4).
4. ~~Semântica de "requisição aceita"~~ — **resolvido** na clarificação de 2026-11-24
   (FR-006), como em D33. A chave antiga com valor impedindo a inicialização também foi
   confirmada (FR-006).

### Gates Q0 — L3 (bloqueiam a implementação da L3; exigem L2.1 aceita)

**Aprovados em 2026-11-25 pelo mantenedor** (T172; itens 1–4 abaixo, G32 e G33).

1. **Aprovação das dependências** do frontend e da troca do pin TypeScript (D24).
2. **ADR 0004** — interface servida pela API (mesma origem, CSP/cache/fallback, `buildId`,
   comportamento sem build por ambiente) e nova entrada no próprio local (D35/D36).
3. **ADR 0005** — composição de módulos em compilação, regras de id/permissão/descrição/
   contrato/dependência, módulos sem dados, OpenAPI só da fundação, base `aspnet` da
   imagem `operations`.
4. **Interpretação de SC-004 "solução distribuída"** (D29), como no plano anterior.
5. ~~Pedido de sair negado com 401~~ — **resolvido** na clarificação de 2026-11-24: conclui
   a saída localmente (descarta, `/entrar` com aviso, avisa as outras abas), sem diálogo.
6. **ADRs 0006 e 0007** — **aceitas em 2026-11-26 pelo mantenedor** (G37): dependências
   novas da L3 (TanStack Query, `@tanstack/eslint-plugin-query`, husky, lint-staged;
   Constituição X), casca autenticada na L3 e desenho dos módulos de frontend.

Não há violação constitucional aceita no design.

## Project Structure

### Documentation (this feature)

```text
specs/001-fullstack-foundation/
├── spec.md                 # requisitos (L2.1 prioritária; recorte L3)
├── plan.md                 # este plano (L2.1 + L3)
├── research.md             # D01–D30 preservadas; L2.1 D31–D33, D37; delta L3 D34–D36, D38, D39
├── data-model.md           # §6 chaves, §7 sessão L2.1, §8 migration regenerada, §9 L3
├── quickstart.md           # L1/L2 + §7.1 roteiro L2.1 + roteiro L3 (§8–§12)
├── architecture.md         # arquitetura evolutiva + L2.1 + L3
├── tasks.md                # L2.1 (T135–T169) e L3 (T170–T225) + históricos L1/L2
└── contracts/
    ├── openapi.json        # contrato 2.1.0 servido (promovido com a L2.1; delta em operations §4)
    ├── operations.md       # L2 + §4 “Expiração e uso da sessão (L2.1)” + §7–§9 L3
    └── ui.md               # contrato observável da interface (com diálogo de nova entrada)
```

### Source Code (repository root)

```text
backend/src/
├── Platform.Domain/
│   └── Access/                      # L3: DefinicaoPermissao, CodigosPermissao.Definicoes e formato com hífen
├── Platform.Application/
│   ├── Configuration/               # L2.1: OpcoesSessao (InatividadeMinutos, TetoAbsolutoMinutos) + validador
│   ├── Access/                      # L2.1: ValidacaoSessaoAtual (expiração efetiva), CasoUsoRegistrarUsoSessao,
│   │                                #   CasoUsoLogin (grava janela/teto/último uso), repetição de revogação;
│   │                                #   L3: ICatalogoPermissoes com descrições
│   └── Tenancy/                     # L3: ConsultarIdentidadePublicaTenant
├── Platform.Infrastructure/         # L2.1: entidade SessaoAutenticacao (TetoAbsolutoEm, JanelaInatividadeMinutos,
│                                    #   UltimoUsoEm), configuração EF, CHECKs/índices, RepositorioSessoes (registro
│                                    #   de uso, repetição de revogação), migration inicial regenerada, limpeza pela
│                                    #   expiração efetiva; L3: CHECK com hífen (nova regeneração)
├── Platform.Modules/                # L3 NOVO: IModulo, DeclaracaoModulo (Permissoes = DefinicaoPermissao),
│                                    #   ValidadorComposicaoModulos, CatalogoPermissoesEfetivo, foundation.autorizacao v1,
│                                    #   Authorization/FiltroExigirPermissao (vindo de App.Api, G31)
├── App.Composition/                 # L3 NOVO: lista única de módulos (vazia na base)
├── App.Api/
│   ├── Access/                      # L2.1: FiltroInstalacaoAtiva, FiltroExigirPermissao (G31; movido a
│   │                                #   Platform.Modules na L3), FiltroRegistroUsoSessao, ContextoNegacaoSessao, emissão (cookie/ticket no teto), respostas
│   │                                #   com idleTimeoutMinutes/sessionIdleTimeoutMinutes; L3: modules, permissionDetails
│   ├── Interface/                   # L3 NOVO: arquivos estáticos, fallback, cabeçalhos, buildId
│   ├── Modules/                     # L3 NOVO: grupo /api/v1/modules/{id} (com registro de uso)
│   └── Tenancy/                     # L3 NOVO: GET /api/v1/tenant
└── Platform.Operations/             # L2.1: sessao limpar pela expiração efetiva; L3: catálogo efetivo
backend/tests/
├── Platform.UnitTests/              # L2.1: opções/faixas, expiração efetiva, limitação; L3: validador, descrições
├── Platform.IntegrationTests/       # L2.1: matriz de sessão com PostgreSQL real, CHECKs, concorrência, limpeza; L3: interface, SC-004
├── Platform.ContractTests/          # L2.1: openapi 2.1.0; L3: OpenAPI idêntico, headers, 404 JSON, arquitetura
└── Modules/                         # L3: Teste.ModuloSintetico(.Contracts)
frontend/                            # L3 NOVO
├── package.json / package-lock.json / .nvmrc / orcamento.json   # lint-staged no package.json (G37)
├── .husky/pre-commit # lint-staged (instalado pelo `prepare` apontando para a raiz; HUSKY=0 no CI/imagem)
├── src/
│   ├── app/          # roteador, App (QueryClientProvider), LayoutSimples (estados fora da casca)
│   │   └── shell/    # LayoutPrincipal (a casca), Cabecalho (empresa, usuário, Sair), NavegacaoPrincipal, PularParaConteudo (D39)
│   ├── api/          # ClienteApi (fetch, fila de leituras pendentes, ErroGravacaoNaoEnviada), clienteConsultas
│   │                 #   (QueryClient da ADR 0006), consultasFundacao (['foundation','context']), tipos.ts manuais
│   ├── session/      # ProvedorSessao, máquina de estados (inclui reautenticando), BroadcastChannel (logout), revalidação
│   ├── update/       # buildId, recarga única pelo tipo de navegação
│   ├── screens/      # TelaEntrada, TelaContexto (validade + permissões com descrição), …
│   ├── components/   # DialogoNovaEntrada (<dialog>), AreaProtegida (hidden+inert), ValidadeSessao, …
│   │   └── icons/    # SVG próprios inline (trilho da navegação; reutilizáveis pelos módulos, G38/G40)
│   └── styles/
├── scripts/          # verificar-orcamento.mjs, plugin-id-build.ts (plugin Vite do buildId)
└── e2e/              # Playwright + axe
infra/
├── .env.example / compose.yaml      # L2.1: Sessao__InatividadeMinutos, Sessao__TetoAbsolutoMinutos (remove PrazoAbsoluto)
├── docker/Dockerfile.api            # L3: estágio Node 26.13.1
├── docker/Dockerfile.operations     # L3: base aspnet 10.0.16 (D27, G46)
└── scripts/                         # L3: roteiro de acesso local (SC-001)
.github/workflows/                   # L3: frontend-ci.yml; backend-ci.yml + SC-004
docs/adr/                            # L2.1: 0002 revisada; L3: 0004, 0005, 0006 e 0007
```

**Structure Decision**: a L2.1 não cria projetos: a regra de validade e o registro de uso
ficam em Application (testáveis sem HTTP), o filtro que decide "requisição aceita" fica
em App.Api (único ponto que conhece o resultado da autorização) e a persistência em
Infrastructure. A estrutura L3 permanece a do plano de 2026-11-23: `Platform.Modules`
concentra abstração e validação; `App.Composition` é o único ponto de inclusão de módulos,
referenciado por `App.Api` e `Platform.Operations`. No frontend da L3 não há
`src/modules/` nem `src/app/composicao.ts`: entram com o primeiro módulo de negócio real,
conforme D39/ADR 0007 §4 (pasta por módulo com `manifesto.ts` e `publico.ts`, lista única
espelhando a `App.Composition`, chunk por módulo).

## Phase 0 — pesquisa e decisões

| Decisão | Recorte | Tema |
|---|---|---|
| D31 | L2.1 | Sessão por inatividade + teto: chaves, campos persistidos, CHECKs, cookie/ticket, API, limpeza (revisa D21 e o trecho de D15) |
| D32 | L2.1 + L3 | Migration inicial única regenerada em vez de incremental (revisa D28 quanto à migration) |
| D33 | L2.1 | Registro de uso: o que renova, limitação de 1 escrita/min, concorrência e tolerância nos testes |
| D22–D30 | L3 | Mantidas (interface servida pela API, `buildId`, stack, CSP, composição, OpenAPI, CI) |
| D34 | L3 | Descrição pt-BR das permissões em código; `permissionDetails` em `/context` |
| D24 (rev. 2026-11-26) | L3 | Pins novos da ADR 0006: TanStack Query, plugin ESLint da Query, husky, lint-staged; gerador de tipos adiado |
| D35 | L3 | Nova entrada no próprio local; estado preservado sem biblioteca (revisa D25); **revista em 2026-11-26**: TanStack Query sobre o `ClienteApi` |
| D36 | L3 | Aviso entre abas só no logout; recarga única sem armazenamento (revisa D25) |
| D37 | L2.1 | Motivo da negação de sessão só no log (`EventId 1002 SessaoNegada`); 401 inalterado |
| D38 | L3 | 409 `SESSION_CONFLICT` no diálogo de nova entrada → uma única revalidação de `/me` |
| D39 | L3 (+ 1º módulo) | Casca autenticada na L3; módulos no frontend e rotas `/<id-modulo>/…` a partir do primeiro módulo de negócio real (ADR 0007) |

Não há `NEEDS CLARIFICATION` pendente. Conflitos resolvidos no design:
(a) o plano L3 previa migration aditiva e "não reescrever a migration inicial", o que
contraria a clarificação de 2026-11-06 → regeneração (D32);
(b) o marcador `sessionStorage['bps-recarga']` (D25) contrariava a orientação de não gravar
nada no navegador → tipo de navegação (D36);
(c) D25 descartava o estado em 401 e avisava as outras abas → nova entrada e aviso só no
logout (D35/D36);
(d) gravar uso em toda requisição conflitaria com `Versao` e com revogações → limitação e
repetição de revogação (D33);
(e) D35 rejeitava TanStack Query e o crescimento por módulos pedia um padrão único →
Query sobre o `ClienteApi` com retry/refetch desligados (ADR 0006, revisão de D35);
(f) o "Sair" ficava na tela de contexto e não havia estrutura comum de navegação →
casca autenticada na L3 (D39).

## Phase 1 — design e contratos

### L2.1 — modelo de sessão (executar e aceitar antes da L3)

1. **Configuração** ([data-model §6](data-model.md#6-configuração-sem-entidade-de-catálogo)):
   `Sessao:InatividadeMinutos` (30; 5–240) e `Sessao:TetoAbsolutoMinutos` (600; 30–720),
   parse estrito, ausente/vazio = padrão, `ValidateOnStart`; inatividade > teto, fora da
   faixa ou não inteiro → a API não inicia com diagnóstico seguro; `Sessao:PrazoAbsolutoMinutos`
   com valor → a API não inicia. `OpcoesSessao` substitui a propriedade de prazo único.
2. **Emissão** (login, inclusive troca atômica): `TetoAbsolutoEm = CriadoEm + teto`,
   `JanelaInatividadeMinutos = inatividade`, `UltimoUsoEm = CriadoEm`, todos do mesmo
   `InstanteOperacao`. Cookie `Expires` e ticket `ExpiresUtc` = `TetoAbsolutoEm`;
   `SlidingExpiration = false` mantido. Resposta 201 com `expiresAt` (teto) e
   `idleTimeoutMinutes`.
3. **Validação** (`ValidacaoSessaoAtual`): `agora < min(UltimoUsoEm + janela, TetoAbsolutoEm)`
   + condições L2. Expirada → 401 `AUTH_REQUIRED` sem revogar. `/me` devolve
   `sessionExpiresAt` (teto) e `sessionIdleTimeoutMinutes`.
4. **Registro de uso** ([D33](research.md#d33--registro-de-uso-da-sessão-limitação-de-gravação-e-concorrência)):
   `FiltroRegistroUsoSessao` no grupo de rotas protegidas (`/me`, `/context`; na L3,
   módulos), na ordem (G31) autorização → `FiltroInstalacaoAtiva` → `FiltroExigirPermissao`
   (quando exigida) → `FiltroRegistroUsoSessao` → handler, de modo que 403/409 nunca
   renovam; os casos de uso mantêm as mesmas verificações; 400 `INPUT_INVALID`/
   `CSRF_INVALID` antes do handler não renovam, 400/422 do handler renovam; grava se
   `agora − UltimoUsoEm ≥ 60 s`;
   conflito descartado; falha de banco → 503. Login, logout, antiforgery, health, OpenAPI,
   `/tenant` e arquivos estáticos nunca renovam. Revalidações da interface (`/me` por
   carga, foco ou navegação) são requisições aceitas comuns e renovam (clarificação
   2026-11-24); o servidor não as distingue.

   **Motivo da negação** ([D37](research.md#d37--motivo-da-negação-de-sessão-só-no-log-2026-11-24)):
   `ValidacaoSessaoAtual` devolve `MotivoNegacaoSessao` (`Inatividade`, `TetoAbsoluto`,
   `Revogada`, `Invalida`, `Ausente`), guardado em `IContextoNegacaoSessao` (scoped) pelo
   Retrieve; o ponto que escreve o 401 de sessão registra `EventId 1002 SessaoNegada`
   (`Information`) com motivo, `TraceId` e `IdOperacao`, sem id de sessão/conta, cookie
   ou IP. Resposta e `openapi.json` inalterados.
5. **Revogações**: logout, troca no login, revogação de todas (reset, desativação,
   bloqueio, operacional) repetem até 3 vezes quando o conflito de `Versao` vem só de
   registro de uso; disputa real mantém a regra L2 (409 no login); esgotado → 503.
6. **Persistência e migration**: colunas, CHECKs (`ck_sessoes_autenticacao_teto`,
   `…_janela_inatividade`, `…_ultimo_uso`) e índices (`…_ultimo_uso_em`,
   `…_teto_absoluto_em`) da [§7](data-model.md#sessaoautenticacao--accesssessoes_autenticacao);
   **regenerar** `EsquemaInicialAcessoTenant` (D32); GRANTs inalterados (runtime sem DELETE).
7. **Limpeza**: `sessao limpar` elegível por `RevogadaEm < corte` ou expiração efetiva
   `< corte`, com pré-filtro `UltimoUsoEm < corte`; demais regras de D21.
8. **Contratos**: [operations §4](contracts/operations.md#expiração-e-uso-da-sessão-l21);
   `openapi.json` 2.0.0 → 2.1.0 conforme o delta descrito ali, **no mesmo conjunto de
   mudanças** dos endpoints (o teste de contrato compara `info.version` servida).
9. **Infra e docs**: `.env.example`/Compose com as duas chaves (sem a antiga), README e
   quickstart §7.1, ADR 0002 revisada.
10. **Mantidos** (regressão): troca atômica, 409 `SESSION_CONFLICT`, bloqueio invalidando
    sessões, sessões por dispositivo, logout só da corrente, revogação operacional de
    todas, instalação inativa (não pausa), retenção da limpeza.

### Superfície da interface no backend (L3, inalterada)

Como no plano de 2026-11-23 e [operations §8](contracts/operations.md#8-superfície-da-interface-servida-pela-api):
arquivos do build em `wwwroot/` (Production sem build não inicia; Development/Testes
iniciam e respondem 404 JSON), `/api/*`/`/openapi/*`/`/health*` nunca devolvem a
interface, fallback `{*path:nonfile}`, arquivo com extensão inexistente → 404, CSP estrita
+ `nosniff` + `Referrer-Policy: no-referrer` em todas as respostas, `/assets/*` imutável,
`index.html` e toda a API `no-store`, static files e fallback sem lookup de sessão.

### Operação pública `GET /api/v1/tenant` (L3, inalterada)

Anônima, sem `X-Tenant-Id`, cookies ignorados; `200 { id, displayName, buildId }` com
instalação ativa ou inativa quando configuração e marcador conferem; senão 503 genérico;
`no-store`; não renova sessão. Detalhes em [operations §7](contracts/operations.md#7-contrato-http-l3).

### Interface (SPA) — L3 com deltas

Contrato observável em [ui.md](contracts/ui.md). Pontos de projeto:

- **Rotas**: `/entrar`, `/contexto` (protegida, dentro da casca), `/` → `/contexto`,
  outras → "Página não encontrada" (dentro da casca com sessão, link para `/contexto`;
  fora dela sem sessão, link para `/entrar`). Após login pela tela de entrada, sempre
  `/contexto`; nenhum destino vem da URL.
- **Casca autenticada (delta 2026-11-26, [D39](research.md#d39--casca-autenticada-e-módulos-no-frontend-2026-11-26))**:
  rota de layout do React Router com `<header>` (empresa de `/tenant`, usuário de `/me`,
  **Sair**), `<nav aria-label="Principal">` com o item "Meu acesso" (`aria-current`;
  três faixas do Tailwind, G38: ≥ `lg` expandida, `md`–`lg` trilho com ícones e "Expandir
  menu", < `md` botão "Menu" no cabeçalho com painel abaixo da barra), `<main>` com `<Outlet>` e "Pular
  para o conteúdo" como primeiro focável. Estados dentro/fora da casca conforme
  [ui.md §2](contracts/ui.md#2-telas-e-estados); "Empresa indisponível" com cabeçalho e
  sem navegação. `AreaProtegida` envolve a casca inteira.
- **Carga**: `GET /api/v1/tenant` → `GET /api/v1/me` no provedor de sessão; `GET
  /api/v1/context` pela consulta `['foundation', 'context']` (TanStack Query sobre o
  `ClienteApi`, revisão de D35). Falha na identidade do tenant → indisponibilidade sem
  formulário.
- **Dados do servidor (delta 2026-11-26, ADR 0006 §1)**: `QueryClient` por aba com
  `retry: false`, sem refetch no foco/reconexão/intervalo e sem persistência; após o
  provedor revalidar `/me` (foco, navegação, restauração da mesma conta), `invalidateQueries`
  das consultas ativas; troca de conta, "Sair" e logout por outra aba → `queryClient.clear()`.
  Mutações negadas por 401 falham com `ErroGravacaoNaoEnviada` e nunca são repetidas.
- **Tela de contexto (delta)**: o "Sair" passa ao cabeçalho da casca; permissões a partir de `permissionDetails` (descrição +
  código, sem tabela local); validade em texto estático no fuso local:
  "Sessão válida até 18:35, ou após 30 min sem uso" (`sessionExpiresAt` +
  `sessionIdleTimeoutMinutes`; data incluída se o teto não for hoje). Sem contagem
  regressiva, aviso prévio ou renovar.
- **Nova entrada no próprio local (delta, [D35](research.md#d35--nova-entrada-no-próprio-local-e-estado-preservado-revisa-d25))**:
  401 em chamada de aba autenticada (exceto o pedido de sair) → estado `reautenticando`: `AreaProtegida` aplica
  `hidden` + `inert` (árvore montada, estado preservado em memória) e `DialogoNovaEntrada`
  (`<dialog>` modal, Esc bloqueado, campos vazios, Entrar/Sair) é aberto. Leituras negadas
  aguardam na fila do `ClienteApi`; gravações negadas falham com `ErroGravacaoNaoEnviada`.
  Mesma conta (`/me.id`) → restaura, devolve o foco, repete leituras e revalida `/context`;
  outra conta → descarta tudo e mostra o contexto da nova conta; Sair → descarta e vai a
  `/entrar`. Empresa inativa continua "empresa indisponível", só sair.
  409 `SESSION_CONFLICT` no diálogo ([D38](research.md#d38--conflito-de-sessão-no-diálogo-de-nova-entrada-2026-11-24))
  → uma única revalidação de `/me` (a mesma do foco): mesma conta restaura sem diálogo,
  outra conta descarta, 401 mantém o diálogo com a mensagem de conflito; o login nunca é
  reenviado.
- **Várias abas (delta, [D36](research.md#d36--várias-abas-e-recarga-única-sem-armazenamento-revisa-d25))**:
  `BroadcastChannel('bps-sessao')` só com `{ tipo: 'logout' }` após logout explícito (204 ou 401 ao sair). Expiração/
  revogação não descartam outras abas; cada aba aplica a nova entrada na próxima negação ou
  na revalidação de foco; revalidação com sessão válida da mesma conta restaura sem diálogo;
  outra conta descarta.
- **Login/logout**: novo token antiforgery antes de cada envio; envio único; sem
  retentativa automática (exceto leituras pendentes após restauração da mesma conta e a
  única revalidação de `/me` após 409 no diálogo, D38).
  Logout com falha de rede/5xx permanece autenticado com "Tentar sair novamente"; logout
  401 → saída concluída localmente com aviso de sessão encerrada e aviso às outras abas
  (clarificação 2026-11-24), sem diálogo.
- **Atualização (delta)**: `buildId` diferente → aviso de nova versão; `vite:preloadError`
  → uma recarga só se a navegação atual não for recarga (sem marcador gravado); suspensa
  durante a nova entrada.
- **Proibições**: nada no armazenamento do navegador; sem timer de expiração, keep-alive ou
  login silencioso. A revalidação por foco que obtém 200 conta como uso (D33) — é
  disparada por ação do usuário, não por temporizador.
- **Qualidade antes do commit (ADR 0006 §5)**: husky + lint-staged em `frontend/`
  (`prettier --write`, `eslint --fix` nos arquivos em stage); backend fora do hook;
  `HUSKY=0` no CI e no `Dockerfile.api`. Conveniência, não controle.
- **Módulos no frontend (D39)**: fora da L3. Desenho fixado para o primeiro módulo de
  negócio real (pasta, manifesto, `publico.ts`, lista única, chunks sob demanda, rotas
  `/<id-modulo>/…`, ids reservados no `ValidadorComposicaoModulos`, menu por permissão como
  apresentação).

### Extensão modular (L3) — delta de permissões

Regras do plano de 2026-11-23 e [operations §9](contracts/operations.md#9-composição-de-módulos)
mantidas, com: `DeclaracaoModulo.Permissoes` = lista de `DefinicaoPermissao(Codigo,
Descricao)`; descrição pt-BR obrigatória (1–200, sem espaços nas pontas nem controle) para
fundação e módulos, validada por `ValidadorComposicaoModulos` (`PERMISSAO_DESCRICAO_INVALIDA`)
na inicialização dos dois hosts e por teste de arquitetura; `/context.permissionDetails`
com as permissões efetivas (inertes omitidas); rotas de módulos registram uso da sessão
após a autorização. CHECK de `CodigoPermissao` com hífen entra na migration inicial
regenerada (D32), validada em banco novo.

### Aceite e ordem de execução

**L2.1 — rastreabilidade**

| Requisito | Evidência exigida |
|---|---|
| FR-006, SC-002 (sessão) | Matriz da [quickstart §7.1](quickstart.md#71-l21--sessão-por-inatividade-e-teto-absoluto): inatividade 30 nega (29:59 aceita); uso a cada 29 min e a cada 1 min até 600 (599:59 aceita, 600:00 nega); negadas não renovam (403, 409, CSRF); inativação não pausa; limites 4/5, 240/241, 29/30, 720/721; não inteiro; inatividade > teto; chave obsoleta; fixado na emissão; limitação de escrita; CHECKs; concorrência registro de uso × revogação/login; revalidação por `/me` renovando. |
| NFR-006 (motivo da negação) | Cinco motivos com relógio controlado: respostas 401 idênticas exceto `traceId`; `SessaoNegada` com motivo e `TraceId` corretos em `CapturaLogs`; nenhum cookie, id de sessão/conta ou IP no log (D37). |
| FR-008 e controles L2 | Regressão integral da §6 (troca atômica, conflito, bloqueio, sessões por dispositivo, A×B). |
| FR-033 (`sessao limpar`) | Corte pela expiração efetiva com fronteira exata; um registro por execução. |
| SC-005, SC-009 | Consumidor independente com campos aditivos; migration inicial regenerada validada em banco novo, reaplicação e rejeição de histórico desconhecido. |
| FR-027, SC-006 | Backend CI verde; `openapi.json` 2.1.0 igual ao servido; Gitleaks e vulnerabilidades. |

**L3 — rastreabilidade (deltas em negrito)**

| Requisito | Evidência exigida |
|---|---|
| US com FR-004; NFR-011/012/013; SC-001 | E2E Chromium do plano anterior (entrada, contexto, sem permissão, saída e falha de saída, empresa indisponível, 429, indisponibilidade com referência, nova versão e recarga única, deep link, página não encontrada) **mais: validade da sessão em texto estático; permissões com descrição e código; expiração com conteúdo escondido e restauração pela mesma conta; troca de conta descartando o estado; gravação não reenviada (teste de componente bloqueante com gravação sintética + E2E provando que só leituras são repetidas após a restauração); sair com sessão já revogada (saída local + aviso às abas); várias abas (logout × expiração/revogação, restauração por foco); novas entradas simultâneas com 409 resolvido por uma revalidação de `/me` (um único `POST /sessions` por aba, D38); axe do diálogo (zero sério/crítico, foco preso e devolvido, Esc não fecha); armazenamento do navegador vazio; casca (landmarks, "Pular para o conteúdo", item ativo, "Sair" no cabeçalho, "Menu" em viewport estreito, estados dentro/fora, axe) e nova entrada escondendo a casca inteira e restaurando-a intacta (D39)**. Componentes: estados, envio duplo bloqueado, sem retentativa, **fila de leituras e rejeição de gravações; `QueryClient` sem retry/refetch, leitura pendente concluída após a mesma conta, `clear()` na troca de conta; casca**. Hook `pre-commit` corrige arquivo mal formatado e `npm ci` com `HUSKY=0` não falha (ADR 0006). Backend: cabeçalhos, cache, fallback, 404 JSON, `/tenant`, ausência de build por ambiente. Orçamento ≤200 KiB. SC-001 manual + CI ≤45 min. |
| FR-017 a FR-019, FR-021; SC-004 | Validador com todos os casos negativos **incluindo `PERMISSAO_DESCRICAO_INVALIDA` para fundação e módulo**; inicialização falha nos dois hosts; arquitetura de referências; variantes sem/com módulo (200/403/404, `modules`, **`permissionDetails`**, concessão inerte, OpenAPI idêntico); zero referências ao módulo de teste em `src/**`, publish e imagens. |
| FR-027; SC-006/SC-008 | `frontend-ci.yml` bloqueante, Gitleaks em `frontend/` e no build; ADRs 0004–0007; README/quickstart. |
| Regressão: SC-002 (com L2.1)/003/005/009 | Suites L2 e L2.1 verdes; **migration regenerada em banco novo**; consumidor independente válido com campos aditivos. |

**Blocos**

| Bloco | Depende de | Resultado verificável |
|---|---|---|
| **R0 — decisões L2.1** | L2 | ADR 0002 revisada (demais itens resolvidos na clarificação de 2026-11-24). |
| **R1 — opções e persistência** | R0 | `OpcoesSessao` + validador (faixas, cruzada, chave obsoleta; `.env.local` com a chave antiga vazia continua aceito); entidade com teto/janela/último uso e expiração efetiva; configuração EF, CHECKs, índices; migration inicial regenerada; testes de unidade e de CHECK com PostgreSQL real. |
| **R2 — emissão, validação, uso e revogações** | R1 | Login grava os três campos; cookie/ticket no teto; `ValidacaoSessaoAtual` com `MotivoNegacaoSessao` e log `SessaoNegada` (D37); `FiltroRegistroUsoSessao` + `CasoUsoRegistrarUsoSessao`; repetição de revogações; `/me` e login com campos novos; `openapi.json` 2.1.0 no mesmo conjunto; matriz §7.1 com relógio controlado. |
| **R3 — limpeza, infra, docs e aceite L2.1** | R2 | `sessao limpar` pela expiração efetiva; `.env.example`/Compose; README/quickstart §7.1; regressão completa §6; Backend CI verde; registro de evidências em tasks.md. **Fim da L2.1 — só então Q0.** |
| Q0 — decisões L3 | R3 | Dependências e pin TS aprovados; ADRs 0004/0005; SC-004 confirmado; projetos `Platform.Modules`/`App.Composition` e esqueleto `frontend/` com `buildId` criados (antecipados para que a imagem da Q1 já tenha `buildId`). |
| Q1 — superfície da interface (backend) | Q0 | Como no plano anterior; `openapi.json` atualizado com `/tenant` (2.2.0, G33). |
| Q2 — modularidade (backend) | Q0 | Como no plano anterior **+ `DefinicaoPermissao`/descrições, `PERMISSAO_DESCRICAO_INVALIDA`, `permissionDetails`, registro de uso no grupo de módulos, CHECK com hífen por migration regenerada**. |
| Q3 — SC-004 | Q2 | Módulo sintético (com descrição de permissão), variantes, verificação de referências/imagem. |
| Q4 — frontend | Q0 (Q1 para integração real) | Projeto, pins, lint/tipos/formato, **husky + lint-staged (`HUSKY=0` no CI/imagem)**, `ClienteApi` com fila, **tipos manuais com versão do contrato**, **`QueryClient` da ADR 0006 e `/context` pela Query**, provedor com `reautenticando`, **casca autenticada**, `AreaProtegida` (casca inteira), `DialogoNovaEntrada`, validade da sessão, permissões com descrição, multi-aba por logout, recarga sem armazenamento, testes de componente, orçamento. |
| Q5 — E2E, CI e aceite L3 | Q1, Q4 (Q3 para o job completo) | Playwright + axe com os cenários novos de [ui.md §9](contracts/ui.md#9-cenários-e2e-bloqueantes-acrescentados-l3) (**inclusive a casca e a nova entrada sobre ela**), `frontend-ci.yml`, roteiro SC-001, quickstart §8–§12, regressão L2/L2.1. |

R1 → R2 → R3 são sequenciais (mesma entidade e migration). Q1 e Q2 independentes; Q4 pode
começar com stubs após Q0. `openapi.json` é promovido no mesmo conjunto de mudanças de
cada rota/campo (R2: 2.1.0; Q1: `/tenant`; Q2: `modules`/`permissionDetails`), nunca antes.
Cada promoção aditiva incrementa a versão menor (G33): o primeiro bloco a entrar (Q1 por
padrão) publica **2.2.0** e o seguinte **2.3.0**; o teste de contrato compara a
`info.version` servida com o arquivo. O roteiro automatizado do SC-001/E2E cria contas
pelo `operations` sem TTY: com a entrada padrão redirecionada, a senha e a confirmação
são lidas de duas linhas da entrada padrão, sem eco (G32; operations §5).

### Riscos

| Risco | Mitigação |
|---|---|
| Imprecisão de até 60 s na inatividade pela limitação de escrita | Sempre a favor da segurança; documentada (D33), testes de fronteira com intervalos ≥ 60 s; aceita na spec (FR-006/SC-002). |
| Registro de uso disputando `Versao` com revogação ou troca de sessão | Repetição limitada só quando a sessão continua ativa; disputa real preservada; testes com barreira. |
| Produto derivado com a chave antiga configurada | API não inicia, diagnóstico indica as chaves novas (sem mudança silenciosa de política). |
| Bancos locais/CI antigos após regenerar a migration | Recusados por histórico desconhecido (comportamento L2); roteiro §3 recria do zero; CI usa Testcontainers. A partir da L4, só migrations incrementais. |
| Revalidação por foco estendendo a inatividade | Confirmado na spec (FR-006, clarificação 2026-11-24): é ação do usuário, não periódica; sem polling nem timer; teto absoluto inalterado. |
| Log de negação vazar dado de sessão ou virar ruído | Campos fechados (motivo, `TraceId`, `IdOperacao`), nível `Information`, teste negativo de conteúdo (D37). |
| Duas abas substituindo a sessão uma da outra na nova entrada | 409 resolvido por uma revalidação de `/me`, sem reenviar login (D38); E2E com duas abas. |
| Conteúdo protegido no DOM durante o diálogo | `hidden` + `inert` (invisível, não focável, fora da árvore de acessibilidade); E2E verifica ausência de texto visível/acessível; dado continua só em memória da aba, como antes. |
| Garantia "gravação não reenviada" sem gravação real na interface L3 | Teste de componente bloqueante com gravação sintética; E2E prova que só leituras são repetidas; revalidar com o primeiro módulo de negócio que tiver gravação. |
| `<dialog>`/`inert` em navegador fora do suporte | Fora da matriz suportada (Chrome/Edge/Firefox atuais têm suporte nativo). |
| TanStack Query repetindo leituras/gravações ou revalidando por conta própria (contra FR-004/D36) | Configuração fixa do `QueryClient` (sem retry, sem refetch no foco/reconexão/intervalo, sem persistência) coberta por teste de componente; revalidação só pelo provedor; plugin ESLint da Query (ADR 0006). |
| Hook de commit quebrando `npm ci` no CI ou na imagem | `HUSKY=0` no `frontend-ci.yml` e no estágio Node do `Dockerfile.api`; hook é conveniência, CI é a garantia (ADR 0006 §5). |

## Complexity Tracking

| Item | Por que é necessário | Alternativa mais simples rejeitada porque |
|---|---|---|
| Registro de uso com limitação de 1 escrita/min e repetição de revogações (L2.1) | Renovar a inatividade sem gravar a cada requisição nem quebrar revogações (FR-006) | Gravar sempre: dobra escritas e gera conflitos de `Versao` entre requisições paralelas e com revogações; sliding do handler: não respeita teto nem "negada não renova" |
| Regenerar a migration inicial (L2.1 e L3) | Clarificação de 2026-11-06: esquema por uma migration inicial única, sem dados publicados | Migration incremental: cria caminho de upgrade e backfill para estado inexistente |
| Dois projetos novos (`Platform.Modules`, `App.Composition`) (L3) | Composição única compartilhada pelos dois hosts (FR-017/019) | Lista em cada host: divergência silenciosa entre API e operador |
| Imagem `operations` em base `aspnet` (L3) | `Platform.Modules` referencia o framework ASP.NET Core | Separar declaração e HTTP com duas listas: mais projetos e dois pontos de edição |
| Árvore protegida mantida montada sob `hidden` + `inert` (L3) | Preservar todo o estado da aba sem serializar nem gravar no navegador (FR-004) | Desmontar e guardar store global: perde estado local; biblioteca de estado: não resolve estado local e adiciona dependência |

O item "marcador em `sessionStorage`" do plano anterior foi **removido** (D36).
Exceções registradas da L2 permanecem (data-model §3). A L2.1 e a L3 não acrescentam
exceção de nomes ou identificadores. Tasks geradas em 2026-11-24 (T135–T219, Phases
19–29, preservando o histórico L1/L2); G37 (2026-11-26) acrescentou T220–T225. L2.1
concluída em 2026-11-25; L3 implementada até a Phase 28 em 2026-11-29; próximo passo:
aceite final da Phase 29 (T218 com CI verde no PR para `main` e T219 manual).

---

# Plano L4 — publicação e recuperação (US7)

**Date**: 2026-12-01 | **Spec**: [spec.md](spec.md), “Recorte vigente L4/I4” e clarificações
de 2026-12-01 | **Base**: `main` em `6776afb` (L3 entregue: Backend CI e Frontend CI verdes,
SC-001 e SC-004 aceitos).
**Input**: planejar somente a L4/I4 (US7), sem reabrir L1–L3; atenção a (1) migration sem
`CREATEROLE`, com o grupo e o login do agendador criados por passo privilegiado antes dela no
banco já publicado, e (2) backup de PostgreSQL **dentro de Compose** no Dokploy.
**Status**: plano e design (research [D40–D51](research.md#revisão-l4--2026-12-01),
[data-model §10](data-model.md#10-l4--publicação-recuperação-e-primeira-migration-incremental),
[operations §10](contracts/operations.md#10-l4--publicação-recuperação-e-agendador),
[quickstart §13–§18](quickstart.md#l4--publicação-e-recuperação-roteiro-de-validação)); tarefas
T227–T268, Phases 30–35 de [tasks.md](tasks.md). **L4 concluída na homologação** (2026-12-08):
v1 `sha-50430717bff0` (Phase 31, PR #13) publicada em A e B com cópias e ensaios de restauração
(Phase 32, PR #14); v2 `sha-ac449938286a` com a migration incremental e o agendador (Phase 33,
PR #15); A e B atualizados para a v2 com os dois caminhos de recuperação e a limpeza semanal
agendada (Phase 34, PR #16); aceite SC-007 e SC-008 registrado no checkpoint da Phase 35. Antes
da produção de um produto derivado, a execução do SC-007 deve ser repetida por operador que não
escreveu os guias, sem assistência.

## Summary (L4)

Publicar a fundação no ambiente de **homologação** (`a.hml.<domínio>`, `b.hml.<domínio>`) em
Dokploy/VPS e provar que cada empresa pode ser atualizada e recuperada sozinha. Duas versões
publicadas:

1. **v1 — versão publicável** (sem mudar regra de negócio): imagens construídas e publicadas
   pelo CI no GHCR privado com tag do commit; Compose de publicação só com `image:`; imagem
   PostgreSQL com o init e os scripts privilegiados; HSTS e `X-Robots-Tag` emitidos pela API;
   versão no log de inicialização; proxy confiável por CIDR; comandos `sessao revogar-todas` e
   `acesso revisar` para liberar uma empresa restaurada. A migration inicial é **regenerada pela
   última vez** (tipos de operação novos) e **congelada** por teste. Publicada com dados
   sintéticos em A e B, com cópias diárias/semanais no R2 (backup nativo de Compose do Dokploy,
   bucket e chave por empresa), avisos de falha no Telegram e **ensaio de restauração** de A e
   de B em destino separado, com validação do marcador antes de promover a cópia.
2. **v2 — primeira migration incremental** `PermissoesAgendadorSessoes`: grupo
   `<banco>_agendador` com acesso só a limpar sessões e registrar a execução, coluna
   `PapelExecutor` no histórico. O grupo e o login são criados por
   `bps-preparar-agendador.sh` como superusuário **dentro do container PostgreSQL da empresa,
   antes da migration** (o owner é `NOCREATEROLE`). Atualização empresa a empresa, com pausa
   curta e cópia pré-atualização, exercitando os dois caminhos de falha do FR-032. Depois,
   `sessao limpar` semanal pelo Schedule Job do Dokploy num container `agendador` com login
   exclusivo, com aviso de falha.

## Technical Context (L4)

**Language/Version**: inalterados (C# 14/.NET 10.0.16, SDK 10.0.405 desde G46; TypeScript 6.0.3/Node
26.13.1; PostgreSQL 18.7). Scripts privilegiados em Bash (imagem `postgres:18.7`).

**Primary Dependencies**: **nenhum pacote NuGet ou npm novo**. Aviso do agendador por
`HttpClient` do framework. Infraestrutura externa: Dokploy **v0.31.7** (mínimo v0.31.6, login no
registro antes do deploy de Compose), Traefik do Dokploy, Let's Encrypt, Cloudflare R2, GitHub
Container Registry, Telegram Bot API. CI sem action nova (`docker login/build/push`).

**Storage**: v1 — regeneração final da migration inicial (CHECK de `TipoOperacao` com
`RevogarTodasSessoes` e `RevisarAcesso`) e congelamento por hash do script SQL. v2 — migration
incremental (grupo do agendador, `PapelExecutor`). Cópia lógica `pg_dump -Fc --no-acl --no-owner`
gzip por banco no R2; key ring e certificado de proteção de dados fora da cópia.

**Testing**: TDD nas fases de código (31 e 33): unidade/contrato/integração com PostgreSQL real
(cabeçalhos, log de versão, comandos novos, congelamento, atualização da versão publicada com
dados, falha sem o grupo, papel agendador, privilégios no banco, aviso de falha com servidor
HTTP falso) e `infra/scripts/verificar-restauracao.sh` no Backend CI. Fases operacionais (32 e
34): evidências manuais do quickstart §15–§17, registradas nos checkpoints.

**Target Platform**: VPS Linux com Dokploy; um Compose “Raw” por empresa com Isolated
Deployments; mais dois Compose temporários de ensaio.

**Project Type**: inalterado; sem projeto .NET novo. Novos: `infra/dokploy/`,
`infra/docker/Dockerfile.postgres` e scripts, `docs/operacao/`, workflow
`publicacao-imagens.yml`.

**Performance Goals**: RPO 24 h; RTO 4 h medido nos ensaios; pausa por empresa registrada,
sem meta (FR-032); `mem_limit` 512m (api) e 384m (postgres).

**Constraints**: nada compila na VPS; nenhum segredo em arquivo versionado, imagem, log ou
aviso; owner sem `CREATEROLE`; restauração nunca direta no banco em uso; nenhuma chave alcança
a cópia de outra empresa; nenhuma resposta anônima revela versão.

**Scale/Scope**: 2 empresas + 2 ensaios; 4 imagens; 2 comandos novos; 1 coluna; 1 grupo; 4
scripts privilegiados; 3 rotinas de cópia e 1 job por empresa; 2 guias novos e ADR 0008.

## Constitution Check (L4)

| Princípio | Pré / pós | Evidência / gate |
|---|---|---|
| I. Arquitetura modular | PASS / PASS | Comandos novos em Application (casos de uso) + Infrastructure; papel do executor decidido no verificador; sem regra na API para publicação além de cabeçalhos. |
| II. Contratos explícitos | PASS / PASS | operations §10 (cabeçalhos, comandos, papel, scripts); `openapi.json` inalterado (sem rota nova). |
| III. Stack | PASS / PASS | Sem dependência nova; Dokploy/Traefik/PostgreSQL são a stack prescrita. |
| IV. Isolamento | PASS / PASS | Compose, rede isolada, bucket, token, Destination, job e login do agendador por empresa; restauração valida marcador antes de promover; impressão da outra empresa igual antes/depois; migrations e cópias identificam a instalação. |
| V. API | PASS / PASS | Cabeçalhos testados em todas as superfícies; nenhuma resposta expõe versão. |
| VI. Segurança | PASS cond. S0 / PASS cond. S0 | HTTPS + HSTS; owner sem `CREATEROLE`; agendador sem acesso a contas/permissões (verificador + GRANTs); backup com owner, não superusuário; superusuário só nos scripts privilegiados dentro do container; aviso sem segredo (provado na falha provocada); `.env` do Dokploy em texto plano no host (acesso restrito ao mantenedor, registrado como risco). S0: egress HTTP do host operacional (G43). |
| VII. Qualidade | PASS / PASS | Migration validada em banco novo **e na atualização da versão publicada** (primeira vez que se aplica, FR-015); falha da migration testada; congelamento testado; restauração testada no CI com o comando real do Dokploy. |
| VIII. Infraestrutura | PASS / PASS | Compose de publicação versionado sem segredos; health checks; cópia externa por banco; RPO/RTO/retenção/responsável definidos; restauração testada antes da v2 e com periodicidade; plano de recuperação de deploy que não presume reverter imagem. |
| IX. Manutenibilidade | PASS / PASS | Nomes em Português Técnico (`PapelExecutor`, `RevogarTodasSessoes`, `RevisarAcesso`, `bps-promover-restauracao.sh`); pastas `infra/dokploy/`, `docs/operacao/` fora da lista fechada de código; ADR 0008. |
| X. Evolução | PASS cond. S0 / PASS cond. S0 | Serviços externos novos (GHCR, R2, Telegram) com necessidade e alternativas em D41/D48/D51; mudanças na L1–L3 entregue explicitadas no gate S0. |

### Gates S0 — L4 (bloqueiam a Phase 31)

1. **ADR 0008** “Publicação e recuperação no Dokploy” aceita pelo mantenedor (D40–D51).
2. **G41** — última regeneração da migration inicial na v1 (tipos `RevogarTodasSessoes` e
   `RevisarAcesso`), antes da primeira publicação; a primeira incremental continua sendo a do
   agendador (FR-015).
3. **G42** — CIs como workflows reutilizáveis chamados por `publicacao-imagens.yml`, sem o
   gatilho `push: main` próprio.
4. **G43** — aviso de falha da limpeza agendada enviado pelo próprio host operacional ao
   Telegram (egress HTTP só no container `agendador`); canal do mantenedor = Telegram.
5. **G44** — `CabecalhosEncaminhados:ProxiesConfiaveis` aceita CIDR.
6. **G45** — `acesso revisar` imprime email e nome no terminal do operador (exceção à §5).
7. **Recursos externos** (quickstart §13) disponíveis antes da Phase 32 (não bloqueiam a 31).

Não há violação constitucional aceita no design.

## Project Structure (L4, delta)

```text
.github/workflows/
├── backend-ci.yml / frontend-ci.yml   # + workflow_call; − push: main (G42); backend-ci + verificar-restauracao
└── publicacao-imagens.yml             # NOVO: chama os dois CIs; build/push das 4 imagens sha-<12>
infra/
├── dokploy/
│   ├── compose.publicacao.yaml        # NOVO: só image:, sem ports/bind mount; postgres, api, agendador (v2), migrations, operations
│   └── .env.publicacao.example        # NOVO: nomes das variáveis, valores fictícios
├── docker/
│   ├── Dockerfile.postgres            # NOVO: postgres:18.7 + init-db.sh + scripts bps-*
│   ├── init-db.sh                     # v2: chama o trecho do agendador em instalação nova
│   ├── bps-preparar-agendador.sh      # NOVO (v1 na imagem; usado na v2)
│   ├── bps-preparar-restauracao.sh / bps-promover-restauracao.sh / bps-impressao-banco.sh  # NOVOS
│   ├── bps-reaplicar-privilegios.sql  # NOVO: GRANTs da cadeia de migrations da versão
│   └── Dockerfile.api/.migrations/.operations   # ARG VERSAO_IMAGEM → ENV Publicacao__VersaoImagem
└── scripts/verificar-restauracao.sh   # NOVO: prova cópia → recusa → promoção → privilégios (CI)
backend/src/
├── Platform.Domain/Access/            # TipoOperacaoAcesso (+2, v1); PapelExecutorOperacao (v2)
├── Platform.Application/
│   ├── Access/Operations/             # CasoUsoRevogarTodasSessoes, CasoUsoRevisarAcesso (v1); papel no verificador e
│   │                                  #   restrição do agendador (v2); IAvisoFalhaAgendador (porta, v2)
│   └── Configuration/                 # OpcoesPublicacao (NaoIndexar, VersaoImagem); OpcoesAvisoFalha (v2)
├── Platform.Infrastructure/           # repositórios dos comandos; VerificadorAutorizacaoOperador com papel; migration
│                                      #   inicial regenerada (v1); PermissoesAgendadorSessoes (v2)
├── App.Api/                           # MiddlewareCabecalhosSeguranca (HSTS, X-Robots-Tag); CIDR em ConfiguracaoLimiteLogin;
│                                      #   log AplicacaoIniciada
└── Platform.Operations/               # comandos novos; AvisoFalhaTelegram (v2); log AplicacaoIniciada
backend/tests/                         # testes das Phases 31 e 33; MigracaoInicialCongelada.sha256
docs/
├── adr/0008-publicacao-e-recuperacao-no-dokploy.md   # NOVO (gate S0)
└── operacao/                          # NOVO: preparacao-ambiente.md (já escrito), publicacao.md, recuperacao.md,
                                       #   ensaios-restauracao.md
```

**Structure Decision**: nenhuma pasta nova em `backend/src|tests` ou `frontend/` (a lista
fechada de G40 não muda). Comandos novos seguem o padrão dos casos de uso de operação da L2.
Os scripts privilegiados vivem na imagem `bps-postgres` porque o Compose de publicação não tem
acesso ao repositório (D40) e precisam existir **na versão que estiver rodando** (v1 já traz o
do agendador, D43). `docs/operacao/` guarda os guias do SC-007 e o registro de ensaios.

## Phase 0 — pesquisa e decisões (L4)

| Decisão | Tema |
|---|---|
| D40 | Topologia: Compose Raw por empresa, Isolated Deployments, Domains com HTTPS, comandos pontuais por SSH |
| D41 | Imagens validadas no CI (`workflow_call`), GHCR privado, tag `sha-<12>`, versão só no log |
| D42 | Migrations com `--no-build` na imagem pronta (bundle adiado) |
| D43 | Grupo/login do agendador por passo privilegiado no container PostgreSQL antes da migration |
| D44 | HSTS e `X-Robots-Tag` pela API |
| D45 | Rede isolada + proxy confiável por CIDR (limite de login por cliente) |
| D46 | Atualização por empresa com pausa curta; recuperação (a) migration falha e (b) falha após a migration |
| D47 | `sessao revogar-todas` e `acesso revisar` (v1) |
| D48 | Backup nativo de Compose do Dokploy para R2: bucket/token/Destination por empresa, 3 rotinas, ciclo de vida |
| D49 | Restauração em banco de preparo, validação do marcador, promoção e reaplicação de privilégios; ensaio em Compose separado |
| D50 | Schedule Job de Compose no serviço `agendador` ocioso |
| D51 | Avisos no Telegram: nativo do Dokploy para cópias; pelo host operacional para a limpeza |

Sem `NEEDS CLARIFICATION`. Itens “verificar” do Dokploy/R2/GHCR são conferidos na Phase 32.

## Phase 1 — design e contratos (L4)

1. **Imagens e CI** (D41, D42): `ARG VERSAO_IMAGEM` nos quatro Dockerfiles; `Dockerfile.postgres`;
   `publicacao-imagens.yml` com `needs: [backend, frontend]`; `workflow_call` nos CIs.
2. **API** (D44, D45, operations §10.1–§10.2): `OpcoesPublicacao` (`NaoIndexar` estrito,
   `VersaoImagem`); cabeçalhos no middleware existente; CIDR em `ProxiesConfiaveis`; log
   `AplicacaoIniciada` (API, factory de design e host).
3. **Comandos de liberação** (D47, operations §10.3, data-model §10.2): casos de uso, saída,
   `INSTALACAO_ATIVA`/`SESSOES_NAO_REVOGADAS`; regeneração final da migration inicial (G41) e
   teste de congelamento (data-model §10.6).
4. **Publicação** (D40): `compose.publicacao.yaml` + `.env.publicacao.example`; validação por
   `docker compose config` no CI; guia `docs/operacao/publicacao.md`.
5. **Recuperação** (D48, D49): scripts `bps-*`, `verificar-restauracao.sh` no CI; guia
   `docs/operacao/recuperacao.md` com NFR-009 (valores, responsável, periodicidade) e registro de
   ensaios.
6. **Agendador** (v2; D43, D50, D51, data-model §10.3–§10.5, operations §10.4):
   `bps-preparar-agendador.sh` (já na v1), migration `PermissoesAgendadorSessoes`, papel no
   verificador, `PapelExecutor`, serviço `agendador`, aviso Telegram.
7. **Documentação**: ADR 0008; README (publicação, recuperação, guias); quickstart §13–§18.

### Aceite e ordem de execução (L4)

**Rastreabilidade**

| Requisito | Evidência exigida |
|---|---|
| FR-029, NFR-012 (HSTS), FR-030 | Testes de cabeçalho e de log; publicação de A/B com redirecionamento, HSTS, `noindex`, certificado, versão pela tag e pelo log, saúde, reinício sem perda (quickstart §15). |
| FR-031, SC-007 | Ensaios de A e de B (quickstart §16) com marcador validado, recusa de alvo errado, ponto de recuperação comprovado, outra empresa intacta, liberação revogar → revisar → reativar auditada; `verificar-restauracao.sh` verde. |
| FR-032 | Caminho (a) em B e (b) em A na atualização v1 → v2 (quickstart §17), com pausa registrada. |
| FR-015 | Testes de atualização da versão publicada (data-model §10.6) e atualização real de A e B na ordem da spec. |
| FR-033 (agendador) | Testes de papel e privilégios; job semanal com `PapelExecutor=Agendador`; login do agendador negado fora da limpeza. |
| NFR-009 | Valores no guia; rotinas 7+4 (+3 pré-atualização); ciclo de vida do R2; dois avisos provocados que chegam sem segredo. |
| SC-008 | README, `docs/operacao/` e ADR 0008 cobrem publicação e recuperação de FR-024. |
| Regressão SC-001–SC-006, SC-009 | CIs verdes nos PRs das Phases 31 e 33 (inclusive E2E e SC-004). |

**Blocos**

| Bloco | Phase | Depende de | Resultado verificável | Branch → PR |
|---|---|---|---|---|
| **S0 — decisões L4** | 30 | este plano | ADR 0008 e G41–G45 aceitas; recursos externos solicitados | `docs/l4-spec` → `main` (junto com o plano L4) |
| **P1 — versão publicável (v1)** | 31 | S0 (itens 1–6) | Testes primeiro; cabeçalhos, log, CIDR, comandos de liberação, migration inicial regenerada e congelada, imagens/Compose/scripts, CI de imagens, guias; CIs verdes; imagens `sha-…` publicadas | `feat/l4-p1-versao-publicavel` → `main` |
| **P2 — primeira publicação, cópias e ensaios** | 32 | P1 na `main`; S0 item 7 | A e B no ar (§15), cópias e aviso de falha de cópia, ensaios de A e B (§16); itens “verificar” conferidos; guias corrigidos | `docs/l4-p2-publicacao` → `main` |
| **P3 — migration incremental e agendador (v2)** | 33 | P1 (pode correr em paralelo à P2) | Testes primeiro; migration `PermissoesAgendadorSessoes` validada em banco novo e na atualização; papel agendador; aviso; serviço `agendador`; CIs verdes; imagens v2 | `feat/l4-p3-agendador` → `main` |
| **P4 — atualização publicada e agendamento** | 34 | P2 concluída e P3 na `main` | Ensaio pré-migration, (a) em B, (b) em A, A/B na v2, jobs semanais, aviso de falha da limpeza (§17) | `docs/l4-p4-atualizacao` → `main` |
| **P5 — polish e aceite L4** | 35 | P4 | README, SC-008, registro SC-007 com tempos e assistência, status do plano | `docs/l4-aceite` → `main` |

As fases de código (31, 33) partem da `main` e abrem PR para a `main` — os CIs só rodam
nesse alvo, e a imagem publicada precisa vir da `main` (FR-030). Não há branch integradora
na L4. Cada fase: testes primeiro (TDD), aceite completo, checkpoint em tasks.md e **nenhum
commit sem aprovação do mantenedor**. A P3 pode ser desenvolvida em paralelo à P2 (parte da
`main` com a P1); o que a spec exige é que a v1 esteja publicada com dados e copiada antes de
aplicar a v2 (FR-015), por isso a P4 só começa com P2 e P3 concluídas. A P3 **não regenera** a
migration inicial: o teste de congelamento da P1 falharia.

### Riscos (L4)

| Risco | Mitigação |
|---|---|
| Restauração do Dokploy sobrescreve com `--clean` o banco indicado | Sempre `<banco>_restauracao`; promoção só após validar o marcador (D49); guia destaca o campo. |
| Cópia sem ACL/dono restaura sem privilégios | `bps-reaplicar-privilegios.sql` na promoção; CI compara com banco recém-migrado. |
| Lista de GRANTs do script divergir das migrations | Mesmo teste do CI; a Phase 33 atualiza os dois no mesmo PR. |
| Token do R2 sem permissão de apagar → retenção falha | Verificar list/delete na Phase 32; ciclo de vida do R2 como segunda barreira. |
| Segredo no texto da notificação de backup | Falha provocada conferida; canal privado; v0.31.7 omite credenciais S3 nos logs; se vazar, trocar o token e reavaliar o canal. |
| Job agendado sem aviso quando o container `agendador` não existe | `restart: unless-stopped`; conferência do serviço em cada deploy; serviço externo de “dead man’s switch” avaliado para produção (D51). |
| `.env` do Dokploy em texto plano no host | Acesso SSH/painel só do mantenedor; segredos também no registro fora da VPS para rotação; produto derivado avalia o Secrets Provider. |
| Sub-rede da rede isolada mudar e o limite de login voltar a ser global | Verificação do limite por cliente após cada deploy (quickstart §15); sub-rede registrada. |
| Imagem de migrations grande (SDK) | Baixada uma vez por versão; bundle reavaliado depois (D42). |
| Regenerar a migration inicial na v1 invalidar bancos locais | Mesmo procedimento da L2.1/L3 (recriar pela §3); é a última vez, garantida pelo teste de congelamento. |
| Credenciais reais em evidências | Checkpoints e `ensaios-restauracao.md` só com nomes, tags, tempos e códigos; Gitleaks no CI. |

## Complexity Tracking (L4)

| Item | Por que é necessário | Alternativa mais simples rejeitada porque |
|---|---|---|
| Imagem `bps-postgres` própria | O Compose de publicação não tem os arquivos do repositório; init e scripts privilegiados precisam estar na versão em execução | Bind mount do `init-db.sh` (não existe no Compose Raw); colar scripts no terminal (sem versão nem teste) |
| Banco de preparo + promoção na restauração | A restauração do Dokploy sobrescreve sem validar o alvo | Restaurar direto no destino: dados apagados antes de saber se a cópia é da empresa certa |
| Serviço `agendador` sempre ativo | Schedule Job de Compose só faz `docker exec` em container rodando | Job “Server” com `docker compose run`: expõe o socket Docker e mistura credenciais |
| Aviso de falha dentro do host operacional | O Dokploy não notifica job com falha | `curl` na imagem ou serviço externo: amplia a imagem ou acrescenta terceiro |
| Última regeneração da migration inicial na v1 | Recuperação (b) do FR-032 volta à v1, que precisa dos comandos de liberação | Tipos novos só na v2: a volta à v1 ficaria sem `revogar-todas`/`revisar` |
