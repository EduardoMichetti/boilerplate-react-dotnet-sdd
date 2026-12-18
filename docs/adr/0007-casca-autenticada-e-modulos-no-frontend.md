# ADR 0007: Casca autenticada e módulos no frontend

**Data**: 2026-11-25
**Status**: aceita (2026-11-26, mantenedor — G37 em
[tasks.md](../../specs/001-fullstack-foundation/tasks.md)). Pontos escolhidos antes, em
2026-11-25: a casca entra na L3; o mecanismo de módulos no frontend entra
com o primeiro módulo de negócio real; rotas de módulo em `/<id-modulo>/…`.
**Contexto**: [ADR 0004](0004-interface-servida-pela-api.md),
[ADR 0005](0005-composicao-de-modulos.md),
[ADR 0006](0006-stack-de-crescimento-do-frontend.md),
[spec — clarificação sobre módulos e AS-012](../../specs/001-fullstack-foundation/spec.md),
[contracts/ui.md](../../specs/001-fullstack-foundation/contracts/ui.md).

## Contexto

A ADR 0005 define módulos **só no backend**, e a spec registra que, na L3, "o frontend
não tem módulos próprios; apenas reflete o que o backend anuncia como habilitado". O
`ui.md` da L3 tem duas rotas (`/entrar`, `/contexto`), com o "Sair" dentro da tela de
contexto, e nenhuma estrutura comum de navegação.

Para o crescimento do projeto faltam três respostas:

1. Como os produtos e os módulos se organizam em repositórios.
2. Onde as telas dos módulos vivem e como se encaixam na interface.
3. Como módulos que dependem uns dos outros (por exemplo, Reservas usa Quartos) evitam
   acoplamento também na interface.

## Decisão

### 1. Repositórios: um por produto, módulos dentro dele

- **Este repositório** é o modelo: só a fundação, sem módulos de negócio.
- Cada **produto derivado** tem **repositório próprio**, criado a partir do modelo
  (spec AS-012: validação fiscal e hotelaria são produtos distintos).
- Dentro do repositório do produto, backend e frontend ficam juntos (monorepo), e cada
  módulo ocupa uma pasta em cada lado, com o **mesmo id**:

  ```
  backend/src/Modules/<Modulo>.Contracts/   declaração, permissões, contratos públicos
  backend/src/Modules/<Modulo>/             implementação
  backend/src/App.Composition/              lista única do backend (ADR 0005)
  frontend/src/modules/<id-modulo>/         telas e lógica de interface do módulo
  frontend/src/app/composicao.ts            lista única do frontend
  ```

  *(Decidido em 2026-11-27, G40: `<Modulo>.Contratos` → `<Modulo>.Contracts` e
  `App.Composicao` → `App.Composition`, aplicados pela T226 com a atualização deste
  bloco. Pastas nomeadas pelo próprio módulo — `<Modulo>/`, `<id-modulo>/` — usam o nome
  de negócio sem tradução; as pastas estruturais em volta e dentro delas são em inglês.)*

- Não há repositório por módulo nem microfrontend com deploy separado. Incluir ou omitir
  módulo continua sendo decisão de compilação, por produto.

### 2. Fronteira de módulo é a capacidade de negócio

- Um módulo é uma **capacidade de negócio**, não uma tela nem uma entidade. Critério:
  *existe produto que use uma parte sem a outra?*
  - Partes que sempre andam juntas formam **um** módulo (com várias telas e vários
    itens de menu).
  - Parte que pode existir sozinha, usada por outra, forma módulos separados **com
    dependência declarada** (`DependenciaContrato`, ADR 0005).
- Exemplo: se todo produto com Reservas tem Quartos, mas existe produto só com Quartos,
  então são dois módulos e **Reservas depende de Quartos**. Se nunca existirem separados,
  são um módulo só ("hospedagem").
- **A dependência tem uma direção.** Se Quartos precisar de informação de Reservas
  ("ocupado até 20/12"), isso seria um ciclo (`DEPENDENCIA_CICLICA`). As saídas são:
  mostrar a informação na tela de Reservas; Quartos oferecer um ponto de extensão que
  Reservas preenche; ou juntar os dois em um módulo. O atrito indica fronteira errada.
- A mesma fronteira e as mesmas dependências valem no backend e no frontend.

### 3. Casca autenticada (L3)

Toda tela autenticada é renderizada dentro de uma **casca** da fundação. A tela de
entrada fica fora dela.

```
┌──────────────────────────────────────────────────────────────┐
│ [Pular para o conteúdo]                                      │
│ Empresa X                              Maria Silva   [Sair]  │  <header>
├───────────────┬──────────────────────────────────────────────┤
│ Meu acesso    │                                              │  <nav> + <main>
│ (L3: só este) │   conteúdo da rota atual                     │
│               │                                              │
└───────────────┴──────────────────────────────────────────────┘
```

- **Cabeçalho** (`<header>`): nome da empresa (`displayName` de `/tenant`), nome do
  usuário (`/me`) e **Sair**. O "Sair" deixa a tela de contexto e passa ao cabeçalho;
  o comportamento de logout não muda (D36).
- **Navegação** (`<nav aria-label="Principal">`): na L3, um único item, "Meu acesso",
  para `/contexto`. Item ativo com `aria-current="page"`. Em telas estreitas, a navegação
  recolhe em um botão "Menu" (`aria-expanded`), sem biblioteca. *(Detalhada em
  2026-11-27, G38: três faixas do Tailwind — ≥ `lg` lateral expandida, `md`–`lg` trilho
  com ícones e "Expandir menu", < `md` botão "Menu" no cabeçalho abrindo um painel abaixo
  da barra; ver [ui.md §2.1](../../specs/001-fullstack-foundation/contracts/ui.md#21-casca-autenticada).)*
- **Conteúdo** (`<main>`): a tela da rota atual (`<Outlet>` do React Router). Trocar de
  tela não recarrega a página.
- Link "Pular para o conteúdo" como primeiro elemento focável (WCAG 2.4.1).
- **Nova entrada (D35)**: `AreaProtegida` (`hidden` + `inert`) envolve a casca
  **inteira**; o diálogo cobre tudo e, ao restaurar, a casca e a tela voltam como
  estavam. Todo módulo herda isso sem código próprio.
- **Estados do `ui.md` §2 na casca**:
  - Contexto, Sem permissão de contexto: dentro da casca, no `<main>`.
  - Empresa indisponível: casca com cabeçalho (empresa e Sair) e **sem** navegação.
  - Página não encontrada: dentro da casca se houver sessão; senão, página simples com
    link para `/entrar`.
  - Carregando, Indisponível, Entrada, Saída por outra aba: fora da casca.
  - Nova versão: aviso sobreposto, como hoje.
- Rotas da L3 inalteradas: `/` → `/contexto`; após login, sempre `/contexto`.

### 4. Módulos no frontend (com o primeiro módulo de negócio real)

Desenho fixado agora, implementado quando entrar o primeiro módulo de negócio.

**Estrutura de um módulo**:

```
frontend/src/modules/<id-modulo>/
  manifesto.ts   id (igual ao do backend), dependências, rotas (carregamento
                 sob demanda) e itens de menu com a permissão de cada um
  publico.ts     ÚNICA porta de entrada para outros módulos: componentes,
                 hooks e tipos que o módulo oferece (ex.: SeletorQuarto)
  rotas.tsx, screens/, components/, api/   internos (pastas em inglês, Constituição IX)
```

*(Ajuste de 2026-11-27, G39: as pastas internas eram `telas/` e `componentes/` e o alias
`@modulos/<id>`; passaram a `screens/`, `components/` e `@modules/<id>` para seguir a
Constituição IX — pastas físicas em inglês — e as pastas já usadas pela fundação.)*

- **Lista única** em `frontend/src/app/composicao.ts`, espelho da `App.Composition`:
  incluir módulo = criar a pasta e acrescentar o manifesto à lista; omitir = remover.
- **Carregamento sob demanda**: as rotas de cada módulo são importadas com `import()`,
  gerando um chunk por módulo, fora do orçamento inicial (NFR-013). Módulo fora da lista
  não entra no build.
- **Dependência só pela parte pública**: um módulo importa de outro **somente**
  `@modules/<id>` (o `publico.ts`; alias igual à pasta física `src/modules/`) e somente se declarou a dependência no manifesto.
  Regras bloqueantes no CI: lint (`no-restricted-imports` para caminhos internos de
  outros módulos) e teste que confere importações × dependências declaradas, ciclos e
  ids duplicados.
- **Coerência com o backend**: teste no CI confere que os ids da lista do frontend e os
  da `App.Composition` são os mesmos. Em runtime, módulo que não aparece em `modules` de
  `/context` não mostra menu nem rotas (defesa em profundidade; pela composição em
  compilação, isso não deve ocorrer).
- **Menu por permissão é só apresentação**: o item de menu de um módulo aparece se o
  código de permissão declarado estiver em `permissions` de `/context`. Isso não é
  decisão de acesso: a API continua respondendo 403, e a tela trata essa resposta. A
  regra "o frontend nunca filtra permissões" (tasks.md, Constituição I) é refinada para
  permitir **esconder navegação** com base na lista devolvida pela API, sem conceder
  nada nem manter tabela própria de permissões.
- Chaves de consulta e stores do módulo começam pelo id do módulo (ADR 0006 §1 e §4).

### 5. Rotas de módulo: `/<id-modulo>/…`

- Cada módulo é dono do primeiro segmento igual ao seu id (`/reservas`,
  `/reservas/nova`, `/quartos/12`).
- **Ids reservados** pelas rotas da fundação e pela superfície servida pela API:
  `foundation`, `entrar`, `contexto`, `api`, `openapi`, `health`, `assets`. O
  `ValidadorComposicaoModulos` passa a rejeitá-los com `MODULO_ID_RESERVADO` (hoje só
  `foundation`), junto do mecanismo do §4. Toda nova rota raiz da fundação entra nessa
  lista.
- *Nota de 2026-12-17 (L5, decisão G47 de
  [tasks.md da 002](../../specs/002-administracao-contas-interface/tasks.md)): a lista
  completa chega ao backend antes do mecanismo do §4. Na Phase 38, uma constante única no
  `ValidadorComposicaoModulos` reserva `foundation`, os seis ids acima e as rotas raiz
  novas da L5 (`contas`, `minha-conta`, `trocar-senha`), todos com `MODULO_ID_RESERVADO` e
  teste. A lista do frontend, com teste de igualdade entre as duas, continua para o
  primeiro módulo de frontend. Esta nota não revisa a decisão.*

### 6. Fora desta decisão

- Módulo compartilhado entre produtos (pacote NuGet/npm privado) e sincronização das
  correções da fundação para os produtos já criados (por exemplo, `git remote upstream`):
  decidir quando houver o primeiro caso real.
- Dados e migrations por módulo: continuam com a ADR 0005 §3.
- Liga/desliga de módulo em runtime: continua vedado (ADR 0005).

## Alternativas consideradas

- **Módulos só no backend, frontend único sem fronteiras**: módulo omitido continuaria
  no bundle de todos os produtos, escondido por condição (contra a FR-018), e o
  acoplamento entre telas de módulos voltaria pela interface. Rejeitado.
- **Um repositório por módulo**: versão, CI e publicação por módulo antes de existir
  reuso real entre produtos. Rejeitado; reavaliar com o §6.
- **Microfrontends com Module Federation**: deploy separado e seleção em runtime, contra
  a composição em compilação. Rejeitado.
- **Um módulo por tela ou por entidade**: dependências cruzadas e ciclos entre telas que
  pertencem à mesma capacidade. Rejeitado (§2).
- **Rotas `/modulos/<id>/…`**: não colidem por construção, mas alongam todas as URLs.
  Rejeitado pelo mantenedor; colisão tratada por ids reservados (§5).
- **Menu montado pelo backend** (endpoint de navegação): leva rótulos e rotas da
  interface para a API. Rejeitado; o backend informa módulos e permissões, e o frontend
  monta a navegação a partir dos manifestos.
- **Casca só com o primeiro módulo**: a L3 manteria o "Sair" na tela de contexto e o
  primeiro módulo mudaria a estrutura de todas as telas. Rejeitado pelo mantenedor.

## Consequências

- A L3 entrega a casca com um item de menu; o primeiro módulo de negócio só acrescenta
  manifesto, pasta e uma linha nas duas listas.
- O estado preservado na nova entrada (D35) e a revalidação (D36) valem para todos os
  módulos sem esforço deles.
- Módulos omitidos não pesam no bundle; cada módulo incluído pesa só quando acessado.
- O desenvolvedor pensa em "módulo X" dos dois lados, com o mesmo id, as mesmas
  dependências e a mesma lista.
- A clarificação da spec "o frontend não tem módulos próprios" passa a valer só para a
  L3; a lista de ids reservados cresce com as rotas da fundação.

## Impacto nos artefatos (ao aceitar)

Aplicado em 2026-11-26 (G37): clarificação de 2026-11-26 na `spec.md`, `contracts/ui.md`
§1–§2, §4–§5, §7 e §9, D39 em `research.md`, `plan.md`, tarefas T221, T224 e T225 e
ajustes de T202, T206, T207, T212 e T213 em `tasks.md`, ADR 0005. O refinamento da regra
sobre permissões no frontend fica registrado nas notas de `tasks.md` e vale quando o
mecanismo de módulos entrar.

- `spec.md`: nova clarificação (casca na L3; módulos de frontend a partir do 1º módulo
  real; rotas `/<id>/…`), mantendo a anterior como histórico.
- `contracts/ui.md` §1–§2: casca, "Sair" no cabeçalho, estados dentro/fora da casca,
  "Pular para o conteúdo", página não encontrada com e sem sessão.
- `plan.md` e `research.md`: decisão nova para a casca e o desenho dos módulos de
  frontend.
- `tasks.md`: decisão nova; tarefas na Q4 (casca, testes de componente e axe) e na Q5
  (E2E com a casca e a nova entrada sobre ela); refinamento da regra sobre permissões
  no frontend (§4), aplicado quando o mecanismo entrar.
- ADR 0005: referência a esta ADR para o lado do frontend e para os ids reservados.

## Verificação

- **L3**: testes de componente da casca (landmarks, "Pular para o conteúdo", item ativo,
  "Sair" no cabeçalho, estados dentro/fora da casca); E2E com axe sobre a casca; E2E da
  nova entrada confirma que a casca inteira fica escondida/inerte e volta intacta.
- **1º módulo de negócio**: lint e teste de fronteiras entre módulos; teste de coerência
  das listas backend × frontend; teste de arquitetura dos ids reservados; orçamento com o
  módulo em chunk próprio.
