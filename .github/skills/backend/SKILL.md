---
name: backend
description: >-
  Porta de entrada para mudança técnica no backend .NET (Minimal API, Application, Domain,
  Infrastructure, módulos, CLI de operação e testes). Use ao implementar, corrigir ou revisar
  código em backend/.
---

# backend

Skill de coordenação do backend. Use-a para localizar a camada certa, seguir as convenções
fixadas nas ADRs e fechar a mudança com a validação proporcional. As regras detalhadas ficam
nas instruções por caminho; esta skill aponta para elas e não as repete.

## Quando usar

- Endpoint novo ou alterado, caso de uso, validador, regra de domínio ou catálogo de erros.
- Persistência, mapping EF Core ou migration (leia também `data-migrations-review`).
- Módulo do produto (`Platform.Modules`, `App.Composition`) ou comando da CLI de operação.
- Teste de backend novo ou alterado.

## Quando não usar

- Especificação, clarificação, plano ou tarefas de funcionalidade: use Speckit (`/speckit-*`).
- Tela, consulta TanStack Query ou cliente HTTP: skill `frontend`.
- Publicação, Dokploy, cópias e restauração: `docs/operacao/` (publicacao.md, recuperacao.md).

## Mapa rápido do repositório

- `backend/src/App.Api/`: endpoints por área (`Access`, `Health`, `Tenancy`, `Modules`...),
  Problem Details, OpenAPI e middlewares. Handlers enxutos.
- `backend/src/Platform.Application/`: casos de uso, portas, DTOs `Requisicao*` e `Validador<Requisicao*>`.
- `backend/src/Platform.Domain/`: regras, `Results/` (`Resultado<T>`, `Erro`), `Identifiers/`, `Time/`.
- `backend/src/Platform.Infrastructure/Persistence/`: `AcessoTenantDbContext`, mappings e migrations
  (`TenantAccess/`), factory de design time (`DesignTime/`).
- `backend/src/Platform.Modules/` e `App.Composition/`: contrato e lista única de módulos (ADR 0005).
- `backend/src/Platform.Operations/`: CLI de operação de acesso (ADR 0002).
- `backend/tests/`: `Common` (`RelogioControlavel`, certificados), `Platform.UnitTests`
  (inclui `Architecture`), `Platform.IntegrationTests` (`Fixtures`, `Support`, Testcontainers),
  `Platform.ContractTests` (documento OpenAPI e interface servida), `Modules` (módulo sintético).

## Convenções base

- Erros pela ADR 0003: entrada malformada → 400 `INPUT_INVALID`; regra esperada → `Resultado<T>`
  com código do catálogo `Erros<Modulo>`; falha inesperada → exceção `Excecao*`. Critério 409 × 422
  da ADR 0003 D5. Nada de envelope próprio.
- Validador sem banco, sem relógio e sem `MustAsync`; o teste de arquitetura confere.
- Instante atual só por `TimeProvider`; `DateTimeOffset` UTC em `timestamptz`.
- Toda resposta possível da rota declarada nos metadados (`Produces`/`ProducesProblem`) e no
  contrato versionado (`specs/001-fullstack-foundation/contracts/openapi.json` ou o do módulo).
- Nomenclatura da Constituição IX: Português Técnico, prefixo `Id`, `FkId<Entidade>[Papel]` só
  na persistência, tabelas em snake_case, `.HasComment(...)` em campo persistido.
- Dependência nova só com justificativa aprovada (Constituição X), versão em `Directory.Packages.props`.

## Checklist de implementação

1. Localize a camada dominante da mudança e leia a instrução por caminho correspondente
   (`csharp-review`, `data-migrations-review`, `tests-backend-review`).
2. Procure o padrão existente na mesma área antes de criar tipo, helper ou fixture.
3. Escreva ou ajuste o teste primeiro quando houver mudança de comportamento.
4. Contrato HTTP mudou: atualize o `openapi.json` versionado e `frontend/src/api/tipos.ts` juntos.
5. Migration nova: siga `data-migrations-review` e o roteiro de `docs/operacao/publicacao.md`
   (passo privilegiado, se houver).
6. Feche com a validação proporcional ao impacto e informe o que rodou e o que não rodou.

## Validação mínima

```bash
dotnet build backend/Boilerplate.slnx --no-restore
dotnet format backend/Boilerplate.slnx --verify-no-changes --no-restore --include <arquivos>
dotnet test --project backend/tests/<Projeto>/<Projeto>.csproj --filter-class <Classe>
```

Gates completos (dependência, MSBuild, CPM ou fundação compartilhada): ver "Comandos canônicos"
em `.github/copilot-instructions.md`. Testes de integração exigem Docker em execução.

## Fronteira com outras skills

- Mudança que cruza backend e frontend (contrato HTTP): esta skill conduz o contrato; a skill
  `frontend` cuida dos tipos e telas.
- Revisão do que está em stage: prompt `revisar-staged`.
