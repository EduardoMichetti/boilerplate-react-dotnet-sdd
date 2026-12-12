# Instruções do repositório

Fonte única de instruções para Copilot e Claude Code (o `CLAUDE.md` importa este arquivo).
Regras por tipo de arquivo ficam em `.github/instructions/*.instructions.md`. Em caso de
conflito, valem a [constituição](../.specify/memory/constitution.md) e as [ADRs](../docs/adr/);
este arquivo resume e aponta, não substitui. Skills técnicas (`backend`, `frontend`) e a regra de
fronteira com o Speckit ficam em [`.github/skills/README.md`](skills/README.md); a revisão do que
está em stage, em `.github/prompts/revisar-staged.prompt.md` (`/revisar-staged` no Claude Code).

## Escopo e stack

- Boilerplate single-tenant por deploy (ADR 0001): API .NET que também serve a interface React (ADR 0004).
- Backend: .NET 10 (SDK fixado em `global.json`), solução `backend/Boilerplate.slnx`, Minimal API,
  EF Core 10 + Npgsql (PostgreSQL), ASP.NET Core Identity, FluentValidation, OpenAPI por
  `Microsoft.AspNetCore.OpenApi` (não Swashbuckle). Versões em `Directory.Packages.props` (CPM).
- Testes do backend: xUnit v3 sobre Microsoft.Testing.Platform, Testcontainers para PostgreSQL.
- Frontend (`frontend/`): React 19, TypeScript 6, Vite, React Router, TanStack Query, Tailwind;
  Vitest + Testing Library; E2E com Playwright + axe contra a stack real. Node conforme `frontend/.nvmrc`.
- Dependência nova só com justificativa aprovada (Constituição X). Pins exatos, peers compatíveis,
  sem `overrides`.

## Arquitetura

- `backend/src/App.Api`: endpoints, middlewares, Problem Details, OpenAPI. Handlers enxutos.
- `Platform.Application`: casos de uso, portas, DTOs `Requisicao*` e validadores; `Platform.Domain`:
  regras, `Resultado<T>`, catálogos de erro; `Platform.Infrastructure`: EF Core, Identity, persistência.
- `Platform.Modules` e `App.Composition`: composição de módulos em compilação (ADR 0005).
- `Platform.Operations`: CLI de operação de acesso (ADR 0002).
- Frontend: `src/api` (`ClienteApi` é o único transporte HTTP; consultas em `consultas*.ts`),
  `src/session` (provedor de sessão), `src/app` (rotas e casca, ADR 0007), `src/screens`, `src/components`.
- Não introduzir camada, biblioteca de estado ou padrão novo sem evidência local; seguir o que já existe.

## Regras específicas

- Erros: Problem Details com `code` estável e `traceId` (ADR 0003). Regra de negócio esperada é
  `Resultado<T>`; falha inesperada é exceção `Excecao*`. Nada de envelope próprio de erro.
- Entrada: desserialização rígida e FluentValidation (`Validador<Requisicao...>`), sem banco nem relógio.
- Instante atual só via `TimeProvider`; `DateTimeOffset` UTC em `timestamptz`.
- Frontend sob CSP `style-src 'self'`: sem prop `style`, sem biblioteca que injete `<style>` em runtime.
- Nada no armazenamento do navegador (`localStorage`, `sessionStorage`, IndexedDB, cache persistido).
- JS inicial dentro do orçamento (`frontend/orcamento.json`, verificado por `npm run orcamento`).
- TanStack Query: `retry: false` (ADR 0006 §1); chaves começando pelo dono do módulo; na troca de conta,
  `queryClient.clear()`, nunca identidade do usuário na chave.
- Nunca registrar ou versionar token, senha, connection string, PII, IP ou domínio real; usar placeholders.
- Mudança de contrato HTTP atualiza `specs/001-fullstack-foundation/contracts/openapi.json` (ou o
  contrato do módulo) e os tipos de `frontend/src/api/tipos.ts` no mesmo conjunto de trabalho.

## Nomenclatura (Constituição IX)

- Código em Português Técnico; pastas físicas em inglês (lista fechada, `npm run verificar:pastas`);
  jargões universais em inglês (`Tenant`, `DbContext`, `Token`, `Hash`...), sem traduções artificiais.
- Identificadores com prefixo `Id` (`IdUsuario`); na persistência, PK `Id<Entidade>` e FK
  `FkId<Entidade>[Papel]`, sem vazar `Fk` para Domain, Application ou DTOs. `Id*` é UUID v7 opaco.
- Tabelas em snake_case, colunas em PascalCase, constraints e índices `pk_`/`fk_`/`ix_`/`uq_`/`ck_`.
- Exceções com prefixo `Excecao`; conexões em `StringsConexao`; campos persistidos com `/// <summary>` e `.HasComment(...)`.

## Dados e migrations

- `AcessoTenantDbContext` e migrations em `backend/src/Platform.Infrastructure/Persistence/TenantAccess/`;
  factory de design time em `Persistence/DesignTime/`. Ferramenta `dotnet-ef` em `.config/dotnet-tools.json`.
- Aplicação de migrations só pelo perfil `migrations` (imagem `infra/docker/Dockerfile.migrations`);
  o runtime não tem DDL. Comandos em `docs/operacao/`.
- Regras de revisão em `.github/instructions/data-migrations-review.instructions.md`.

## Testes

- Mudança de comportamento exige teste; teste de sucesso afirma o conteúdo retornado.
- `// Arrange`, `// Act`, `// Assert` em testes novos ou alterados; não migrar os existentes.
- Reutilizar `backend/tests/Common` e os `Fixtures`/`Support` de `Platform.IntegrationTests` antes de criar helper.
- Rota pública: teste de sucesso e de cada status de erro declarado, validando o `code`.
- Frontend: mockar só a fronteira HTTP (`src/api/simulacaoFetch.ts`), nunca o hook de fluxo inteiro.

## Validação incremental

- Durante a implementação: lint só nos arquivos alterados (`npx eslint <arquivos>` em `frontend/`);
  testes focados (`npx vitest run <arquivos>`; `dotnet test --project <projeto> --filter-class <classe>`
  ou `--filter-method <método>`, opções da xUnit v3 na Microsoft.Testing.Platform).
- Depois de uma falha, corrigir e repetir só a validação afetada; não repetir o que já passou e nada invalidou.
- Proporcional ao impacto: só documentação ou instruções não exige lint, teste nem build; só testes exige
  os testes alterados e lint; comportamento localizado exige lint e testes focados; dependências,
  configuração (TS, ESLint, Vite, Vitest, MSBuild, CPM) ou fundação compartilhada exigem os gates completos.
- Não rodar verificações pesadas em paralelo (lint global, suíte completa e build disputam recursos).
- Falha isolada na suíte completa: rodar só o teste que falhou; se passar, registrar e deixar o gate ao CI.
- Ao fechar, informar o que passou, o que falhou e o que não foi executado e por quê.

## Comandos canônicos

```bash
# backend (raiz do repositório; SDK do global.json)
dotnet tool restore
dotnet restore backend/Boilerplate.slnx --locked-mode
dotnet build backend/Boilerplate.slnx --no-restore
dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore
dotnet test --solution backend/Boilerplate.slnx --no-restore   # requer Docker (Testcontainers)

# frontend (em frontend/)
npm ci
npm run formatar:verificar && npm run lint && npm run tipos && npm run testar
npm run build && npm run orcamento && npm run verificar:pastas
npx playwright test   # E2E contra a stack local (README, seção E2E)
```

## GitHub e pipelines

- CI em PR para `main`: `backend-ci.yml` (build, format, testes, imagens Docker, validação de Compose,
  `dotnet package list --vulnerable`, gitleaks) e `frontend-ci.yml` (formatação, lint, tipos, Vitest,
  build, orçamento, `npm audit --audit-level=high`, nomes de pasta, gitleaks, E2E).
  `publicacao-imagens.yml` publica no GHCR após os dois CIs na `main`.
- Ações fixadas por SHA com comentário de versão. Regras em `.github/instructions/pipeline-review.instructions.md`.
- Dependabot só de segurança (`.github/dependabot.yml`, `open-pull-requests-limit: 0`); atualização de
  versão segue a auditoria manual (G36). No NuGet, os alertas dependem do *Automatic dependency
  submission* (o grafo estático não resolve o CPM), que só envia o grafo com restore verde (G46).
- O `--vulnerable` do CI só olha pacotes: atualização de segurança do runtime .NET (SDK, imagens
  `aspnet`, `RuntimeFrameworkVersion`) entra pela auditoria manual, sempre a linha inteira (G36, G46).
- CodeQL e Dependency Review ficam fora enquanto o repositório for privado sem GitHub Advanced Security
  (decisão D3 de 2026-12-10). Não recriar sem decisão registrada.
- Não fazer commit, push, abrir PR ou mudar configuração remota sem autorização explícita.
- Funcionalidade de produto passa pelo Speckit (`/speckit-specify` → `plan` → `tasks` → `implement`);
  ajuste técnico de repositório segue branch e PR normais.
