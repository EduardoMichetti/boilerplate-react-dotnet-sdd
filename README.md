# Boilerplate Full-Stack SDD (React + .NET 10 + PostgreSQL)

Base de código reutilizável e orientada a especificações para produtos empresariais com arquitetura **Single-Tenant por Deploy** (1 backend dedicado + 1 banco PostgreSQL exclusivo por cliente, sem banco de catálogo compartilhado).

Documentos de referência:

| Tema | Onde |
| :--- | :--- |
| Especificação, plano e tarefas | [spec.md](specs/001-fullstack-foundation/spec.md), [plan.md](specs/001-fullstack-foundation/plan.md), [tasks.md](specs/001-fullstack-foundation/tasks.md) |
| Modelo de dados, roles e configuração | [data-model.md](specs/001-fullstack-foundation/data-model.md) |
| Contrato HTTP publicado (OpenAPI) | [contracts/openapi.json](specs/001-fullstack-foundation/contracts/openapi.json) (servido em `/openapi/v1.json`) |
| EF CLI, identidades técnicas, host operacional e composição de módulos | [contracts/operations.md](specs/001-fullstack-foundation/contracts/operations.md) |
| Comportamento da interface web (telas, erros, nova entrada, abas, E2E) | [contracts/ui.md](specs/001-fullstack-foundation/contracts/ui.md) |
| Roteiro de validação e matriz de aceite | [quickstart.md](specs/001-fullstack-foundation/quickstart.md) |
| Publicação, cópias e recuperação (L4) | [docs/operacao/](docs/operacao/): [preparação do ambiente](docs/operacao/preparacao-ambiente.md), [publicação e atualização](docs/operacao/publicacao.md), [cópias, restauração e recuperação](docs/operacao/recuperacao.md), [registro dos ensaios](docs/operacao/ensaios-restauracao.md) |
| Decisões | [ADR 0001](docs/adr/0001-single-tenant-per-deploy.md) (single-tenant por deploy), [ADR 0002](docs/adr/0002-sessoes-e-operacao-acesso-local.md) (sessões e operação de acesso), [ADR 0003](docs/adr/0003-tratamento-de-erros-e-validacao.md) (erros e validação), [ADR 0004](docs/adr/0004-interface-servida-pela-api.md) (interface servida pela API), [ADR 0005](docs/adr/0005-composicao-de-modulos.md) (composição de módulos), [ADR 0006](docs/adr/0006-stack-de-crescimento-do-frontend.md) (stack de crescimento do frontend), [ADR 0007](docs/adr/0007-casca-autenticada-e-modulos-no-frontend.md) (casca autenticada e módulos no frontend), [ADR 0008](docs/adr/0008-publicacao-e-recuperacao-no-dokploy.md) (publicação e recuperação no Dokploy) |
| Regras do projeto | [Constituição](.specify/memory/constitution.md) |

---

## 🏛️ Arquitetura

- **1 backend + 1 banco por instalação:** cada cliente roda na própria pilha de containers (Docker Compose local; um Compose por empresa no Dokploy, L4 — ver [Publicação e recuperação](#-publicação-e-recuperação-l4)).
- **Sem catálogo central:** não há banco compartilhado entre clientes nem listagem de tenants.
- **Marcador físico do banco:** o schema `foundation` guarda uma linha singleton com `IdTenant`/`IdAmbiente`. API, tooling de migrations e host operacional conferem o marcador e a versão do esquema antes de tocar em dados; divergência responde 503 `DEPENDENCY_UNAVAILABLE` (nunca 200 vazio ou 401 silencioso).
- **Projetos backend:** `Platform.Domain`, `Platform.Application`, `Platform.Infrastructure`, `Platform.Modules` (contrato de módulo e catálogo efetivo de permissões), `App.Composition` (lista única de módulos do produto), `App.Api` (HTTP) e `Platform.Operations` (console de operação, sem servidor HTTP).
- **Interface web:** React 19 + TypeScript + Vite em [frontend/](frontend/), compilada dentro da imagem da API e servida por ela na mesma origem (ver a seção "Interface web (L3)" abaixo).

### Identidades do PostgreSQL por instalação

As roles derivam do nome do banco da instalação (`BANCO_APP`) e são criadas por [infra/docker/init-db.sh](infra/docker/init-db.sh) na criação do volume. Os GRANTs por tabela são emitidos pelas migrations (a inicial e, para o agendador, a incremental `PermissoesAgendadorSessoes` da v2).

| Role | Quem usa | Pode | Não pode |
| :--- | :--- | :--- | :--- |
| `<banco>_owner` | Somente o serviço `migrations` | DDL e grants do banco em janela de manutenção | Ser montada na API ou usada no dia a dia |
| `<banco>_runtime` | Somente a API | Ler marcador/permissões, DML de contas para Identity/lockout, SELECT/INSERT/UPDATE de sessões | DDL, DELETE de sessões, alterar marcador ou auditoria operacional |
| `<banco>_operador` (grupo NOLOGIN) | Logins individuais de operador | DML de contas/concessões/sessões e INSERT de auditoria | DDL, UPDATE/DELETE de auditoria, outro banco |
| `<banco>_agendador` (grupo NOLOGIN, v2) | Login do agendador (`LOGIN_AGENDADOR`), só no serviço `agendador` | `sessao limpar`: ler marcador e histórico de migrations, SELECT/DELETE de sessões, INSERT de auditoria com `PapelExecutor=Agendador` | Qualquer outro comando (`AUTORIZACAO_NEGADA`, sem registro), ler contas, DDL |

Em banco já publicado, o grupo e o login do agendador são criados pelo passo privilegiado `bps-preparar-agendador.sh` **antes** da migration v2 (a migration não tem `CREATEROLE` e falha citando o grupo ausente); ver [operations §10](specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador).

Cada operador tem **login PostgreSQL individual** (`LOGIN_OPERADOR_ACESSO`, ex.: `appdb_cliente_a_op_maria`), membro de `<banco>_operador`, com senha própria. O host operacional confere `session_user`, a igualdade com `OperacaoAcesso__LoginAutorizado` e a pertença ao grupo; nome informado em argumento nunca substitui essa identidade. Detalhes em [operations.md §3](specs/001-fullstack-foundation/contracts/operations.md#3-identidades-técnicas-e-pré-requisitos-l2).

---

## 🗺️ Roteiro de incrementos

| Incremento | Escopo | Status |
| :---: | :--- | :---: |
| **L1** | Fundação do backend e persistência: modelo de usuários/permissões, migrations versionadas, liveness/readiness, Compose local e CI. | **Concluído** |
| **L2** | Autenticação e acesso local ao tenant: sessão por cookie revogável, antiforgery, `/me` e `/context`, host operacional de contas/permissões e `sessao limpar`. | **Concluído** |
| **L2.1** | Sessão por inatividade (padrão 30 min) + teto absoluto (padrão 600 min), registro de uso, motivo da negação só no log, limpeza pela expiração efetiva e contrato 2.1.0. | **Concluído** |
| **L3** | Interface web de acesso (React 19 + TypeScript + Vite) servida pela API, casca autenticada, nova entrada no próprio local, composição de módulos no backend, E2E bloqueantes e CI do frontend. | **Concluído** |
| **L4** | Publicação por empresa no Dokploy/VPS (homologação) com imagens validadas no GHCR privado, HTTPS, cópias externas no R2 e restauração validada por empresa, atualização da versão publicada com primeira migration incremental (v2) e agendamento externo de `sessao limpar` com aviso de falha. | **Concluído** (homologação; produção de um produto derivado exige nova execução por outro operador, SC-007) |

O que a fundação **não** entrega: cadastro público, reset de senha por email/HTTP, JWT/refresh, listagem de tenants, módulos de negócio (só o mecanismo e um módulo sintético de teste), módulos no frontend (entram com o primeiro módulo de negócio real, [ADR 0007 §4](docs/adr/0007-casca-autenticada-e-modulos-no-frontend.md)), ambiente de produção (a L4 publica só a homologação) e monitoramento externo do agendador.

---

## ⚙️ Pré-requisitos

- **.NET SDK** da feature band declarada em [global.json](global.json) (base `10.0.405`, roll-forward `latestFeature`, sem preview).
- **Docker** com Compose v2 (Docker Desktop ou Engine Linux). Os testes de integração sobem PostgreSQL real descartável via Testcontainers.
- Git e PowerShell ou Bash. O roteiro dos E2E ([preparar-acesso-local.ps1](infra/scripts/preparar-acesso-local.ps1)) exige **PowerShell 7.4+** (`pwsh`).
- **Node.js 26.x** a partir de 26.13.1 ([frontend/.nvmrc](frontend/.nvmrc)) **somente** para desenvolver o frontend e rodar seus testes; executar a aplicação não exige Node (a interface é compilada dentro da imagem da API).

---

## 🧪 Build e testes

```powershell
dotnet tool restore
dotnet restore backend/Boilerplate.slnx --locked-mode
dotnet build backend/Boilerplate.slnx --no-restore
dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore
dotnet test --solution backend/Boilerplate.slnx --no-restore --minimum-expected-tests 1
```

O runner é o Microsoft.Testing.Platform (`global.json`), por isso use `--solution`. Suítes:

- `Platform.UnitTests`: regras de domínio/aplicação, opções, arquitetura (inclusive referências de módulos e nomes de pasta), validação da composição de módulos e host operacional.
- `Platform.ContractTests`: contrato HTTP, Problem Details, documento OpenAPI servido e entrega da interface (cabeçalhos, cache, fallback).
- `Platform.IntegrationTests`: PostgreSQL real com instalações A e B, sessões, grants, migration, carga isolada SC-003, consumidor independente SC-005 e variantes SC-004 com e sem o módulo sintético de [backend/tests/Modules/](backend/tests/Modules/) (exige Docker).

Frontend: testes de unidade e de componentes com Vitest (`npm run testar`) e E2E com Playwright contra a stack real — ver [Desenvolvimento do frontend](#desenvolvimento-do-frontend) e [E2E](#e2e-chromium--axe) abaixo.

O [nuget.config](nuget.config) da raiz limpa as origens herdadas da máquina (`<clear/>`) e usa somente `nuget.org`; o Central Package Management exige origem única (`NU1507`).

---

## 🐳 Execução local com Docker Compose (instalações A e B)

> **Primeira vez?** Para ver a aplicação funcionando no navegador (só a instalação A, sem .NET nem Node), siga o [Caminho SC-001 do quickstart](specs/001-fullstack-foundation/quickstart.md#caminho-sc-001-do-clone-limpo-à-tela-autenticada-só-a-instalação-a): 10 passos copiáveis, sem editar arquivos à mão. Esta seção é a referência completa A/B.

Cada instalação é um **projeto Compose** (`--project-name`) com um **env privado** próprio. Volumes e redes são nomeados por projeto; não há `container_name` global.

### 1. Variáveis privadas (`.env.local`)

```powershell
Copy-Item infra/.env.example infra/.env.local     # instalação A (projeto boilerplate-a)
Copy-Item infra/.env.example infra/.env.b.local   # instalação B (projeto boilerplate-b)
```

Preencha os valores marcados como “definir valor privado”. Arquivos `infra/.env*.local` são ignorados pelo Git e nunca devem ser versionados. O exemplo sozinho **não sobe nada**: variáveis obrigatórias vazias fazem o Compose falhar (`${VAR:?}`).

| Variável | Uso |
| :--- | :--- |
| `CodigoAplicacao`, `IdAmbiente`, `IdTenant`, `NomeExibicaoTenant`, `EstadoTenant` | Identidade da instalação (não secretos). `EstadoTenant=Inativo` em manutenção, `Ativo` para atender. |
| `PORTA_API` | Porta da API no loopback do host (A e B distintas). |
| `BANCO_APP` | Banco exclusivo da instalação; nomes das roles derivam dele. |
| `SENHA_SUPERUSUARIO_POSTGRES` | Somente o serviço `postgres`. |
| `SENHA_OWNER` | Somente o serviço `migrations`. |
| `SENHA_RUNTIME` | Somente a `api`. |
| `LOGIN_OPERADOR_ACESSO`, `SENHA_OPERADOR_ACESSO` | Somente o serviço `operations` (login individual). |
| `LOGIN_AGENDADOR`, `SENHA_AGENDADOR` | Login do agendador (v2): o `init-db.sh` cria o grupo `<BANCO_APP>_agendador` e este login; sem eles a migration v2 falha. Banco local anterior à v2: recrie o volume (abaixo). |
| `Sessao__InatividadeMinutos` | Opcional. Janela de inatividade da sessão, inteiro **5–240**, padrão **30**; não pode ser maior que o teto. Vazio = padrão; fora da faixa ou não inteiro impede a API de iniciar. |
| `Sessao__TetoAbsolutoMinutos` | Opcional. Teto absoluto da sessão desde o login, inteiro **30–720**, padrão **600**. Vazio = padrão; fora da faixa ou não inteiro impede a API de iniciar. |
| `Sessao__PrazoAbsolutoMinutos` | **Obsoleta (L2.1).** Não defina: com valor, a API não inicia e o diagnóstico indica as duas chaves acima. |
| `OperacaoAcesso__RetencaoSessoesDias` | Opcional. Retenção do `sessao limpar`, inteiro **1–365**, padrão **30**. |
| `Migracoes__PermitirInicializarBancoVazio` | Somente tooling: `true` apenas na primeira inicialização de banco vazio aprovado. |
| `PORTA_POSTGRES_DEPURACAO` | Somente com `infra/compose.depuracao.yaml` (PostgreSQL publicado no loopback). |

Cada serviço recebe **somente a própria credencial**; a API nunca recebe senha de owner nem de operador.

### 2. Subir PostgreSQL e aplicar a migration inicial

```powershell
$compose = 'infra/compose.yaml'
docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local config --quiet
docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local up -d postgres
```

Com `EstadoTenant=Inativo` e `Migracoes__PermitirInicializarBancoVazio=true` (somente na primeira vez):

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local --profile migrations run --rm migrations dotnet ef database update --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext -- --tenant-id <IdTenant> --environment-id <IdAmbiente>
```

Depois volte `Migracoes__PermitirInicializarBancoVazio=false`. A API não executa migrations no startup. Na primeira execução é normal ver no log uma falha de `SELECT ... "__EFMigrationsHistory"`: o EF cria a tabela e segue até `Done.`.

**Recriar o banco local do zero:** o `init-db.sh` só roda na criação do volume. Em ambiente **local e descartável**:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local down --volumes
```

Isso apaga dados e key ring locais da instalação A. Nunca faça isso com dados de cliente.

**L2.1 — migration regenerada:** a migration inicial `EsquemaInicialAcessoTenant` foi regenerada (sem publicação nem dados a preservar). Um banco criado antes da L2.1 é **recusado** pelo tooling e pela readiness como histórico desconhecido; recrie A e B com `down --volumes` (acima, com o `--project-name`/`--env-file` de cada instalação) e reaplique a migration.

### 3. Contas e permissões pelo host operacional (perfil `operations`)

Não há painel nem cadastro por HTTP. Contas e permissões são preparadas pelo `Platform.Operations`, publicado apenas no perfil pontual `operations`:

```powershell
$op = "docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local --profile operations run --rm operations"
```

| Comando | Efeito |
| :--- | :--- |
| `conta criar --id-tenant UUID --id-ambiente UUID --email EMAIL --nome-exibicao NOME` | Cria conta local (sem permissão automática). Senha lida por prompt sem eco ou, com a entrada padrão redirecionada, por duas linhas dela (G32). |
| `conta desativar --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Desativa e revoga todas as sessões da conta. |
| `conta reativar --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Reativa sem ressuscitar sessões. |
| `conta redefinir-senha --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Redefine senha (prompt sem eco), remove lockout e revoga sessões. |
| `conta revogar-sessoes --id-tenant UUID --id-ambiente UUID --id-usuario UUID` | Revoga todas as sessões da conta. |
| `permissao conceder --id-tenant UUID --id-ambiente UUID --id-usuario UUID --codigo foundation.context.read` | Concede permissão. |
| `permissao revogar --id-tenant UUID --id-ambiente UUID --id-usuario UUID --codigo foundation.context.read` | Revoga permissão. |
| `sessao limpar --id-tenant UUID --id-ambiente UUID` | Remove sessões encerradas há mais que `OperacaoAcesso__RetencaoSessoesDias` (padrão 30), contados da expiração efetiva (inatividade ou teto, o que ocorrer primeiro) ou da revogação; sessão ativa nunca é removida. |

Exemplo: `Invoke-Expression "$op conta criar --id-tenant <IdTenant> --id-ambiente <IdAmbiente> --email acesso@example.invalid --nome-exibicao 'Teste A'"`.

- Senhas **nunca** vão em argumento, variável de ambiente, stdout ou arquivo; argumentos como `--senha`/`--actor` são rejeitados. Para automação (G32), envie senha e confirmação por pipe com `run --rm -T operations ...`, gerando a senha em memória e sem imprimi-la — como faz o roteiro dos E2E.
- `permissao conceder` aceita somente códigos do **catálogo efetivo** (fundação + módulos compostos); fora dele, `PERMISSAO_DESCONHECIDA`.
- Saída: um objeto JSON em stdout (`idOperacao`, `resultado` `sucesso`/`negado`/`falha`, `codigo`…); exit code 0 somente para sucesso persistido e auditado. Toda execução com alvo validado grava um `RegistroOperacaoAcesso` com o login individual do operador.
- **`sessao limpar` não roda dentro da API:** a API não tem job, timer nem `IHostedService` de limpeza. Localmente, execute manualmente; publicado, um Schedule Job semanal do Dokploy executa o comando no serviço `agendador` com o login do agendador e avisa falhas no Telegram ([publicacao.md §9](docs/operacao/publicacao.md#limpeza-semanal-de-sessões-a-partir-da-v2)).
- **Comandos de liberação após restauração (L4):** `sessao revogar-todas` e `acesso revisar` ([operations §10](specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador), [recuperacao.md §5](docs/operacao/recuperacao.md#5-liberação-depois-da-restauração)).

Contrato completo em [operations.md §5](specs/001-fullstack-foundation/contracts/operations.md#5-host-operacional-l2--fr-033).

### 4. Subir a API

Com `EstadoTenant=Ativo`:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file infra/.env.local up -d api
curl http://localhost:8080/health/live     # processo vivo, sem banco
curl http://localhost:8080/health/ready    # opções, marcador e versão do banco
curl http://localhost:8080/openapi/v1.json # contrato publicado
curl http://localhost:8080/api/v1/tenant   # id, nome da empresa e buildId (sem X-Tenant-Id)
```

Abra `http://localhost:8080/` no navegador: entrada com o nome da empresa → contexto de acesso após o login com a conta da etapa 3. Este é o caminho do SC-001 ([quickstart §9](specs/001-fullstack-foundation/quickstart.md)).

#### Alternativa: API no host (F5 / `dotnet run`)

Para depurar a API fora do container, publique o PostgreSQL **somente no loopback** com o override de depuração (defina `PORTA_POSTGRES_DEPURACAO` no env privado):

```powershell
docker compose --project-name boilerplate-a -f $compose -f infra/compose.depuracao.yaml --env-file infra/.env.local up -d postgres
```

O perfil [launchSettings.json](backend/src/App.Api/Properties/launchSettings.json) traz só valores não secretos (identidade da instalação A, Development e key ring em `keyrings/cliente-a`, ignorado pelo Git). A string de conexão **não** é versionada: informe a da role `<BANCO_APP>_runtime` (nunca owner) no seu ambiente.

```powershell
$env:StringsConexao__BancoApp = 'Host=localhost;Port=<PORTA_POSTGRES_DEPURACAO>;Database=<BANCO_APP>;Username=<BANCO_APP>_runtime;Password=<SENHA_RUNTIME>'
dotnet run --project backend/src/App.Api
```

No VS Code, o perfil `C#: App.Api (Host Local)` lê `StringsConexao__BancoApp` do arquivo privado `infra/.env.host.local` (`envFile`, ignorado pelo Git).

A jornada de login com cookie jar (antiforgery → `POST /api/v1/sessions` → `/api/v1/me` → `/api/v1/context` → `DELETE /api/v1/sessions/current`) está em [quickstart.md §5](specs/001-fullstack-foundation/quickstart.md#5-consumidor-independente--sc-005). Toda rota de acesso exige o header `X-Tenant-Id`.

Para validar A e B juntas, use `--project-name boilerplate-b`, `--env-file infra/.env.b.local` e valores distintos de `IdTenant`, `IdAmbiente`, `BANCO_APP`, `PORTA_API` e segredos. Portas diferentes no mesmo hostname **não** isolam cookies: use cookie jars separados.

---

## 🖥️ Interface web (L3)

Comportamento observável em [contracts/ui.md](specs/001-fullstack-foundation/contracts/ui.md); decisões nas ADRs [0004](docs/adr/0004-interface-servida-pela-api.md), [0006](docs/adr/0006-stack-de-crescimento-do-frontend.md) e [0007](docs/adr/0007-casca-autenticada-e-modulos-no-frontend.md).

- **Servida pela API, na mesma origem.** O `Dockerfile.api` compila o frontend num estágio Node e copia `dist/` para o web root da API. Sem CORS, sem build por ambiente e sem configuração embutida no bundle: a empresa vem de `GET /api/v1/tenant` (público, sem `X-Tenant-Id`) e as chamadas autenticadas usam o mesmo cookie de sessão.
- **Cabeçalhos:** toda página e resposta leva `Content-Security-Policy` sem `unsafe-inline` (`default-src 'self'; script-src 'self'; style-src 'self'; … frame-ancestors 'none'`); nada de estilo ou script inline (prop `style` proibida pelo lint). `index.html`, rotas da interface, `/api`, `/openapi` e `/health` respondem `Cache-Control: no-store`; só `/assets/*` (nomes com hash de conteúdo) é `public, max-age=31536000, immutable`. Rotas desconhecidas sob `/api`, `/openapi`, `/health` e `/assets` são 404 — nunca devolvem o `index.html`.
- **Nova versão:** o build grava um `buildId` (hash de conteúdo) que a API anuncia em `/api/v1/tenant`; diferença do embutido mostra "Nova versão disponível". Falha ao carregar um arquivo da interface recarrega a página **uma** vez (sem marcador gravado). Fora de Development/Testes, a API não inicia sem o build da interface no web root.
- **Navegadores:** duas últimas versões estáveis de Chrome, Edge e Firefox desktop. Cookies não são isolados por porta: use **um perfil de navegador por instalação** (ex.: A em `http://localhost:8080`, B em outro perfil).
- **Nada no navegador:** conta, contexto, empresa e estado da tela vivem só na memória da aba. Nada em `localStorage`, `sessionStorage`, IndexedDB ou cookie legível por script (o lint bloqueia o uso e os E2E verificam ao fim de cada jornada). Sem telemetria; nenhuma requisição sai da origem.
- **Nova entrada no próprio local:** quando a sessão expira ou é revogada, a casca inteira fica escondida e inerte e um diálogo pede nova entrada. Com a **mesma conta**, a tela volta exatamente como estava e só leituras (`GET`) são repetidas; gravações negadas **não** são reenviadas ("A ação não foi concluída. Repita após entrar."). Com outra conta, todo o estado é descartado. Sem login silencioso, temporizador de expiração ou keep-alive.
- **Várias abas:** `BroadcastChannel('bps-sessao')` leva apenas `{ "tipo": "logout" }` após um logout explícito. Expiração e revogação são percebidas por cada aba na próxima chamada ou ao voltar o foco, visibilidade ou navegação (revalidação de `/me`, uma por vez, sem polling).
- **Casca autenticada:** cabeçalho (empresa, usuário, **Sair**), navegação "Principal" com "Meu acesso" e `<main>`, com "Pular para o conteúdo" como primeiro Tab. Navegação em três faixas: ≥ 1024 px lateral expandida, 768–1023 px trilho com ícones e "Expandir menu", < 768 px botão "Menu" no cabeçalho abrindo um painel. Fora da casca: carregando, indisponível, entrada e página não encontrada sem sessão.
- **Dados da API:** `ClienteApi` (fetch na mesma origem, antiforgery antes de login/logout, categorias de erro de ui.md §3) e TanStack Query por cima dele, **sem** retry, refetch no foco/reconexão/intervalo ou persistência; a revalidação é controlada pela sessão. Os tipos da fundação ficam escritos à mão em [frontend/src/api/tipos.ts](frontend/src/api/tipos.ts), com a versão do contrato no cabeçalho, até a adoção do gerador ([ADR 0006 §2](docs/adr/0006-stack-de-crescimento-do-frontend.md)): ao mudar o OpenAPI, atualize esse arquivo no mesmo PR.

### Desenvolvimento do frontend

```powershell
Set-Location frontend
npm ci                         # instala as dependências do lockfile (e o hook de pré-commit)
npm run dev                    # vite dev com proxy de /api, /openapi e /health para a API local
npm run formatar:verificar     # Prettier
npm run lint                   # ESLint com tipos (inclui regras de hooks, Query e armazenamento)
npm run tipos                  # tsc --noEmit
npm run testar                 # Vitest + Testing Library
npm run build                  # vite build + buildId em dist/.vite/id-build.txt
npm run orcamento              # JS inicial ≤ limite de orcamento.json (gzip)
npm run verificar:pastas       # nomes de pasta em inglês (lista fechada, G40)
npm audit --audit-level=high
```

- O `npm run dev` encaminha `/api`, `/openapi` e `/health` para `http://localhost:8080` (API da instalação A); outra origem por `ORIGEM_API_DESENVOLVIMENTO`. O navegador continua vendo uma só origem.
- **Hook de pré-commit (conveniência):** `npm ci` instala husky + lint-staged (`core.hooksPath = frontend/.husky/_`); a cada commit, Prettier e ESLint rodam nos arquivos de `frontend/` que estão no stage, por `node node_modules/...`. `HUSKY=0` desliga a instalação (CI e imagem da API). **O CI é a garantia**; o hook só antecipa as falhas.
- **Orçamento (NFR-013):** o JavaScript do carregamento inicial (entrada e seus imports estáticos) deve somar no máximo `limiteBytesGzip` de [frontend/orcamento.json](frontend/orcamento.json) (204 800 = 200 KiB gzip); código carregado sob demanda não conta. Um produto derivado **pode** ajustar o limite, no mesmo PR, com justificativa documentada (o que entrou, por que não pode ser carregado sob demanda e o novo valor) na descrição do PR e numa ADR do produto.

### E2E (Chromium + axe)

Contra a stack real, com a API servindo a interface, num projeto Compose isolado (`boilerplate-e2e`, porta 8090):

```powershell
pwsh ./infra/scripts/preparar-acesso-local.ps1    # quickstart §2–§4 e §9 com valores sintéticos gerados
Set-Location frontend
npx playwright install chromium                   # uma vez por máquina
npx playwright test
pwsh ../infra/scripts/preparar-acesso-local.ps1 -Encerrar
```

- O roteiro gera `infra/.env.e2e.local` com senhas aleatórias (nunca impressas), recria só os volumes desse projeto, aplica a migration, cria `pessoa.a`/`pessoa.b` (com `foundation.context.read`) e `pessoa.sem` pelo host operacional com senha por pipe e espera `/health/ready`. Ao Playwright vai apenas `infra/.env.e2e.playwright.local` (origem, tenant e credenciais sintéticas). Ambos são ignorados pelo Git e removidos por `-Encerrar`.
- Os testes chamam `-ReiniciarInativa`/`-ReiniciarAtiva` e `-RevogarSessoes <email>`. Execução serial; o limite real de login (5/min por IP) é respeitado por uma janela local e o teste do limite roda por último.
- Em toda jornada: zero mensagem de CSP no console, todas as requisições na mesma origem, armazenamento do navegador vazio, nenhum service worker e axe sem violações sérias/críticas.

### Módulos (composição no backend)

A L3 entrega o **mecanismo** ([ADR 0005](docs/adr/0005-composicao-de-modulos.md), [operations.md §9](specs/001-fullstack-foundation/contracts/operations.md#9-composição-de-módulos)); a base não tem módulos de negócio.

- **Incluir:** referencie os projetos do módulo em [App.Composition.csproj](backend/src/App.Composition/App.Composition.csproj) e acrescente a instância à lista `ComposicaoModulos.Modulos`. **Omitir:** remova a instância e a referência. Não há ativação por configuração.
- A API e o host operacional validam a composição ao iniciar; qualquer erro encerra o processo com exit code não zero e só o código e os ids declarados: `MODULO_ID_INVALIDO` (fora de `^[a-z][a-z0-9-]{1,31}$`), `MODULO_ID_RESERVADO` (`foundation`), `MODULO_DUPLICADO`, `MODULO_DADOS_NAO_SUPORTADOS`, `PERMISSAO_PREFIXO_INVALIDO` (sem `<id>.`), `PERMISSAO_DUPLICADA`, `PERMISSAO_DESCRICAO_INVALIDA` (pt-BR, 1–200 caracteres), `CONTRATO_INVALIDO`, `CONTRATO_DUPLICADO`, `DEPENDENCIA_NAO_ATENDIDA` e `DEPENDENCIA_CICLICA`.
- Rotas do módulo ficam em `/api/v1/modules/<id-modulo>/…` ([operations §7](specs/001-fullstack-foundation/contracts/operations.md#7-contrato-http-l3)), sob a mesma sessão, CSRF, instalação ativa e registro de uso da fundação; `ExigirPermissao(codigo)` vem do contrato `foundation.autorizacao` v1. Implementação de módulo só referencia `Platform.Modules`, `Platform.Application`, `Platform.Domain` e `*.Contracts` de outros módulos (testes de arquitetura).
- Permissões do módulo entram no catálogo efetivo com descrição; `/context` devolve `permissionDetails` na ordem do catálogo. Revogar código de módulo omitido continua possível (permissão inerte).
- Exemplo completo e variantes do SC-004: o módulo sintético em [backend/tests/Modules/](backend/tests/Modules/) e a verificação de distribuição [infra/scripts/verificar-sc004.sh](infra/scripts/verificar-sc004.sh) ([quickstart §11](specs/001-fullstack-foundation/quickstart.md)).

---

## 🔐 Sessão, HTTPS e chaves

- **Modo local = Development + loopback.** O Compose roda a API com `ASPNETCORE_ENVIRONMENT=Development` e publica a porta só em `127.0.0.1`. Nesse modo, os cookies são `bps-session`/`bps-csrf` e aceitam HTTP. Não publique esse modo para acesso remoto.
- **Fora de Development, HTTPS é obrigatório:** cookies `__Host-bps-session`/`__Host-bps-csrf` com `Secure`, `HttpOnly`, `SameSite`, `Path=/` e sem `Domain`; use um host por instalação.
- **Sessão (L2.1):** expira por **inatividade** (`Sessao__InatividadeMinutos`, 5–240, padrão 30) ou pelo **teto absoluto** desde o login (`Sessao__TetoAbsolutoMinutos`, 30–720, padrão 600), o que ocorrer primeiro. Janela e teto são **fixados na emissão**: mudar a configuração só afeta sessões novas.
  - Só requisições autenticadas **aceitas** (`/me`, `/context` depois de instalação ativa e permissão) renovam a inatividade; respostas negadas (401/403/409, `CSRF_INVALID`), login, logout, antiforgery, health e OpenAPI não renovam. O uso **nunca** estende o teto.
  - O registro de uso grava no máximo **1 vez por minuto** por sessão, então a inatividade pode expirar até **60 s antes** do nominal (tolerância a favor da segurança). Não há `Set-Cookie` em `/me`/`/context`.
  - Login devolve `expiresAt` (teto) e `idleTimeoutMinutes`; `/me` devolve `sessionExpiresAt` (teto) e `sessionIdleTimeoutMinutes`. O instante de expiração por inatividade não é exposto.
  - Sem remember-me, refresh token nem renovação por login silencioso. Logout revoga no banco antes do 204.
  - Toda sessão negada responde o mesmo 401 `AUTH_REQUIRED`; o **motivo** (`Inatividade`, `TetoAbsoluto`, `Revogada`, `Invalida`, `Ausente`) vai **só para o log**, no evento `EventId 1002 SessaoNegada` (`Information`), com `TraceId` e `IdOperacao`, sem cookie, ids de sessão/conta, email ou IP.
  - A chave obsoleta `Sessao__PrazoAbsolutoMinutos` com valor impede a inicialização.
- **Key ring por instalação:** `ProtecaoDados__DiretorioChaves` aponta para um volume privado da instalação (`chaves_protecao_dados` no Compose). O discriminador do Data Protection combina `CodigoAplicacao/IdAmbiente/IdTenant`. Perder o volume invalida as sessões em curso.
- **Certificado em produção:** fora de Development, `ProtecaoDados__ArquivoCertificado` (PFX com chave privada) é obrigatório e `ProtecaoDados__ArquivoSenhaCertificado` aponta para um arquivo com a senha. Monte ambos como arquivos privados; nunca em Git, imagem ou build argument.
- **Proxies:** localmente `X-Forwarded-*` não é processado (`CabecalhosEncaminhados:ProxiesConfiaveis` vazio). Publicado (L4), a lista recebe a sub-rede da rede isolada da empresa (`REDE_PROXY_CIDR`), por onde entra o Traefik; sem ela o limite de login fica global e a interface falha no antiforgery ([publicacao.md §8](docs/operacao/publicacao.md#8-domínio-com-https-reativação-e-rede-do-proxy)).
- **Fora de Development (L4):** `Strict-Transport-Security: max-age=31536000` e, com `Publicacao__NaoIndexar=true` (homologação), `X-Robots-Tag: noindex, nofollow`.

Detalhes em [ADR 0002](docs/adr/0002-sessoes-e-operacao-acesso-local.md) e [operations.md §4](specs/001-fullstack-foundation/contracts/operations.md#4-contrato-http-l2).

---

## 🚀 Publicação e recuperação (L4)

Decisões em [ADR 0008](docs/adr/0008-publicacao-e-recuperacao-no-dokploy.md) (research D40–D51); contrato dos comandos e scripts em [operations §10](specs/001-fullstack-foundation/contracts/operations.md#10-l4--publicação-recuperação-e-agendador); roteiro de validação em [quickstart §13–§18](specs/001-fullstack-foundation/quickstart.md#l4--publicação-e-recuperação-roteiro-de-validação). Os guias são escritos para quem opera, passo a passo, com o que esperar em cada comando:

| Tópico | Guia |
| :--- | :--- |
| VPS, Dokploy com 2FA, DNS, buckets e tokens do R2 (com a sonda [sonda-r2.sh](infra/scripts/sonda-r2.sh)), bot do Telegram, leitura do GHCR | [preparacao-ambiente.md](docs/operacao/preparacao-ambiente.md) |
| Publicar uma empresa: registro dos valores ([gerar-valores-empresa.ps1](infra/scripts/gerar-valores-empresa.ps1)), Compose Raw, variáveis, certificado, primeira migration, conta sintética, domínio e rede do proxy, verificações | [publicacao.md §1–§10](docs/operacao/publicacao.md) |
| Limpeza semanal de sessões (Schedule Job no serviço `agendador`, aviso de falha) | [publicacao.md §9](docs/operacao/publicacao.md#limpeza-semanal-de-sessões-a-partir-da-v2) |
| Atualizar a versão publicada (pausa curta, cópia `pre-atualizacao`, passo privilegiado, migration incremental, conferência por `diff`) e os dois caminhos de recuperação (migration falhou; versão nova falhou depois da migration) | [publicacao.md — Atualizar uma empresa](docs/operacao/publicacao.md#atualizar-uma-empresa) |
| Cópias por empresa no R2, avisos, restauração no banco de preparo com promoção validada, liberação (`revogar-todas`, `revisar`), ensaio e reconstrução após perda da VPS | [recuperacao.md](docs/operacao/recuperacao.md) |
| Ensaios realizados (data, empresa, ponto, tempos, resultado) | [ensaios-restauracao.md](docs/operacao/ensaios-restauracao.md) |

Resumo do desenho:

- **Um Compose Raw por empresa** ([infra/dokploy/compose.publicacao.yaml](infra/dokploy/compose.publicacao.yaml)): `postgres`, `api`, `agendador` e os profiles pontuais `migrations` e `operations`; só `image:` (nunca `build:`), nenhuma porta publicada e nenhum bind mount (o CI confere). Variáveis por empresa na aba Environment ([.env.publicacao.example](infra/dokploy/.env.publicacao.example)); cada serviço recebe só a própria credencial.
- **Rede isolada por empresa:** a `api` fica só na rede da empresa, à qual o Traefik do Dokploy se liga; HTTPS com Let's Encrypt e redirecionamento `308` pelo Traefik.
- **Imagens validadas:** [publicacao-imagens.yml](.github/workflows/publicacao-imagens.yml) roda Backend CI e Frontend CI num commit da `main` e só então publica `bps-api`, `bps-migrations`, `bps-operations` e `bps-postgres` no GHCR privado com a mesma tag `sha-<12 hex>`; sem `latest`, tag existente nunca sobrescrita. A `api` registra a versão no log `Aplicação iniciada. VersaoImagem: …`.
- **Scripts privilegiados na imagem `bps-postgres`** ([infra/docker/](infra/docker/)): preparo e promoção da restauração, reaplicação de privilégios, impressão do banco para comparação e preparo do agendador.
- **Cópias:** rotinas `diaria` (7), `semanal` (4) e `pre-atualizacao` (3) por empresa, cada uma no próprio bucket do R2 com token restrito, regras de expiração como segunda barreira e aviso de falha no Telegram. RPO 24 h e RTO 4 h na homologação ([recuperacao.md §1](docs/operacao/recuperacao.md#1-valores-de-recuperabilidade-ambiente-de-validação-l4)).
- **Restauração nunca no banco em uso:** sempre em `<banco>_restauracao`, promovida só depois de conferir o marcador da empresa e reaplicar os privilégios; o banco anterior fica preservado como `<banco>_anterior_<UTC>`.
- **Verificação local da restauração:** [verificar-restauracao.sh](infra/scripts/verificar-restauracao.sh) exercita preparo, alvo errado, promoção, privilégios e o agendador com as quatro imagens (também no CI).

---

## 🧾 Dados pessoais

A fundação armazena somente dois campos pessoais por conta (Constituição VI):

| Campo | Onde fica |
| :--- | :--- |
| `Email` | Tabela de usuários no banco **da própria instalação** (schema `access`). |
| `NomeExibicao` | Mesma tabela, no mesmo banco. |

- Não há cópia em banco central nem em outra instalação.
- Email, nome, senha, hash, cookie, ticket de sessão e string de conexão **nunca** aparecem em logs, respostas de erro (Problem Details) ou saída do host operacional. A saída do host traz só identificadores (`idUsuario`, `idOperacao`) e o login técnico do operador.
- `/api/v1/me` devolve email e nome apenas da própria conta autenticada.
- Senhas são armazenadas só como hash do ASP.NET Core Identity.
- **Retenção e base legal** dos dados pessoais são definidas pelo **produto derivado**; a fundação oferece apenas a retenção técnica de sessões encerradas (`sessao limpar`).

---

## 🛡️ Qualidade e CI

[.github/workflows/backend-ci.yml](.github/workflows/backend-ci.yml) roda em alterações de `backend/**`, `infra/**` e arquivos de build:

- restore `--locked-mode`, build, `dotnet format --verify-no-changes` e testes (`--minimum-expected-tests 1`, nenhuma execução sem testes aprova);
- validação de `infra/compose.yaml` com valores fictícios gerados na execução, e confirmação de que `infra/.env.example` sozinho falha;
- auditoria NuGet bloqueando vulnerabilidades altas/críticas;
- Gitleaks contra secrets. Falso-positivo só é aceito após triagem, por fingerprint exato em [.gitleaksignore](.gitleaksignore) (nunca por regra ou caminho inteiro).
- build das imagens `api` e `operations` e verificação de distribuição do SC-004 ([verificar-sc004.sh](infra/scripts/verificar-sc004.sh));
- L4: build das quatro imagens publicáveis, [verificar-restauracao.sh](infra/scripts/verificar-restauracao.sh) e conferência do Compose de publicação (serviços esperados, só `image:`, sem portas nem bind mount, cada serviço só com a própria credencial; o exemplo sozinho falha).

[.github/workflows/frontend-ci.yml](.github/workflows/frontend-ci.yml) roda em alterações de `frontend/**`, `backend/**` e `infra/**`, com `HUSKY=0`:

- job **qualidade**: `npm ci`, formatação, lint, tipos, Vitest, build, orçamento, `npm audit --audit-level=high`, nomes de pasta e Gitleaks sobre `frontend/` e `frontend/dist`;
- job **e2e**: roteiro da stack, Chromium do Playwright, E2E, duração total no resumo do job (falha acima de 45 min, SC-001), relatório e traces como artefato em falha e `-Encerrar` ao fim.

Ambos os workflows disparam em pull request para `main` e, no push para `main`, são chamados por `publicacao-imagens.yml`; ações fixadas por SHA e `permissions: contents: read`.

[.github/workflows/publicacao-imagens.yml](.github/workflows/publicacao-imagens.yml) roda no push para `main` (alterações de `backend/**`, `frontend/**`, `infra/**`, workflows e arquivos de build): chama os dois CIs e, só com ambos verdes, publica as quatro imagens no GHCR (`packages: write` apenas nesse job). Mudanças só em `docs/**` ou `specs/**` não disparam nenhum workflow e não geram imagem nova.

Pull requests seguem [.github/pull_request_template.md](.github/pull_request_template.md) (objetivo, riscos, evidências, documentação, contratos, tenants, dependências e critérios de qualidade).
