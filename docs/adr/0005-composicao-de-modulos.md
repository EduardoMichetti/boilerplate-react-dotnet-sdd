# ADR 0005: Composição de módulos em compilação

**Data**: 2026-11-25
**Status**: aceita (2026-11-25, mantenedor, gate Q0 — T172 em
[tasks.md](../../specs/001-fullstack-foundation/tasks.md)).
**Contexto**: [plano L3](../../specs/001-fullstack-foundation/plan.md),
[research D27–D29, D32 e D34](../../specs/001-fullstack-foundation/research.md#revisão-l3--2026-11-23),
[operations.md §7 e §9](../../specs/001-fullstack-foundation/contracts/operations.md),
[ADR 0002](0002-sessoes-e-operacao-acesso-local.md),
[ADR 0003](0003-tratamento-de-erros-e-validacao.md).

## Contexto

FR-017 a FR-019 e SC-004 exigem que cada produto derivado do boilerplate inclua ou
omita módulos de negócio sem alterar a fundação: o mesmo catálogo de permissões na API e
no host operacional, permissões e contratos de módulo validados na inicialização,
dependências entre módulos por contrato com versão maior, e a fundação (inclusive o
OpenAPI servido) idêntica com e sem módulos. A spec veda seleção de módulos em runtime
(configuração, feature flag, plugin em diretório). Na L3 nenhum módulo real existe; um
módulo sintético de teste prova o mecanismo.

## Decisão

### 1. Seleção em compilação por uma lista única (D27)

- Projeto `Platform.Modules` (`net10.0`, `FrameworkReference Microsoft.AspNetCore.App`,
  referências a `Platform.Application` e `Platform.Domain`): abstração `IModulo`,
  `DeclaracaoModulo`, `ContratoModulo`, `DependenciaContrato`,
  `ValidadorComposicaoModulos`, `CatalogoPermissoesEfetivo : ICatalogoPermissoes`,
  `ExcecaoComposicaoModulos`, `FiltroExigirPermissao` e o contrato da fundação
  `foundation.autorizacao` v1.
- Projeto `App.Composition` (referência só a `Platform.Modules`) com a **lista única** de
  módulos do produto — vazia na base. Incluir um módulo = referenciar seus projetos e
  acrescentá-lo à lista; omitir = remover a referência.
- `App.Api` e `Platform.Operations` registram os módulos por `App.Composition`. A
  validação roda depois do `Build()` (permitindo que a fábrica de testes acrescente o
  módulo sintético) e falha a inicialização com exit code não zero.
- Cada módulo = `<Modulo>.Contracts` (declaração estática e contratos públicos) +
  `<Modulo>` (implementação). A implementação só referencia `Platform.Modules`,
  `Platform.Application`, `Platform.Domain` e `*.Contracts` de outros módulos.
  *(Decidido em 2026-11-27, G40 em [tasks.md](../../specs/001-fullstack-foundation/tasks.md):
  pastas físicas em inglês (Constituição IX) — `Platform.Modulos` → `Platform.Modules`,
  `App.Composicao` → `App.Composition` e `<Modulo>.Contratos` → `<Modulo>.Contracts`,
  aplicados pela T226 junto da atualização deste texto. O nome do próprio módulo
  (`<Modulo>`, id) não é traduzido; tipos como `IModulo` e `ValidadorComposicaoModulos`
  continuam em Português Técnico.)*
- **Lado do frontend**: [ADR 0007](0007-casca-autenticada-e-modulos-no-frontend.md)
  (aceita em 2026-11-26) espelha esta lista em `frontend/src/app/composicao.ts`, com o
  mesmo id, a mesma fronteira (capacidade de negócio) e as mesmas dependências, a partir
  do primeiro módulo de negócio real; na L3 não há módulos no frontend.
- Endpoints de módulo em `/api/v1/modules/{idModulo}/…` (prefixo próprio, sem colisão
  de id como `me` com rotas da fundação), na ordem tenant → marcador → sessão →
  corpo/validação → CSRF → instalação ativa → permissão declarada vigente → registro de
  uso (L2.1) → handler (operations §7).

### 2. Regras da declaração e códigos de falha (operations §9)

| Código | Condição |
|---|---|
| `MODULO_ID_INVALIDO` | id fora de `^[a-z][a-z0-9-]{1,31}$` |
| `MODULO_ID_RESERVADO` | id `foundation` (ampliado para os ids reservados da [ADR 0007 §5](0007-casca-autenticada-e-modulos-no-frontend.md#5-rotas-de-módulo-id-modulo) quando entrar o mecanismo de módulos do frontend) |
| `MODULO_DUPLICADO` | id repetido |
| `MODULO_DADOS_NAO_SUPORTADOS` | declaração de dados não vazia (L3) |
| `PERMISSAO_PREFIXO_INVALIDO` | permissão sem prefixo `<id>.` ou fora do formato |
| `PERMISSAO_DUPLICADA` | código repetido no catálogo efetivo |
| `PERMISSAO_DESCRICAO_INVALIDA` | descrição pt-BR ausente, vazia, >200 caracteres, com espaços nas pontas ou caracteres de controle — fundação ou módulo |
| `CONTRATO_INVALIDO` | id de contrato fora de `<id>.<nome>` ou versão maior < 1 |
| `CONTRATO_DUPLICADO` | id de contrato publicado por mais de um módulo |
| `DEPENDENCIA_NAO_ATENDIDA` | contrato exigido ausente ou com versão maior diferente |
| `DEPENDENCIA_CICLICA` | ciclo entre módulos, inclusive auto-dependência |

O diagnóstico de falha contém somente o código e os ids declarados, nunca stack ou
configuração. Erros de negócio de módulo seguem a ADR 0003 (`<MODULO>_<REGRA>`, 422).

### 3. Módulos sem dados na L3

A declaração de dados de um módulo deve ser vazia (`MODULO_DADOS_NAO_SUPORTADOS`).
Esquema, migrations e retenção por módulo ficam para quando houver o primeiro módulo de
negócio, com decisão própria.

### 4. Código de permissão com hífen e concessões inertes (D28, revisada por D32)

- Formato `^[a-z][a-z0-9-]*(\.[a-z][a-z0-9]*)+$`, ≤128, em
  `CodigosPermissao.PadraoFormato` e no CHECK do banco — o CHECK entra na **migration
  inicial única regenerada** (D32), sem migration aditiva, porque nenhuma versão foi
  publicada.
- `permissao conceder` exige código do catálogo efetivo (fora →
  `PERMISSAO_DESCONHECIDA`); `permissao revogar` aceita código de formato válido
  existente na conta, mesmo fora do catálogo (permite limpar concessões inertes), com
  auditoria normal.
- Concessão de módulo omitido fica **inerte**: não autoriza, não aparece em `/context` e
  não é apagada automaticamente.

### 5. Descrição pt-BR declarada em código (D34)

Toda permissão é uma `DefinicaoPermissao(Codigo, Descricao)` declarada em código:
fundação em `CodigosPermissao.Definicoes` (`foundation.context.read` → "Consultar o
próprio contexto de acesso"), módulos em `DeclaracaoModulo.Permissoes`. Descrições não
são persistidas. `GET /api/v1/context` ganha `permissionDetails: [{ code, description }]`
(aditivo, ordenado por `code`, só permissões efetivas) e `modules` (ids e contratos);
`permissions` é mantido para compatibilidade com o consumidor L2.

### 6. OpenAPI só da fundação e SC-004 (D29)

- O grupo de rotas de módulos usa `ExcludeFromDescription`: o `/openapi/v1.json`
  servido não anuncia módulos a anônimos e é **idêntico** (após normalização) nas
  variantes sem e com módulo. Contratos de módulo ficam em `contracts/openapi.json` dentro
  da pasta do módulo.
- Módulo sintético em `backend/tests/Modules/Teste.ModuloSintetico` e
  `Teste.ModuloSintetico.Contracts` (id `teste-sintetico`, permissão
  `teste-sintetico.eco.ler`, dependência de `foundation.autorizacao` v1, operação
  `GET /api/v1/modules/teste-sintetico/eco`), registrado **somente** pela fábrica de
  testes.
- **"Solução e imagem distribuídas"** (SC-004) = projetos de `backend/src/**`, saída de
  `dotnet publish` e imagens `api`/`operations`. O projeto sintético pode constar da
  `.slnx` sob a pasta de testes; o CI verifica pelo grafo de referências e pela listagem
  das imagens que nada de `backend/tests/**` entra no que é distribuído.

### 7. Imagem `operations` em base `aspnet`

Como `Platform.Modules` referencia o framework ASP.NET Core (filtros e grupos de rotas),
a imagem `operations` passa de `runtime:10.0.12` para `aspnet:10.0.12` (10.0.15 desde G36; 10.0.16 desde G46). O host
operacional continua **sem** servidor HTTP: o teste de arquitetura garante que
`Platform.Operations` não inicia Kestrel.

## Alternativas consideradas

- **Descoberta por reflexão ou plugins em diretório**: seleção em runtime, vedada pela
  spec. Rejeitado.
- **Feature flags por configuração**: vedado na L3. Rejeitado.
- **Declaração sem ASP.NET + segunda lista de implementações na API**: dois pontos de
  edição e risco de catálogos divergentes entre API e operador. Rejeitado.
- **Rotas `/api/v1/{idModulo}`**: colisão com rotas da fundação. Rejeitado.
- **Proibir hífen no id de módulo**: contraria a spec. Rejeitado.
- **Migration aditiva para o CHECK com hífen**: desnecessária sem versão publicada
  (D32). Rejeitado.
- **Apagar concessões ao omitir módulo**: vedado pela spec. Rejeitado.
- **Documento OpenAPI por módulo servido pela instância ou filtro por tag**: revela
  módulos anonimamente / frágil. Rejeitado.
- **Transformar `permissions` em objetos ou tabela de descrições no banco/interface**:
  quebra o consumidor L2 / dado de código órfão ao omitir módulo. Rejeitado (D34).

## Consequências

- API e operador compartilham o mesmo catálogo efetivo por construção; uma composição
  inválida não sobe em nenhum dos dois hosts.
- A fundação muda só por campos aditivos (`modules`, `permissionDetails`; FR-021), com
  `openapi.json` promovido junto da implementação.
- Incluir/omitir módulo exige rebuild e nova imagem — aceito, pois a seleção é por
  produto, não por instalação.
- A imagem `operations` cresce para a base `aspnet` (alguns MB), sem abrir porta.
- Módulos com dados exigirão uma decisão futura (esquema, migrations, retenção).

## Verificação

- Testes de arquitetura bloqueantes: cada código da tabela com declarações sintéticas;
  referências permitidas por camada; `backend/src/**` sem referência a
  `backend/tests/**`; `Platform.Operations` sem servidor HTTP.
- Testes de integração: catálogo efetivo na API e no operador; concessão inerte; ordem de
  filtros das rotas de módulo; `/context` com `modules` e `permissionDetails`.
- SC-004: OpenAPI servido idêntico sem/com o módulo sintético; grafo de referências e
  listagem das imagens `api`/`operations` no CI.
