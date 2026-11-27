# ADR 0004: Interface web servida pela API e nova entrada no próprio local

**Data**: 2026-11-25
**Status**: aceita (2026-11-25, mantenedor, gate Q0 — T172 em
[tasks.md](../../specs/001-fullstack-foundation/tasks.md)).
**Contexto**: [plano L3](../../specs/001-fullstack-foundation/plan.md),
[research D22–D26, D35, D36 e D38](../../specs/001-fullstack-foundation/research.md#revisão-l3--2026-11-23),
[operations.md §7–§8](../../specs/001-fullstack-foundation/contracts/operations.md),
[contracts/ui.md](../../specs/001-fullstack-foundation/contracts/ui.md),
[ADR 0001](0001-single-tenant-per-deploy.md), [ADR 0002](0002-sessoes-e-operacao-acesso-local.md).

## Contexto

A L2/L2.1 entregou autenticação por cookie revogável, antiforgery, `/me`, `/context` e
sessão por inatividade + teto absoluto, sem frontend. A L3 acrescenta a interface web de
acesso (FR-004, SC-001) para cada instalação dedicada (ADR 0001), com restrições da spec:

- o **mesmo bundle** serve qualquer instalação, sem variável `VITE_*` por tenant nem
  build por ambiente;
- nada é gravado no armazenamento do navegador (`localStorage`, `sessionStorage`,
  IndexedDB, cookies legíveis por script) — NFR-012;
- CSP sem `unsafe-inline`, acessibilidade WCAG 2.1 AA, pt-BR fixo — NFR-011/NFR-012;
- quando a sessão termina (inatividade, teto, revogação), o trabalho da aba **não** se
  perde e nenhuma gravação é reenviada sem ação do usuário — FR-004;
- sem login silencioso, timer de expiração, keep-alive ou requisição periódica.

## Decisão

### 1. Mesma origem: a API serve a interface (D22)

- Um estágio Node no `Dockerfile.api` executa o build do Vite e copia o resultado para
  `wwwroot/` da imagem da API. Não há serviço estático separado, Nginx ou CDN.
- A API serve arquivos estáticos e um fallback restrito `{*path:nonfile}` para
  `index.html`, registrado **depois** de todas as rotas. `/api/*`, `/openapi/*` e
  `/health*` nunca caem no fallback: caminho inexistente → 404 Problem Details
  (`NOT_FOUND`). Arquivo com extensão inexistente (chunk antigo) ou com ponto inicial
  (`/.vite/…`) → 404, para que a falha de chunk seja detectável.
- **Production** sem `index.html` ou sem `.vite/id-build.txt` não inicia (diagnóstico
  seguro, sem caminho absoluto). **Development/Testes** sem build iniciam normalmente e
  navegações recebem 404 JSON.
- Em desenvolvimento, `vite dev` encaminha `/api`, `/openapi` e `/health` à API local:
  o navegador continua vendo uma única origem, com os cookies `bps-*` de localhost.

### 2. Identidade pública do tenant e `buildId` (D23)

- `GET /api/v1/tenant`: anônima, sem `X-Tenant-Id` (ignorado se presente), sem lookup de
  sessão; devolve `{ id, displayName, buildId }` quando configuração e marcador conferem,
  com a instalação **ativa ou inativa** (não revela o estado a anônimos); senão 503
  genérico. `no-store`; não emite cookies.
- `buildId` = 32 hex minúsculos iniciais do SHA-256 sobre `src/**`, `index.html`,
  `package-lock.json` e `vite.config.ts`, calculado por plugin Vite local antes do
  bundle, injetado como constante e gravado em `dist/.vite/id-build.txt`; a API lê o
  arquivo na inicialização. Sem build: `sem-interface` (a interface em
  `import.meta.env.DEV` não compara).
- A interface consulta `/tenant` somente em eventos (carga, foco/visibilidade,
  navegação) — nunca por temporizador — e compara o `buildId` para detectar versão nova.

### 3. Stack e pins (D24)

Pins exatos, sem `^`/`~`: React/DOM 19.3.1, `react-router` 8.5.3 (modo declarativo),
Vite 8.3.8, `@vitejs/plugin-react` 6.3.0, Tailwind/`@tailwindcss/vite` 4.3.5,
**TypeScript 6.0.3**, ESLint 10.15.0 + `typescript-eslint` 8.74.0 +
`eslint-plugin-react-hooks` 7.1.1, Prettier 3.10.1, Vitest 5.1.2 + jsdom 31.0.1,
Testing Library React 16.3.3/DOM 10.4.2/user-event 14.6.13, Playwright 1.65.1,
`@axe-core/playwright` 4.14.1. Node 26.13.1 LTS (`.nvmrc` e imagem Node exatos; `engines.node` `>=26.13.1 <27`; revisão G35
com digest registrado).

**Desvio TypeScript 7.0.2 → 6.0.3**: `typescript-eslint` 8.74.0 exige
`typescript <6.1.0`, e o lint com informação de tipos é obrigatório (FR-027). Reavaliar
quando `typescript-eslint` aceitar a linha 7. `eslint-plugin-jsx-a11y` fica fora (sem
suporte declarado a ESLint 10); a acessibilidade é coberta por axe nos E2E (bloqueante),
consultas por papel/rótulo nos testes de componente e revisão.

**Sem biblioteca de estado, consultas ou modal** (D25/D35): `ClienteApi` sobre `fetch`
e um provedor React com máquina de estados explícita.

> **Revisão 2026-11-26** ([ADR 0006](0006-stack-de-crescimento-do-frontend.md), aceita):
> a parte “consultas” deixa de valer. TanStack Query 5.108.4 entra na L3 **sobre** o
> `ClienteApi` (sem retry nem refetch automático, sem persistência; `/context` e leituras
> de módulo pela Query, `/tenant` e `/me` no provedor), junto de husky 9.1.7 +
> lint-staged 17.6.2. Biblioteca de componentes e Zustand ficam para o primeiro uso; o
> diálogo continua `<dialog>` nativo. Casca autenticada e módulos no frontend:
> [ADR 0007](0007-casca-autenticada-e-modulos-no-frontend.md).

### 4. CSP, estilos, cabeçalhos e cache (D26)

- Em **todas** as respostas (interface e API):
  `Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'`,
  `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`. Sem nonce (SPA
  estática igual para todos) e sem HSTS (HTTPS publicado é da L4).
- Tailwind v4 pelo plugin Vite gera CSS em arquivo; nenhuma biblioteca que injete
  estilos em runtime; a prop `style` é proibida por lint (`no-restricted-syntax`), assim
  como `localStorage`, `sessionStorage` e `indexedDB`.
- `/assets/*` com hash: `public, max-age=31536000, immutable`; `index.html` e toda
  resposta de `/api/*`, `/openapi/*` e `/health*`: `no-store`.
- `<html lang="pt-BR">`, WCAG 2.1 AA (rótulos, foco visível, ordem de tabulação, erros e
  carregamento anunciados). O E2E falha com violação séria/crítica do axe ou mensagem de
  CSP no console.

### 5. Nova entrada no próprio local, com o estado preservado (D35)

- Estado `reautenticando` no provedor de sessão: entra quando uma chamada de aba
  autenticada recebe 401 `AUTH_REQUIRED` (inatividade, teto, revogação ou cookie
  ausente), inclusive na revalidação de foco. **Exceção**: 401 no pedido de sair conclui
  a saída localmente (descarta, `/entrar` com aviso, avisa as outras abas), sem diálogo.
- A árvore protegida **permanece montada** dentro de um contêiner com `hidden` e
  `inert`: nada protegido fica visível nem acessível por leitor de tela, e o estado local
  dos componentes fica intacto sem ser serializado. Com a casca da
  [ADR 0007 §3](0007-casca-autenticada-e-modulos-no-frontend.md#3-casca-autenticada-l3),
  esse contêiner envolve a casca inteira (cabeçalho, navegação e conteúdo).
- O diálogo é um `<dialog>` nativo aberto com `showModal()` (camada superior, fundo
  inerte, foco preso, sem estilo inline). `cancel` (Esc) bloqueado: fecha só por nova
  entrada ou "Sair". Foco no primeiro campo ao abrir; ao restaurar, volta ao elemento que
  o tinha (ou ao título). O email não é pré-preenchido.
- Fila no `ClienteApi`: leituras (`GET`) negadas por 401 ficam pendentes e são
  repetidas após a restauração pela **mesma conta**; gravações negadas por 401 são
  rejeitadas com `ErroGravacaoNaoEnviada` e **nunca** reenviadas ("A ação não foi
  concluída. Repita após entrar."). Vários 401 simultâneos abrem um único diálogo.
- Depois do login no diálogo (`GET antiforgery` → `POST /sessions` → `GET /me`): mesma
  conta → restaura, repete leituras pendentes e revalida `/context`; outra conta →
  descarta todo o estado (remonta a árvore, rejeita a fila) e vai a `/contexto`; "Sair"
  → descarta e vai a `/entrar`, sem pedido ao servidor e sem aviso a outras abas;
  `/me` 409 → "empresa indisponível", só sair.

### 6. Várias abas e recarga única sem armazenamento (D36)

- `BroadcastChannel('bps-sessao')` com `{ "tipo": "logout" }`, enviado **somente** no
  logout explícito (`DELETE /sessions/current` 204 ou 401). Expiração, revogação e "Sair"
  do diálogo não avisam: cada aba trata a própria sessão.
- Revalidação no retorno de foco/visibilidade e na navegação, uma por vez, sem polling:
  `GET /tenant` e, autenticado ou `reautenticando`, `GET /me` (200 mesma conta →
  restaura sem diálogo; 200 outra conta → descarta; 401 → diálogo). Essa revalidação
  conta como uso da sessão (D33), pois é disparada por ação do usuário.
- `vite:preloadError` → recarrega somente se a navegação atual não for ela própria uma
  recarga (`performance.getEntriesByType('navigation')[0].type !== 'reload'`); senão,
  tela de indisponibilidade com "Recarregar". Em `reautenticando`, a recarga automática é
  suspensa e aparece o aviso de nova versão. Nenhum marcador é gravado no navegador.

### 7. Conflito de sessão no diálogo (D38)

`POST /sessions` com 409 `SESSION_CONFLICT` em `reautenticando` (duas abas fizeram a nova
entrada sobre a mesma sessão anterior) → **uma única** `GET /me`, sem novo antiforgery e
sem reenviar o login: 200 mesma conta → restaura; outra conta → descarta; 401 → diálogo
permanece com a mensagem de conflito e senha limpa; 409 `TENANT_UNAVAILABLE` → "empresa
indisponível"; rede/503 → mensagem de indisponibilidade com referência, sem nova
tentativa automática. Na tela de entrada (sem estado preservado), o 409 continua só com
a mensagem.

## Alternativas consideradas

- **Nginx/serviço estático por instalação ou CDN**: serviço extra por tenant, proxy a
  configurar, CORS e cookies cross-site. Rejeitado (D22).
- **Fallback para qualquer caminho**: mascararia 404 de API e de chunks. Rejeitado.
- **Tenant em `VITE_*` ou `<meta>` gerada por instalação**: bundle por instalação ou HTML
  dinâmico, contrário à spec. Rejeitado (D23).
- **`applicationVersion` de `/context` ou UUID aleatório por build como `buildId`**:
  exige sessão / não reprodutível. Rejeitado.
- **TypeScript 7 sem lint com tipos ou duas versões de TypeScript**: perde FR-027 ou
  acrescenta complexidade. Rejeitado (D24).
- **TanStack Query, store global ou biblioteca de modal/foco** (`focus-trap`, Radix):
  exigiriam desligar retry/cache, não preservam o estado local dos componentes ou
  duplicam o que `<dialog>` já entrega. Reavaliar no primeiro módulo de negócio com
  telas de dados (D35). *(TanStack Query revista em 2026-11-26 pela
  [ADR 0006](0006-stack-de-crescimento-do-frontend.md): entra na L3 sobre o `ClienteApi`;
  store global e biblioteca de modal/foco continuam fora da L3.)*
- **Redirecionar a `/entrar` com retorno**: perde o estado e usa destino vindo da URL.
  Rejeitado.
- **Evento `storage`, `sessionStorage` com o `buildId` ou `?recarga=1`**: gravam no
  navegador ou poluem o histórico. Rejeitado (D36).
- **Nonce de CSP por requisição ou `style-src 'unsafe-inline'`**: HTML dinâmico /
  rejeitado na clarificação (D26).

## Consequências

- Uma única imagem por instalação serve API e interface; não há CORS, e o cookie
  `__Host-bps-session` + CSRF da L2 valem sem mudança.
- A imagem da API passa a ter um estágio Node fixado por digest; o CI ganha o
  `frontend-ci.yml` (formato, lint, tipos, Vitest, build, orçamento de 200 KiB gzip,
  `npm audit`, Gitleaks e E2E Playwright + axe), todos bloqueantes (D30, FR-027).
- `buildId` é opaco (não revela versão, commit, data ou ambiente) e determinístico.
- O estado da aba sobrevive à expiração da sessão sem nada gravado no navegador, mas se
  perde ao fechar a aba (aceito pela spec).
- Rotas de navegação sem extensão sempre devolvem `index.html`; a página "não
  encontrada" é da interface. `/api`, `/openapi` e `/health` continuam com 404 JSON.
- Dependências novas do frontend exigem a aprovação da Constituição X (gate Q0) e
  revisão a cada atualização de pin.

## Verificação

- Testes de integração da superfície (Q1): fallback, 404 de API/chunk/`.vite`,
  cabeçalhos em todas as respostas, cache por tipo, inicialização em Production sem build
  e `/tenant` (ativa/inativa iguais, 503 genérico, sem cookie).
- Testes de componente (Vitest + Testing Library) do `ClienteApi`, provedor e diálogo.
- E2E Playwright + axe na interface servida pela API: expiração com conteúdo escondido,
  troca de conta, gravação não reenviada, várias abas, conflito no diálogo, armazenamento
  do navegador vazio ao fim das jornadas e nenhuma mensagem de CSP no console.
