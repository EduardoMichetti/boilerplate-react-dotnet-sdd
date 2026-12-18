# ADR 0006: Stack de crescimento do frontend

**Data**: 2026-11-25
**Status**: aceita (2026-11-26, mantenedor — G37 em
[tasks.md](../../specs/001-fullstack-foundation/tasks.md)). Pontos escolhidos antes, em
2026-11-25: TanStack Query entra na L3; gerador de tipos OpenAPI adiado.
**Revisão**: 2026-12-17 — **Revisão L5** (guia de consultas, tipos gerados, Base UI,
tabela de estado, formulários), status próprio na seção
[Revisão L5 (2026-12)](#revisão-l5-2026-12).
**Contexto**: [ADR 0004](0004-interface-servida-pela-api.md) (§3 stack, §4 CSP, §5 D35),
[ADR 0007](0007-casca-autenticada-e-modulos-no-frontend.md),
[research D24, D25, D35 e D36](../../specs/001-fullstack-foundation/research.md#revisão-l3--2026-11-23),
[tasks.md — G36](../../specs/001-fullstack-foundation/tasks.md).

## Contexto

A L3 aprovou uma stack mínima para três telas de acesso (D24): sem biblioteca de
consultas, estado global, componentes ou gerador de tipos (ADR 0004 §3). O mantenedor
pediu uma decisão pensada no **crescimento do projeto**: módulos de negócio com
listagens, cadastros, filtros e formulários em muitas telas, desenvolvidos por mais
pessoas. Sem padrão definido, cada módulo escolheria as próprias bibliotecas.

Restrições que valem para qualquer biblioteca:

- **CSP** `style-src 'self'` sem nonce (ADR 0004 §4): nenhuma biblioteca pode injetar
  `<style>` em runtime (CSS-in-JS ou CSS embutido no JS). Estilo aplicado pelo React via
  CSSOM (`elemento.style`) não é bloqueado pela CSP; a proibição da prop `style` é regra
  de lint do nosso código, não da biblioteca.
- **Nada no armazenamento do navegador** (NFR-012, D36).
- **Orçamento**: JavaScript do carregamento inicial ≤ 200 KB gzip (NFR-013); chunks sob
  demanda não contam.
- **Pins exatos com peers compatíveis**: sem `overrides` ou `--legacy-peer-deps` para
  contornar incompatibilidade.
- **Acessibilidade** WCAG 2.1 AA, pt-BR fixo.
- **Constituição X**: dependência nova só com aprovação; esta ADR é a aprovação de
  padrão, e a instalação ocorre quando indicado abaixo.

Versões conferidas no registro npm em 2026-11-25.

## Decisão

### Resumo

| Área | Decisão | Quando entra |
|---|---|---|
| Dados do servidor | TanStack Query `@tanstack/react-query` 5.108.4 | **L3** (revisa D35) |
| Tipos do contrato HTTP | Gerados a partir do OpenAPI; ferramenta escolhida no 1º módulo | 1º módulo de negócio |
| Componentes (tooltip, tabs, select, combobox, popover, menu, toast) | **Uma** biblioteca sem estilo próprio, escolhida por avaliação curta: Base UI ou React Aria Components | 1º uso de componente composto |
| Estado global de cliente | Zustand 5.1.0 | 1º caso real |
| Qualidade antes do commit | husky 9.1.7 + lint-staged 17.6.2 | **L3** |
| Testes | Vitest (mantido) | já adotado |
| Build | Vite (mantido) | já adotado |
| Formulários (validação, esquema) | **Não decidido**: avaliar no 1º módulo com formulário além do login | 1º módulo com formulário |
| Jest, Webpack, dotenv, react-select, react-toastify, openapi-fetch | Rejeitados | — |

### 1. TanStack Query para dados do servidor (L3)

Toda leitura de dados de tela usa `useQuery`/`useMutation`, com `ClienteApi` como
**transporte**. A fila de reautenticação de D35 continua no `ClienteApi`: para a Query,
uma leitura que aguarda a nova entrada é só uma promise ainda pendente.

Configuração padrão do `QueryClient` (um por aba, criado no provedor da aplicação):

- `retry: false` em consultas e mutações. A falha aparece na tela com "Tentar novamente"
  manual (ui.md §2); gravação nunca é repetida (FR-004). `ErroGravacaoNaoEnviada` chega
  à tela como erro da mutação.
- `refetchOnWindowFocus`, `refetchOnReconnect` e `refetchInterval` **desligados**. A
  revalidação no foco/visibilidade e na navegação continua orquestrada pelo provedor de
  sessão (D36), uma por vez; depois de revalidar `/me`, o provedor invalida as consultas
  ativas (`invalidateQueries`).
- Sem persistência (`persistQueryClient` vedado por D36).
- Troca de conta, "Sair" e logout por outra aba: `queryClient.clear()` junto do descarte
  de estado já previsto em D35/D36.
- Chaves de consulta começam pelo dono: `['foundation', 'context']`,
  `['<id-modulo>', …]`.

Fronteira na L3: `/tenant` e `/me` continuam no provedor de sessão, porque comandam as
transições da máquina de estados (carga, `reautenticando`, troca de conta). `/context` e
toda leitura de módulo passam pela Query. O custo é de cerca de 13 KB gzip no
carregamento inicial.

`@tanstack/eslint-plugin-query` 5.108.4 (peers ESLint 10 e TypeScript 6 compatíveis)
entra junto, com a configuração recomendada.

### 2. Tipos do contrato a partir do OpenAPI (adiado)

- **Padrão aprovado**: os tipos de requisição e resposta de cada operação são gerados a
  partir do `openapi.json` versionado (o da fundação e o `contracts/openapi.json` de cada
  módulo, ADR 0005 §6). O CI regenera os tipos e falha se houver diferença. Gera-se
  **só tipos**; as chamadas continuam pelo `ClienteApi`.
- **Por que adiado**: o `openapi-typescript` 7.13.0 (último) declara peer
  `typescript ^5.x`, e o `npm install` com TypeScript 6.0.3 falha (ERESOLVE). Forçar o
  peer com `overrides` está fora das regras desta ADR.
- **Na L3**: os tipos das operações da fundação ficam escritos à mão em um único
  arquivo de `src/api/`, com a versão do contrato no comentário de cabeçalho;
  divergências são pegas pelos E2E contra a API real e pelos testes de contrato do
  backend.
- **No 1º módulo**: usar `openapi-typescript` se já aceitar TypeScript 6; senão, avaliar
  `@hey-api/openapi-ts` (0.99.0 em 2026-11-25, aceita TypeScript 6, mas ainda na linha
  0.x).

### 3. Uma biblioteca de componentes sem estilo próprio

- Componentes compostos (tooltip, tabs, select, combobox/select com busca, popover,
  menu, toast) vêm de **uma única** biblioteca *headless* (comportamento, teclado e ARIA
  prontos; visual pelo Tailwind). É proibido misturar bibliotecas de componentes.
- **Candidatos**: Base UI (`@base-ui/react` 1.9.0) e React Aria Components 1.22.1.
  Ambos têm combobox, toast e os demais componentes listados.
- **Avaliação curta** no primeiro módulo que precisar de componente composto, com três
  critérios bloqueantes: (a) nenhuma injeção de `<style>` em runtime (E2E sem mensagem de
  CSP no console); (b) acréscimo ao orçamento medido pelo `verificar-orcamento`, com o
  componente no chunk do módulo quando possível; (c) axe sem violação séria/crítica e
  teclado conforme o padrão WAI-ARIA do componente. O resultado vira revisão desta ADR.
- O diálogo de nova entrada continua sendo o `<dialog>` nativo (ADR 0004 §5).
- **Padrão de kit visual**: componentes do produto ficam em código próprio (por exemplo
  `src/components/ui/`), compostos sobre a biblioteca escolhida e o Tailwind, no estilo
  "código copiado para o projeto", sem pacote de UI kit.

### 4. Zustand para estado global de cliente (primeiro caso real)

- Com dados do servidor na Query e a sessão no provedor (Context), sobra pouco estado
  global de cliente (preferências de interface da aba, rascunho compartilhado entre telas
  de um módulo). Quando surgir, usa-se Zustand 5.1.0, para que cada módulo não escolha
  uma biblioteca diferente.
- Store **por módulo**, dentro da pasta do módulo; store compartilhada entre módulos só
  pela parte pública do módulo dono (ADR 0007 §4).
- Middleware `persist` proibido (D36). Descarte de estado na troca de conta e no "Sair"
  vale para as stores.
- Proibido usar a store como cache de dados do servidor (papel da Query).

### 5. husky + lint-staged (L3)

- Hook `pre-commit` roda `lint-staged` sobre os arquivos em stage de `frontend/`:
  `prettier --write` e `eslint --fix`. Comandos lentos (tipos, testes, build) ficam
  no CI.
- É **conveniência**, não controle: o CI continua bloqueante e a garantia oficial
  (`--no-verify` pula o hook). O backend fica fora do hook (`dotnet format` continua só
  no CI).
- Como o `package.json` está em `frontend/` e o `.git` na raiz, o script `prepare`
  instala os hooks apontando para a raiz. `HUSKY=0` no CI e no estágio Node do
  `Dockerfile.api`, para que `npm ci` não tente instalar hooks fora de um clone.
- lint-staged 17.6.2 exige Node ≥ 22.22.1 (compatível com Node 26.13.1).

### 6. Mantidos

- **Vitest** (com jsdom e Testing Library): mesma configuração e pipeline do Vite, API
  compatível com Jest (`describe`/`it`/`expect`).
- **Vite**: carrega chunks sob demanda por módulo (ADR 0007), que é o que mantém o
  orçamento inicial estável com o crescimento.

## Alternativas consideradas

- **Jest**: duplicaria configuração (Babel ou `ts-jest`, ESM e a constante
  `__ID_BUILD__`) sem ganho sobre o Vitest. Rejeitado.
- **Webpack**: o Vite já separa chunks por módulo. Module Federation (microfrontends com
  deploy separado) contraria a composição em compilação (FR-018, ADR 0005). Rejeitado.
- **dotenv**: o mesmo bundle serve todas as instalações; configuração por cliente vem de
  `GET /api/v1/tenant` em runtime (ADR 0004 §2). Variáveis no build quebrariam esse
  modelo, e o Vite já lê `.env` sem `dotenv` se algum dia for preciso. Rejeitado.
- **react-select** (5.10.2): depende de Emotion (`@emotion/react`), que injeta `<style>`
  em runtime, bloqueado pela CSP sem nonce. O combobox virá da biblioteca do §3.
  Rejeitado.
- **react-toastify** (11.2.0): o ponto de entrada padrão injeta `<style>` em runtime
  (bloqueado pela CSP). O ponto de entrada `unstyled` funciona, mas seria uma segunda
  biblioteca de componentes; o toast virá da biblioteca do §3. Rejeitado.
- **Radix Primitives**: não tem combobox, necessário para substituir o react-select.
  Rejeitado como escolha da §3 (era a recomendação inicial).
- **openapi-fetch**: duplicaria o `ClienteApi`, que tem a fila de reautenticação
  (D35). Rejeitado.
- **Forçar o peer do `openapi-typescript` com `overrides`**: fura a regra de peers
  compatíveis. Rejeitado (ver §2).
- **Manter D35 sem TanStack Query**: cada módulo reimplementaria cache, carregamento,
  invalidação e paginação. Rejeitado pelo mantenedor em 2026-11-25.

## Consequências

- D35 é revisado: a alternativa "TanStack Query" deixa de ser rejeitada. Os argumentos
  originais (estado local, retry e refetch) são tratados pela configuração do §1; o
  estado local continua preservado pela árvore montada.
- O carregamento inicial cresce em cerca de 13 KB gzip (Query). A biblioteca de
  componentes e o Zustand não entram na L3.
- A ADR 0004 §3 ("sem biblioteca de estado, consultas ou modal") passa a apontar para
  esta ADR.
- O pin TypeScript 6.0.3 agora também segura o gerador de tipos; quando o
  `typescript-eslint` aceitar TypeScript 7, reavaliar os dois juntos.
- Mais dependências para acompanhar a cada auditoria de versões (como a G36).

## Impacto nos artefatos (ao aceitar)

Aplicado em 2026-11-26 (G37): revisões de D24 e D35 em `research.md`, `plan.md`,
tarefas T220, T222 e T223 e ajustes de T182, T201, T203, T204 e T214 em `tasks.md`,
ADR 0004 §3.

- `research.md`: revisão de D24 (novos pins) e D35 (Query sobre o `ClienteApi`).
- `plan.md`: stack do frontend, tabela de pins e a frase "Sem cliente HTTP, UI kit, …".
- `tasks.md`: decisão nova; tarefas na Q4 para o `QueryClient` e a migração de
  `/context`, para husky + lint-staged (com `HUSKY=0` no CI e no `Dockerfile.api`) e para
  o arquivo de tipos manuais; revisão dos testes de componente de D35 com a Query.
- ADR 0004 §3 e alternativas: referência a esta ADR.

## Verificação

- Testes de componente: leitura negada por 401 fica pendente na Query e conclui após a
  nova entrada pela mesma conta; mutação negada falha com `ErroGravacaoNaoEnviada` e não
  é repetida; troca de conta limpa o cache; nenhum refetch automático no foco.
- `npm audit` e orçamento bloqueantes no CI com as novas dependências.
- Hook: commit com arquivo mal formatado em `frontend/` é corrigido pelo lint-staged;
  `npm ci` com `HUSKY=0` não falha no CI nem no build da imagem.

## Revisão L5 (2026-12)

**Status**: aceita (2026-12-17, mantenedor, gate T0 — T274 de
[tasks.md da 002](../../specs/002-administracao-contas-interface/tasks.md)).
**Origem**: FR-071–FR-075 da [spec da 002](../../specs/002-administracao-contas-interface/spec.md);
research [D52–D56](../../specs/002-administracao-contas-interface/research.md#revisão-l5--2026-12-15);
dependências aprovadas pelo mantenedor em 2026-12-15. Versões conferidas no registro npm em
2026-12-15.
**Substitui** no texto acima: o §2 inteiro ("adiado"), a linha "Componentes" e a linha
"Formulários" do Resumo e o critério (c) pendente do §3. As demais decisões permanecem.

### Contexto

A L5 é o primeiro recorte com telas de cadastro e listagem (contas, minha conta, troca de
senha): o contrato passa de 8 para 23 operações, aparecem formulários com erros por campo do
servidor, um menu de ações por item e avisos de sucesso. Os pontos que esta ADR deixou para
"o primeiro módulo" chegaram.

### §1 revisado — Guia de consultas (D53)

Vale para toda leitura de dados do servidor, a partir das contas:

- **Fábrica de chaves por recurso**, no arquivo `consultas*.ts` do dono, começando pelo dono
  e em níveis: `todas` → `listas()` → `lista(filtros)` → `detalhes()` → `detalhe(id)`
  (por exemplo `['foundation', 'accounts', 'lista', filtros]`). `filtros` é objeto já
  normalizado; chave nunca contém identidade do usuário. Lint impede chave literal fora dos
  arquivos de consultas.
- **Opções reutilizáveis** com `queryOptions(...)` exportadas pelo arquivo de consultas; o
  mesmo objeto serve a `useQuery`, `prefetchQuery` e `setQueryData`.
- **Seletores puros** (`select`) em arquivo próprio, com teste unitário sem renderização.
- **Paginação sem piscar**: `placeholderData: keepPreviousData`, página anterior esmaecida
  com `aria-busy`.
- **Mutações**: no sucesso, `setQueryData` do `detalhe(id)` com o recurso devolvido e
  `invalidateQueries` só de `listas()` (nunca `todas`, nunca sem chave); 409 invalida o
  `detalhe(id)`. Sem atualização otimista, exceto a preferência de tema.
- Continuam `retry: false`, sem refetch automático e sem persistência.

### §2 revisado — Tipos gerados por script próprio (D52)

- `frontend/scripts/gerar-tipos-contrato.mjs`, só com módulos nativos do Node, lê o
  `openapi.json` da fundação e escreve `src/api/contrato.gen.ts` (um `export type` por
  esquema, cabeçalho com a versão e "arquivo gerado: não editar"). Suporta o subconjunto que
  o contrato usa e **falha** com o caminho do esquema em qualquer palavra-chave fora dele.
- `src/api/tipos.ts` reexporta os gerados e mantém só apelidos e derivados; nenhum outro
  arquivo importa `contrato.gen.ts` direto.
- `npm run tipos:gerar` grava; `npm run tipos:verificar` gera em memória e falha com
  diferença, no `frontend-ci.yml`. Teste Vitest do gerador cobre cada construção e a falha.
- O script não gera cliente HTTP: o `ClienteApi` continua o único transporte.

Candidatas avaliadas em 2026-12-15:

| Candidata | Situação |
|---|---|
| `openapi-typescript` 7.13.0 | peer `typescript ^5.x`; instalar exigiria `overrides` ou `--legacy-peer-deps` (proibidos) |
| `@hey-api/openapi-ts` 0.99.0 | aceita TS 6, mas o `npm audit --audit-level=high` falha por transitivos fixados (`cross-spawn` crítica, `js-yaml` alta), corrigíveis só com `overrides`; linha 0.x |
| Tipos à mão | não acompanham 23 operações; desvio só aparece em teste de integração |
| Script próprio | ~200 linhas, sem dependência, peer nem audit; o CI acusa desvio |

**Reavaliar** quando o `openapi-typescript` estável aceitar TypeScript 6: a troca é só do
gerador; o arquivo gerado e os apelidos ficam.

### §3 revisado — Base UI 1.9.0 (D56)

Avaliação curta com os três critérios bloqueantes:

| Critério | Base UI 1.9.0 | React Aria Components 1.23.0 |
|---|---|---|
| (a) sem `<style>` em runtime | Menu, AlertDialog e Toast: nenhum. Select e ScrollArea criam `<style>` | `usePress` (todo botão) e `usePreventScroll` criam `<style>` com nonce; bloqueado sob `style-src 'self'`. **Reprova** |
| (b) orçamento (Select, Menu, diálogo, Toast) | +78,9 KiB gzip, fora do inicial | +66,5 KiB gzip |
| (c) axe e teclado WAI-ARIA | **a confirmar** no E2E das telas de contas (Phase 40, T355) | não avaliado |

- **Escolhida: `@base-ui/react` 1.9.0** (MIT), pin exato. Importação **só por subpath**
  (`@base-ui/react/menu`, `@base-ui/react/toast`); a raiz e os subpaths `select` e
  `scroll-area` vetados por `no-restricted-imports`, por causa do critério (a).
- Na L5: **Menu** (ações da conta) e **Toast** (avisos de sucesso), com o provedor do Toast
  dentro do chunk das telas novas, não na casca. Seleção de perfil e filtros usam `<select>`
  nativo; confirmações usam `<dialog>` nativo.
- Se o critério (c) falhar no E2E, o componente sai e o caso vira nativo ou kit próprio
  antes do aceite; o resultado é registrado nesta seção.

### §4 completado — Tabela de decisão de estado (D54)

| Tipo de estado | Onde fica | Regra |
|---|---|---|
| Dados do servidor | TanStack Query | nunca copiar para `useState` ou store |
| Sessão e conta autenticada | `ProvedorSessao` (Context) | a preferência de tema é dado da conta: vem de `/me` e muda por mutação |
| Tema aplicado | atributo `data-tema` no `<html>`, escrito só pelo provedor | nenhum componente lê o DOM para decidir |
| Endereço | `useSearchParams` e parâmetros de rota | lido por função de normalização testada; valor inválido vira o padrão |
| Local de tela | `useState` / TanStack Form | fica na casca da tela, acima das variantes de largura |
| Compartilhado entre telas | Zustand, store por dono | só com caso real; sem `persist` (nenhum na L5) |

### Formulários — TanStack Form e Zod (D55)

- **`@tanstack/react-form` 1.33.6** e **`zod` 4.6.7**, pins exatos em `dependencies`. Peers
  compatíveis com React 19; nenhum injeta `<style>` nem usa armazenamento do navegador;
  `npm audit` limpo.
- Esquema Zod por formulário, no arquivo da tela, com mensagens pt-BR; o TanStack Form usa o
  esquema direto (Standard Schema), sem `@tanstack/zod-form-adapter`. A validação no
  navegador complementa a do servidor e não a substitui (Constituição V).
- **`import * as z from 'zod'` obrigatório** (`import { z }` impede o tree-shaking: +91 KiB
  contra +24,3 KiB gzip), por `no-restricted-syntax`.
- Erros do servidor ligados aos campos: 400 `INPUT_INVALID` por campo; 409/422 mapeados por
  formulário para o campo certo ou para a mensagem geral. Campos de senha limpos depois de
  qualquer falha de envio.
- **Sem validação de resposta em runtime**: a confiança vem dos tipos gerados, do teste de
  contrato do backend e dos E2E.
- `FormularioEntrada` (login) fica como está. Formulário e Zod ficam só nos chunks das telas
  novas (+40,0 KiB gzip juntos), fora do orçamento inicial.

### Alternativas consideradas

`@hey-api/openapi-ts` (audit e `overrides`); esperar o `openapi-typescript` 8; manter tipos à
mão com teste de chaves (não cobre tipos nem opcionalidade). React Aria (reprovado em a);
Base UI com Select (exigiria `'unsafe-inline'` ou nonce de estilo); tudo nativo (menu com
teclado e anúncio de toast custam mais que a biblioteca prevista). React Hook Form (outro
ecossistema, mesma necessidade de validador); `zod/mini` (API menos legível, ganho fora do
inicial); Valibot (menos conhecido, sem ganho no inicial). `@lukemorales/query-key-factory`
(dependência para dez linhas).

### Consequências

Três dependências novas para acompanhar na auditoria de versões (G36), todas fora do
carregamento inicial. Um script de geração para manter, com CI que acusa desvio. Regras de
lint novas (importação do Zod, subpaths do Base UI, chaves de consulta). O pin do TypeScript
6.0.3 continua segurando a troca para o `openapi-typescript`.

### Verificação

Tarefas das Phases 36, 37 e 40 de [tasks.md da 002](../../specs/002-administracao-contas-interface/tasks.md):
`npm ci`, `npm audit --audit-level=high`, `build` e `orcamento` com as dependências novas e
JS inicial inalterado (T273); teste do gerador e `tipos:verificar` no CI (Phase 37); E2E com
escuta de CSP e axe nas telas com Menu e Toast, com o critério (c) registrado (T355). Esta
revisão não afirma que essas provas já foram executadas.
