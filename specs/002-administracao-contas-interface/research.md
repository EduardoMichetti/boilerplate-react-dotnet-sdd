# Research: L5 — administração de contas, tema, responsivo e base compartilhada

**Spec**: [spec.md](spec.md) | **Plano**: [plan.md](plan.md) | **Data**: 2026-12-15

Continua a numeração de [research.md da 001](../001-fullstack-foundation/research.md)
(D1–D51). As decisões da 001 continuam valendo, exceto onde uma decisão abaixo diz que a
revisa. Formato igual ao da 001: **Decision**, **Rationale**, **Alternatives considered**.

Medições e consultas desta pesquisa (2026-12-15): registro npm para versões e peers; tamanho
gzip medido com esbuild (minify, ESM, sobre uma base só com `react` e `react-dom`) dos
componentes realmente usados; varredura do código empacotado por criação de `<style>`;
`npm audit` de uma instalação isolada de cada candidata; geração de tipos do `openapi.json`
vigente com `tsc` 6.0.3 nas opções do projeto. Nada disso foi instalado no repositório.

## Aprovações registradas (2026-12-15 e 2026-12-17)

| Decisão | Aprovado pelo mantenedor no diálogo do plano |
|---|---|
| Privilégio do runtime (2026-12-17) | `INSERT` em `access.usuarios` e `access.operacoes_acesso` (D62) |
| Dados pessoais no histórico (2026-12-17) | Nome e e-mail anteriores e novos no registro, nunca em log (D62) |
| Remoção de `permissoes_usuario` (2026-12-17) | Apagar na migration da L5, com listagem e cópia antes (D63) |
| Limite de taxa (2026-12-17) | 10 mutações de contas/min e 3 trocas da própria senha/min, por conta (D61) |
| Ações destrutivas (2026-12-17) | Só diálogo de confirmação, sem pedir a senha de novo (D61, D65) |
| Prazo da senha provisória (2026-12-17) | 7 dias fixos em código (D59) |
| Pastas novas (2026-12-17) | `ui`, `accounts`, `settings` no frontend; `Accounts` no backend (D68) |
| Branch e commit | `feat/l5-administracao`; spec e plano num commit único, só depois da revisão |
| Tipos do contrato (FR-071) | Gerador próprio, sem dependência nova (D52) |
| Formulários (FR-074) | `@tanstack/react-form` 1.33.6 + `zod` 4.6.7 (D55) |
| Componentes compostos (FR-075) | `@base-ui/react` 1.9.0, sem o Select (D56) |
| Contrato | Alvo completo na pasta da 002; promoção ao `openapi.json` da 001 a cada bloco (D60) |

---

## Revisão L5 — 2026-12-15

### D52 — Tipos do contrato gerados por script próprio (FR-071, revisa ADR 0006 §2)

**Decision**: um script do próprio repositório, `frontend/scripts/gerar-tipos-contrato.mjs`,
só com módulos nativos do Node, lê `specs/001-fullstack-foundation/contracts/openapi.json` e
escreve `frontend/src/api/contrato.gen.ts`:

- um `export type` por esquema de `components.schemas`, com JSDoc tirado de `description`,
  e um cabeçalho com a versão do contrato (`info.version`) e "arquivo gerado: não editar";
- subconjunto suportado: `object` (com `required`, `additionalProperties: false` ou
  mapa tipado), `array`, `string`, `integer`, `number`, `boolean`, `enum` de strings, `$ref`,
  `allOf` com um único `$ref` (usado para dar descrição a uma referência), `nullable`,
  `writeOnly` (mantido como campo comum: as requisições usam os mesmos tipos) e `format`
  só como JSDoc. `not` é ignorado (só aparece no `NonEmptyUuid`). Qualquer palavra-chave
  fora da lista faz o script falhar com o caminho do esquema, para nunca gerar tipo errado
  em silêncio;
- campos fora de `required` viram opcionais (`campo?: T`), coerente com
  `exactOptionalPropertyTypes`;
- `src/api/tipos.ts` passa a reexportar os tipos gerados e a manter só apelidos e tipos
  derivados (`CodigoProblema = ProblemDetails['code']`, `ComposedModuleContract`). Nenhum
  outro arquivo importa `contrato.gen.ts` direto (lint);
- `npm run tipos:gerar` grava; `npm run tipos:verificar` gera em memória e falha se o
  arquivo versionado for diferente. O `frontend-ci.yml` roda `tipos:verificar` junto de
  `tipos`. Teste Vitest do gerador cobre cada construção suportada e a falha por
  palavra-chave desconhecida;
- os tipos das rotas da L5 entram quando cada bloco promove as operações para o
  `openapi.json` da 001 (D60); até lá, o contrato alvo
  ([contracts/openapi-alvo.json](contracts/openapi-alvo.json)) é só referência.

**Rationale**: a ADR 0006 §2 adiou a geração porque o `openapi-typescript` não aceitava o
TypeScript 6. Em 2026-12-15:

| Candidata | Situação |
|---|---|
| `openapi-typescript` 7.13.0 | peer `typescript ^5.x`; a 7.0.0-rc.1 ainda não sai como estável. Instalar exigiria `overrides` ou `--legacy-peer-deps` (proibidos). |
| `@hey-api/openapi-ts` 0.99.0 | aceita TS ≥ 6 e gerou tipos que passam no `tsc` 6.0.3 com `strict`, `exactOptionalPropertyTypes` e `noUncheckedIndexedAccess`. Porém `npm audit` aponta `cross-spawn` 7.0.6 (crítica, fixada por `@hey-api/shared`) e `js-yaml` 4.2.0 (alta, fixada pelo `json-schema-ref-parser` deles): o `npm audit --audit-level=high` do CI falharia, e a correção dependeria de `overrides`. Última versão publicada em 2026-06-22, ainda 0.x. |
| Tipos à mão (hoje) | 8 operações cabem; a L5 leva o contrato a 23 operações e ~35 esquemas. O desvio entre contrato e `tipos.ts` só aparece em teste de integração. |
| Script próprio | ~200 linhas sobre um subconjunto que o contrato já usa; sem dependência, sem peer, sem audit; o CI acusa desvio. |

O contrato é escrito à mão e revisado (G33), com construções simples; um gerador completo
de OpenAPI resolve casos que o projeto não tem. O script não gera cliente HTTP: o
`ClienteApi` continua o único transporte.

**Alternatives considered**: `@hey-api/openapi-ts` (bloqueado pelo audit e sem `overrides`);
esperar o `openapi-typescript` 8 com TS 6 (sem data, e a L5 dobra o contrato agora); manter
à mão com teste que compara chaves (cobre nomes, não tipos nem opcionalidade). Reavaliar
quando o `openapi-typescript` estável aceitar o TS 6: a troca é só do gerador, o arquivo
gerado e os apelidos ficam.

### D53 — Guia de consultas TanStack Query (FR-072, revisa ADR 0006 §1)

**Decision**: regras que valem para toda leitura de dados do servidor, com a lista de contas
como primeiro caso.

1. **Fábrica de chaves por recurso**, no arquivo de consultas do dono, começando pelo dono e
   em níveis: `todas` → `listas` → `lista(filtros)` → `detalhes` → `detalhe(id)`.
   Para contas (dono `foundation`):

   ```ts
   chavesContas.todas            // ['foundation', 'accounts']
   chavesContas.listas()         // ['foundation', 'accounts', 'lista']
   chavesContas.lista(filtros)   // ['foundation', 'accounts', 'lista', filtros]
   chavesContas.detalhes()       // ['foundation', 'accounts', 'detalhe']
   chavesContas.detalhe(id)      // ['foundation', 'accounts', 'detalhe', id]
   chavesPerfis.todos            // ['foundation', 'profiles']
   ```

   `filtros` é um objeto já normalizado (D54: só valores válidos, sem chaves com
   `undefined`), para que a mesma visão gere a mesma chave. Chave nunca contém identidade
   do usuário (a troca de conta continua com `queryClient.clear()`). Lint impede chave
   literal fora dos arquivos `consultas*.ts`.
2. **Opções reutilizáveis** com `queryOptions(...)` exportadas pelo arquivo de consultas
   (`opcoesListaContas(filtros)`, `opcoesConta(id)`, `opcoesPerfis()`); telas usam
   `useQuery(opcoes...)`, e o mesmo objeto serve a `prefetchQuery`/`setQueryData` com tipo
   inferido.
3. **Seletores puros** (`select`) para transformar resposta em modelo de tela (por exemplo,
   rótulos de situação e de último acesso), em arquivo próprio, com teste unitário sem
   renderização.
4. **Paginação sem piscar**: `placeholderData: keepPreviousData` na lista; a tela mostra a
   página anterior esmaecida e um indicador `aria-busy` enquanto a nova chega.
5. **Mutações**: `useMutation` com a função do `ClienteApi`; no sucesso, `setQueryData` do
   `detalhe(id)` com o `AccountDetail` devolvido e `invalidateQueries({ queryKey:
   chavesContas.listas() })` (nunca `todas`, nunca sem chave). Em 409, invalidar o
   `detalhe(id)` para a tela mostrar o estado atual (edge case "visão desatualizada").
   Sem atualização otimista nas contas (a resposta do servidor é a fonte); a única
   otimista da L5 é o tema (D67).
6. **Sem persistência, sem repetição**: continuam `retry: false`, sem refetch automático
   por foco ou reconexão, sem `persistQueryClient` (ADR 0006 §1, D36). `staleTime` padrão
   (0) nas contas: voltar à lista refaz a leitura.
7. **Erros**: a tela trata `ErroApi` pelo `code`; 401 e 403 de plataforma continuam com o
   provedor de sessão (D72).

**Rationale**: é o padrão que a documentação do TanStack Query recomenda para chaves
hierárquicas e o que a instrução de revisão do frontend já exige (fábrica do dono,
invalidação só do prefixo). Fixar agora evita que cada módulo invente o seu.

**Alternatives considered**: chaves soltas por tela (invalidação imprecisa); `@lukemorales/query-key-factory`
(dependência para algo de dez linhas); `useInfiniteQuery` (a spec pede páginas no endereço).

### D54 — Tabela de decisão de estado do frontend (FR-073, completa ADR 0006 §4)

**Decision**:

| Tipo de estado | Onde fica | Exemplos na L5 | Regra |
|---|---|---|---|
| Dados do servidor | TanStack Query | lista e detalhe de contas, perfis, `/context` | nunca copiar para `useState` ou store |
| Sessão e conta autenticada | `ProvedorSessao` (Context) | estado da sessão, `CurrentUser` com `profile`, `themePreference`, `passwordStatus` | a preferência de tema é dado da conta: vem de `/me`, muda por mutação, volta no `/me` seguinte |
| Tema aplicado | atributo `data-tema` no `<html>`, escrito só pelo provedor | `claro`, `escuro` ou ausente (segue o sistema) | efeito de apresentação derivado da sessão (D67); nenhum componente lê o DOM para decidir |
| Endereço | `useSearchParams` / parâmetros de rota | busca, situação, perfil, último acesso, ordem e página da lista; id da conta | lido por função de normalização testada: valor inválido vira o padrão, página inválida vira 1 |
| Local de tela | `useState` / TanStack Form | campos do formulário, diálogo aberto, item com menu aberto | fica na casca da tela, acima das variantes de largura (D68), para não se perder na troca |
| Compartilhado entre telas | Zustand (ADR 0006 §4), store por dono | nenhum na L5 | só com caso real; sem `persist` |

**Rationale**: a spec pede o lugar de cada tipo e, em especial, do tema. A preferência é
dado da conta (FR-063) e precisa estar disponível antes do conteúdo autenticado (FR-064),
exatamente o que o provedor já carrega. Guardar o tema aplicado numa store criaria uma
segunda fonte de verdade.

**Alternatives considered**: tema em store Zustand (duplicaria o `/me`); tema em Context
próprio (mais um provedor para uma informação que já está na sessão); filtros em
`useState` (a spec exige o endereço).

### D55 — Formulários com TanStack Form e Zod (FR-074)

**Decision**: aprovados em 2026-12-15, `@tanstack/react-form` **1.33.6** e `zod` **4.6.7**,
pins exatos em `dependencies`.

- Peers: `@tanstack/react-form` aceita React 17–19 e traz `@tanstack/react-store` 0.11.4;
  `zod` não tem dependências. Nenhum injeta `<style>` nem usa armazenamento do navegador.
  `npm audit` limpo nas duas instalações isoladas.
- Esquema Zod por formulário, no arquivo da tela, com mensagens pt-BR e as mesmas regras
  do servidor (tamanhos, formato de e-mail, política de senha FR-042, confirmação igual).
  O TanStack Form usa o esquema direto (Standard Schema; o antigo
  `@tanstack/zod-form-adapter` é para Zod 3 e não entra).
- **Importação obrigatória `import * as z from 'zod'`**: `import { z } from 'zod'` impede o
  tree-shaking do namespace (medido: +91 KiB contra +24,3 KiB gzip). Regra
  `no-restricted-syntax` no ESLint.
- **Erros do servidor**: 400 `INPUT_INVALID` com `errors` (chaves camelCase) é ligado aos
  campos pelo formulário (`setFieldMeta`/erros de servidor); códigos 409/422 são mapeados
  por formulário para o campo certo (`CONTA_EMAIL_JA_CADASTRADO` → e-mail;
  `CONTA_SENHA_ATUAL_INCORRETA` → senha atual) ou para a mensagem geral. Campos de senha
  são limpos depois de qualquer falha de envio.
- **Validação de resposta**: sem validação em runtime das respostas. A confiança vem dos
  tipos gerados (D52), do teste de contrato do backend e dos E2E contra a stack real.
  Zod fica só para entrada do usuário (e para os parâmetros de endereço, D54).
- Formulário de entrada (`FormularioEntrada`) fica como está: funciona, é coberto pelos E2E
  e está no carregamento inicial. TanStack Form e Zod ficam só nos chunks das telas novas
  (rotas carregadas sob demanda), fora do orçamento inicial.
- Tamanho medido: formulário +15,5 KiB, Zod (namespace) +24,3 KiB, juntos +40,0 KiB gzip,
  todo no chunk de contas/minha conta.

**Rationale**: o cadastro de conta tem quatro campos com confirmação, erros por campo do
servidor e conflitos de estado; a troca de senha e a reativação repetem o padrão. Escrito à
mão, cada tela reimplementaria estado de campo, tocado/sujo, envio e mapeamento de erro. As
duas bibliotecas seguem a linha TanStack já adotada e ficam fora do carregamento inicial.

**Alternatives considered**: manter o padrão manual do `FormularioEntrada` (repetição em
seis formulários); React Hook Form (outro ecossistema; mesma necessidade de validador);
`zod/mini` (+5,1 KiB, mas API funcional menos legível, e o custo fica fora do inicial);
Valibot (menor, mas menos conhecido no time e sem ganho no inicial).

### D56 — Componentes compostos com Base UI (FR-075, revisa ADR 0006 §3)

**Decision**: aprovada em 2026-12-15, `@base-ui/react` **1.9.0** (MIT), pin exato.

Avaliação curta da ADR 0006 §3, com os três critérios bloqueantes:

| Critério | Base UI 1.9.0 | React Aria Components 1.23.0 |
|---|---|---|
| (a) Sem `<style>` em runtime | Menu, AlertDialog e Toast: nenhum. **Select** e **ScrollArea** criam `<style precedence>` (barra de rolagem). | `usePress` (todo botão) e `usePreventScroll` criam `<style>` só com nonce; sob `style-src 'self'` sem nonce, bloqueado com erro de CSP no console. **Reprova.** |
| (b) Orçamento (Select, Menu, diálogo, Toast) | +78,9 KiB gzip | +66,5 KiB gzip |
| (c) axe e teclado WAI-ARIA | a confirmar no E2E da L5 (padrões WAI-ARIA documentados) | não avaliado (reprovado em a) |
| Peers | React 17–19; `date-fns` e `@date-fns/tz` opcionais (não usados) | React 18–19 |

Regras de uso:

- importação **só por subpath** (`@base-ui/react/menu`, `@base-ui/react/toast`); a raiz
  `@base-ui/react` e os subpaths `select` e `scroll-area` ficam vetados por
  `no-restricted-imports`, por causa do critério (a);
- na L5: **Menu** (ações da conta, no detalhe e em cada item da lista) e **Toast** (avisos
  de sucesso das ações). O provedor do Toast fica dentro do chunk das telas de contas e
  minha conta, não na casca;
- **seleção de perfil e filtros** usam `<select>` nativo estilizado (lista curta, sem busca;
  acessível e sem `<style>`);
- **confirmações** usam `<dialog>` nativo (`DialogoConfirmacao` no kit `ui`), como o diálogo
  de nova entrada (ADR 0004 §5), com o efeito sobre as sessões no texto (FR-044);
- E2E da L5 roda com escuta de `console` falhando em mensagem de CSP (critério a) e axe nas
  telas com Menu e Toast (critério c). Se o critério (c) falhar, o componente sai e o caso
  vira nativo ou kit próprio antes do aceite.

**Rationale**: React Aria reprova no critério (a) em todo botão. O Base UI passa com os
componentes que a L5 usa; o Select, o único que injeta estilo, é desnecessário porque a
lista de perfis é curta. A medida de orçamento é do pior caso; com só Menu e Toast, no chunk
das telas novas, o inicial não muda.

**Alternatives considered**: React Aria (reprovado em a); Radix (fora da lista da ADR e
também injeta estilo em alguns componentes); tudo nativo e próprio (menu com teclado e
anúncio de toast corretos custam mais que adotar a biblioteca já prevista); Base UI com
Select (exigiria `'unsafe-inline'` ou nonce de estilo, vetados pela CSP vigente).

### D57 — Perfis de acesso em código, abertos a perfis por empresa (FR-035–FR-039)

**Decision**:

- **Declaração**: `CodigosPerfil` (catálogo fechado em `Platform.Domain/Access`) com
  `administrador` ("Administrador") e `usuario` ("Usuário"). Código no padrão
  `^[a-z][a-z0-9-]*$`, até 64; nunca reaproveitado nem renomeado sem migração de dados (mesma
  regra das permissões).
- **Permissões do perfil**: Administrador = **todo** o catálogo efetivo (fundação + módulos
  compostos), calculado, sem lista. Usuário = `foundation.context.read` + as permissões que
  cada módulo inclui nele. `DeclaracaoModulo` ganha uma propriedade opcional
  `InclusoesPerfil` (código do perfil → códigos de permissão do próprio módulo). Validação
  na composição, com códigos novos no `ValidadorComposicaoModulos`: `PERFIL_DESCONHECIDO`
  (perfil não declarado), `PERFIL_PERMISSAO_INVALIDA` (permissão que não é do próprio
  módulo) e `PERFIL_ADMINISTRADOR_IMPLICITO` (incluir no Administrador, que já tem tudo).
  Produto derivado declara perfis novos na fundação do produto (código), com o mesmo
  formato.
- **Cálculo**: `CatalogoPerfisEfetivo` (singleton, montado na composição, ao lado do
  `CatalogoPermissoesEfetivo`) resolve código → conjunto de permissões. A cada operação, a
  verificação lê `CodigoPerfil` da conta no banco (na mesma consulta da validação da
  sessão) e pergunta ao catálogo; nenhuma permissão é copiada para a sessão ou para
  claims. Perfil gravado que o catálogo não conhece (produto removeu o perfil) = conjunto
  vazio, com aviso no log e na `acesso revisar`.
- **Contas**: `access.usuarios.CodigoPerfil` (texto, não FK). Concessões individuais
  acabam: a tabela `access.permissoes_usuario` é removida (D63).
- **Escalada (FR-039)**: comparação de conjuntos: o autor só atribui perfil cujo conjunto
  esteja contido no seu e só altera conta cujo perfil atual esteja contido no seu
  (`CONTA_ESCALADA_VEDADA`, 422). Vale para qualquer perfil, inclusive futuros.
- **Último administrador (FR-048)**: "administrador ativo" = conta não desativada, sem
  bloqueio administrativo e com perfil cujo conjunto contém **todo** o catálogo efetivo.
  Hoje só o Administrador; no futuro, também um perfil personalizado com tudo, sem mudar a
  regra.
- **Caminho para perfis por empresa (etapa futura, não implementado)**: tabela
  `access.perfis` (`IdPerfil`, nome, permissões em tabela filha) no banco da empresa e coluna
  nova, anulável, `FkIdPerfilPersonalizado` em `usuarios`, com CHECK "exatamente um de
  `CodigoPerfil` e `FkIdPerfilPersonalizado`". As duas mudanças são aditivas: nenhuma conta
  migra, e `CodigoPerfil` continua válido para os perfis em código. O resolvedor do
  catálogo passa a aceitar as duas origens; escalada e último administrador já comparam
  conjuntos. O Administrador continua fixo em código, não editável.
- **Contrato**: `GET /api/v1/profiles` (D60) e `profile` em `CurrentUser`.
- **Permissões novas** (FR-037), descrições pt-BR no padrão D34:
  `foundation.accounts.read` "Listar e consultar as contas da empresa" e
  `foundation.accounts.manage` "Criar contas e alterar perfil, situação, senha e sessões".

**Rationale**: perfil em código mantém a regra "o catálogo é código" (ADR 0005 §4) e faz
uma permissão nova chegar a todas as contas sem migração (FR-038). Comparar conjuntos, em vez
de "perfil X pode atribuir Y", é o que deixa perfis futuros entrarem sem tocar nas regras.

**Alternatives considered**: tabela de perfis já na L5 (porte de uma história inteira,
fora do escopo); `CodigoPerfil` como enum inteiro (impede perfis de produto sem migração);
copiar as permissões do perfil para a conta na troca (perderia o "acrescentou, chegou a
todos"); manter `permissoes_usuario` como exceção (contradiz FR-038).

### D58 — Estado da conta e situação derivada (FR-040–FR-050)

**Decision**: colunas novas em `access.usuarios` (detalhe no [data-model](data-model.md#2-accessusuarios)):

- `CodigoPerfil`, `PreferenciaTema` (`Sistema`, `Claro`, `Escuro`), `ContaSuporte`,
  `PrimeiroAcessoConcluido`, `SenhaProvisoriaAte`, `UltimoAcessoEm`,
  `BloqueadaEm` + `MotivoBloqueio`, `DesativadaEm` + `MotivoDesativacao`.
- `EstaAtivo` fica como está e passa a acompanhar `DesativadaEm` (CHECK
  `EstaAtivo = (DesativadaEm IS NULL)`), para não mexer na validação da sessão e no login da
  001 além do necessário.
- Situação exibida derivada no servidor: `desativada` (DesativadaEm) > `bloqueada`
  (BloqueadaEm ou `LockoutEnd` futuro) > `ativa`. Login e validação de sessão recusam
  `BloqueadaEm` com a mesma resposta genérica de conta bloqueada (AUTH_INVALID / AUTH_REQUIRED).
- Bloqueio administrativo **não** usa o lockout do Identity: o lockout continua sendo só o
  temporário por tentativas (regra da 001), e "desbloquear" zera os dois
  (`BloqueadaEm`, `MotivoBloqueio`, `LockoutEnd`, `AccessFailedCount`).
- `UltimoAcessoEm` é gravado na mesma transação do login bem-sucedido (a 001 já atualiza a
  conta nesse ponto: contador de falhas); conflito de concorrência nessa gravação tenta de
  novo até 3 vezes antes de 503, como as demais gravações de sessão. Nunca gravado por
  requisição comum. Contas existentes ficam nulas com `PrimeiroAcessoConcluido = true`,
  o que a API devolve como `lastAccessState = unknown` ("sem registro"); conta nova sem
  entrada = `never`.
- **Último administrador sob concorrência**: toda ação que pode reduzir administradores
  ativos (trocar perfil, bloquear, desativar; e na CLI os mesmos) abre a transação com
  `pg_advisory_xact_lock(<chave fixa da fundação>)`, conta os administradores ativos
  **depois** do lock e só então altera. Ações que não reduzem não pegam o lock. Teste com
  duas ações simultâneas sobre os dois últimos administradores (SC-012).
- **Conta desativada**: só aceita `reativar`; as demais ações respondem 409
  `CONTA_DESATIVADA` (bloquear uma conta desativada também, para não criar bloqueio
  escondido). Ação repetida (desbloquear sem bloqueio, desativar desativada, trocar para o
  mesmo perfil) = 409 `CONTA_SITUACAO_JA_APLICADA`, sem registro.
- Concorrência por conta: `ConcurrencyStamp` do Identity (já é o token da conta, §4 da 001);
  `DbUpdateConcurrencyException` vira 409 `CONTA_ALTERACAO_CONCORRENTE`, nunca 500.
  Requisições não levam versão: a ação vale sobre o estado atual (edge case).
- `availableActions` no `AccountDetail` é calculado pelo mesmo serviço de regras que
  decide as ações (permissão, própria conta, suporte, situação, escalada, primeiro acesso),
  para a interface não manter regra própria.

**Rationale**: colunas explícitas tornam a situação legível no banco e na `acesso revisar`;
o advisory lock serializa só o caso crítico (poucas ações por minuto), sem `SERIALIZABLE` na
tabela inteira.

**Alternatives considered**: bloqueio administrativo via `LockoutEnd = infinity` (mistura
com o temporário e o desbloqueio do Identity); `SERIALIZABLE` com repetição (mais falhas sob
carga e lógica de repetição em todas as ações); trava de linha nas contas administradoras
(`SELECT ... FOR UPDATE` não cobre a conta que vira administradora ao mesmo tempo).

### D59 — Senha provisória e troca da própria senha (FR-057, FR-058)

**Decision**:

- Senha definida por outra pessoa (criação, redefinição, reativação; interface e CLI) grava
  `SenhaProvisoriaAte = agora + 7 dias` (`TimeProvider`). Troca pela própria pessoa zera o
  campo e marca `PrimeiroAcessoConcluido = true`. Prazo fixo de 7 dias em código (a spec
  não pede configuração; aprovado em 2026-12-17), na constante nomeada
  `RegrasSenhaProvisoria.Validade = TimeSpan.FromDays(7)` em `Platform.Domain/Access`, usada
  pela interface e pela CLI.
- **Login** com senha provisória vencida e **correta** → 401 `AUTH_PASSWORD_EXPIRED`
  (código novo de plataforma), sem criar sessão; senha errada continua `AUTH_INVALID` e
  conta para o bloqueio temporário. Login com provisória vigente cria sessão normal.
- **Sessão com senha provisória**: filtro de endpoint `FiltroTrocaSenhaPendente`, padrão
  **negar**: toda rota protegida recusa com 403 `PASSWORD_CHANGE_REQUIRED` enquanto
  `SenhaProvisoriaAte` não for nulo, exceto a lista permitida, marcada por metadado de
  endpoint: `GET /me`, `GET /tenant` (anônima), `GET /antiforgery-token`,
  `DELETE /sessions/current`, `PUT /me/password`. Teste de arquitetura enumera os
  endpoints e falha se alguma rota protegida sem o filtro não estiver na lista
  (rota nova nasce protegida). Provisória vencida com sessão aberta: a lista permitida
  continua, mas a troca responde 409 `CONTA_SENHA_PROVISORIA_VENCIDA`.
- **`PUT /api/v1/me/password`** `{ currentPassword, newPassword }` → 204 com `Set-Cookie`.
  Na mesma transação: confere a atual (`CheckPasswordAsync`; errada → 422
  `CONTA_SENHA_ATUAL_INCORRETA` e `AccessFailedAsync`; se isso confirmar o bloqueio
  temporário, a regra da 001 revoga todas as sessões, inclusive a atual), confere a
  política (400 por campo) e a diferença (422 `CONTA_SENHA_IGUAL_ATUAL`), grava o hash,
  troca o `SecurityStamp`, revoga todas as sessões da conta (versão conferida), cria a
  sessão nova pelo mesmo caminho do login (inatividade e teto novos) e grava
  `TrocarPropriaSenha` no histórico. Confirmação da nova senha só na interface.
- `CurrentUser.passwordStatus` (`definitive`, `provisional`, `provisionalExpired`) é a
  fonte da interface (D72).

**Rationale**: o filtro padrão-negar é a única forma de garantir SC-018 para rotas que os
módulos ainda vão criar. Emitir a sessão nova na troca evita pedir nova entrada logo depois
de a pessoa digitar a senha (FR-058) e reaproveita a emissão atômica do login (D33).

**Alternatives considered**: não criar sessão com provisória e trocar a senha no próprio
login (fluxo de dois passos sem sessão, CSRF de anônimo e mais estado); permissão especial
"trocar senha" removida das demais (permissões vêm do perfil e não devem depender do estado
da senha); exigir nova entrada depois da troca (contraria FR-058).

### D60 — Contrato HTTP das contas, dos perfis e da própria conta (FR-053, FR-055)

**Decision**: contrato alvo em [contracts/openapi-alvo.json](contracts/openapi-alvo.json)
(23 operações, versão final 2.5.0), gerado a partir do `openapi.json` vigente da 001.

- **Promoção (conflito resolvido)**: o pedido do plano era atualizar o `openapi.json` da 001
  e o `tipos.ts` agora. O teste
  `OpenApiServido_TemExatamenteAsOperacoesEStatusDoContratoPromovido` exige que o contrato
  promovido seja igual ao servido e proíbe `x-planned-only`; atualizar agora quebraria o
  Backend CI até a implementação. Fica valendo o G33: cada bloco promove as próprias
  operações para o `openapi.json` da 001, com os tipos regenerados (D52), no mesmo conjunto
  de trabalho da rota: **2.4.0** (perfis, `PATCH /me`, `PUT /me/theme`,
  `PUT /me/password`, `CurrentUser` com perfil/tema/senha, códigos de plataforma novos) e
  **2.5.0** (contas). Aprovado no diálogo.
- **Rotas** (prefixo `/api/v1`, todas com `X-Tenant-Id`, mutações com `X-CSRF-TOKEN`):

  | Operação | Rota | Permissão | Sucesso |
  |---|---|---|---|
  | `listProfiles` | `GET /profiles` | accounts.read | 200 `ProfileList` |
  | `listAccounts` | `GET /accounts?search&status&profile&lastAccess&sort&page&pageSize` | accounts.read | 200 `AccountPage` |
  | `getAccount` | `GET /accounts/{id}` | accounts.read | 200 `AccountDetail` |
  | `createAccount` | `POST /accounts` | accounts.manage | 201 `AccountDetail` |
  | `correctAccount` | `PATCH /accounts/{id}` | accounts.manage | 200 `AccountDetail` |
  | `changeAccountProfile` | `POST /accounts/{id}/change-profile` | accounts.manage | 200 |
  | `blockAccount` / `unblockAccount` | `POST /accounts/{id}/block` / `unblock` | accounts.manage | 200 |
  | `deactivateAccount` / `reactivateAccount` | `POST /accounts/{id}/deactivate` / `reactivate` | accounts.manage | 200 |
  | `resetAccountPassword` | `POST /accounts/{id}/reset-password` | accounts.manage | 200 |
  | `endAccountSessions` | `POST /accounts/{id}/end-sessions` | accounts.manage | 200 |
  | `updateCurrentUser` | `PATCH /me` | sessão | 200 `CurrentUser` |
  | `updateThemePreference` | `PUT /me/theme` | sessão | 204 |
  | `changeOwnPassword` | `PUT /me/password` | sessão (permitida com provisória) | 204 + cookie |

  Ações como **comandos** `POST /accounts/{id}/<acao>` (e não `PATCH` genérico de
  situação), porque cada uma tem efeito colateral próprio (encerrar sessões, senha nova,
  motivo) e um tipo próprio no histórico. Todas devolvem o `AccountDetail` atualizado
  (alimenta `setQueryData`, D53).
- **Códigos** (ADR 0003, critério 409 × 422):

  | Status | Código | Quando |
  |---|---|---|
  | 404 | `CONTA_NAO_ENCONTRADA` | id inexistente, só depois da permissão |
  | 409 | `CONTA_EMAIL_JA_CADASTRADO` | e-mail normalizado já existe (inclui desativadas e criação simultânea, pelo índice único) |
  | 409 | `CONTA_ULTIMO_ADMINISTRADOR` | a ação deixaria a empresa sem administrador ativo |
  | 409 | `CONTA_SITUACAO_JA_APLICADA` | ação repetida |
  | 409 | `CONTA_ALTERACAO_CONCORRENTE` | concorrência na gravação da conta |
  | 409 | `CONTA_PRIMEIRO_ACESSO_CONCLUIDO` | correção de nome/e-mail depois do primeiro acesso |
  | 409 | `CONTA_DESATIVADA` | ação diferente de reativar sobre conta desativada |
  | 409 | `CONTA_SENHA_PROVISORIA_VENCIDA` | troca da própria senha com provisória vencida |
  | 422 | `CONTA_PROPRIA_ACAO_VEDADA` | ação de administração sobre a própria conta |
  | 422 | `CONTA_PERFIL_DESCONHECIDO` | perfil fora do catálogo |
  | 422 | `CONTA_ESCALADA_VEDADA` | perfil-alvo ou perfil atual da conta com permissão que o autor não tem |
  | 422 | `CONTA_SUPORTE_PROTEGIDA` | ação vedada sobre a conta de suporte |
  | 422 | `CONTA_SENHA_ATUAL_INCORRETA` | troca da própria senha com a atual errada |
  | 422 | `CONTA_SENHA_IGUAL_ATUAL` | nova senha igual à atual |
  | 403 | `PASSWORD_CHANGE_REQUIRED` (plataforma) | sessão com senha provisória fora da lista permitida |
  | 401 | `AUTH_PASSWORD_EXPIRED` (plataforma) | login com provisória vencida e correta |

  Sem permissão: 403 `TENANT_ACCESS_DENIED` (existente), igual com ou sem a conta existir.
  Instalação inativa: 409 `TENANT_UNAVAILABLE` (existente). Motivo ausente, senha fora da
  política, filtro inválido: 400 `INPUT_INVALID` por campo. Catálogo `ErrosConta` em
  `Platform.Application/Access` (ao lado de `ErrosAcesso`), com o teste de unicidade e padrão da ADR 0003.
- **Exemplos**: `backend/src/App.Api/Accounts/contas.http` com placeholders
  (`{{tenantId}}`, `{{csrf}}`, `pessoa@exemplo.test`), sem segredo (FR-055).

**Rationale**: separar o alvo do promovido mantém o CI verde a cada bloco e deixa a revisão do
contrato completo acontecer agora, no plano.

**Alternatives considered**: editar o `openapi.json` da 001 já (quebra o teste de contrato);
marcar operações futuras com `x-planned-only` (proibido pelo teste); um `PATCH` de situação
genérico (mistura efeitos e auditoria).

### D61 — Ordem das verificações e limite de taxa (FR-052, FR-056)

**Decision**: em cada rota de contas, perfis e própria conta, a ordem (extensão do G31):

1. resolução do tenant pelo header e marcador (`X-Tenant-Id`, existente);
2. autenticação da sessão (cookie, versão, stamp, prazo, conta ativa e sem bloqueio);
3. desserialização rígida e FluentValidation do corpo e dos parâmetros (400);
4. CSRF nas mutações (400 `CSRF_INVALID`);
5. `FiltroInstalacaoAtiva` (409 `TENANT_UNAVAILABLE`);
6. `FiltroTrocaSenhaPendente` (403 `PASSWORD_CHANGE_REQUIRED`, D59);
7. `FiltroExigirPermissao` com o perfil lido do banco (403 `TENANT_ACCESS_DENIED`);
8. **limite de taxa** nas mutações (429 `RATE_LIMITED`);
9. `FiltroRegistroUsoSessao` (renova inatividade só de requisição aceita);
10. handler: lê a conta-alvo (404), aplica regras (409/422) e grava com o histórico.

Nenhum dado de conta é lido antes do passo 7 (FR-052). **Limite de taxa** (FR-056): filtro de
endpoint sobre `PartitionedRateLimiter` (nativo do ASP.NET Core, sem pacote), partição pelo
`IdUsuario` autenticado, janela fixa, fila zero: **10 mutações por minuto** somando as rotas
de contas e **3 por minuto** na troca da própria senha. Resposta 429 `RATE_LIMITED` com
`Retry-After`, sem renovar a sessão. Leituras sem limite próprio (já protegidas por sessão e
permissão). Login mantém o limite da 001.

Os números ficam em constantes nomeadas, no padrão do `OpcoesLimiteLogin` da 001: classe
`OpcoesLimiteContas` em `App.Api/Accounts`, com `MutacoesContasPorJanela = 10`,
`TrocasSenhaPorJanela = 3` e `Janela = 1 minuto`, cada uma com `/// <summary>`. Os valores são
fixos em produção e não vêm de configuração. Só a fábrica de testes troca a instância (G11).
Os nomes das políticas ficam em constantes (`PoliticaMutacoesContas`, `PoliticaTrocaSenha`),
como `PoliticaLogin`.

**Rationale**: o limite por conta conta só depois de autenticado e autorizado, então não
serve para enumerar contas; 10/min (aprovado em 2026-12-17) cobre uso normal e corta automação
abusiva de uma sessão roubada. Na troca da senha, o limite soma-se ao bloqueio temporário
para frear adivinhação da senha atual.

**Alternatives considered**: limite por IP (penaliza escritórios atrás de NAT e já existe
no login); sem limite (a ADR 0002 revisada exige mitigação para a superfície nova);
reautenticação a cada ação destrutiva (atrito sem ganho frente a CSRF + sessão revalidada +
auditoria; decisão registrada na revisão da ADR 0002, D65).

### D62 — Histórico de operações com autoria de conta autenticada (FR-051)

**Decision**: `access.operacoes_acesso` (detalhe no [data-model](data-model.md#3-accessoperacoes_acesso)):

- `PapelExecutor` ganha `Usuario`; coluna nova `IdUsuarioAutor` (UUID, sem FK, como
  `IdUsuarioAlvo`); `LoginOperador` passa a anulável. CHECK de coerência: `Operador` e
  `Agendador` exigem `LoginOperador` e `IdUsuarioAutor` nulo; `Usuario` exige
  `IdUsuarioAutor` e `LoginOperador` nulo; `Agendador` só `LimparSessoes` (regra existente).
- `TipoOperacao` ganha `BloquearConta`, `DesbloquearConta`, `TrocarPerfil`,
  `TrocarPropriaSenha`, `CorrigirDadosConta`, `CorrigirProprioNome`. `ConcederPermissao` e
  `RevogarPermissao` ficam no CHECK para os registros antigos e deixam de ser gerados.
- Colunas novas anuláveis: `CodigoPerfilAnterior`, `CodigoPerfilNovo`, `MotivoSituacao`,
  `NomeAnterior`, `NomeNovo`, `EmailAnterior`, `EmailNovo`, cada uma presente só nos tipos
  que a usam (CHECK por tipo). Nome e e-mail são dado pessoal exigido pela spec (FR-044,
  FR-058): ficam só no banco da empresa, nunca em log, e a revisão da ADR 0002 registra isso.
- `IdOperacao` continua a correlação; o `traceId` da requisição vai no log da operação (não
  no registro). Sucesso grava na mesma transação da alteração; falha ao gravar → rollback e
  503. Recusas (permissão, regra, conflito) só no log, com correlação, sem dado pessoal
  (NFR-017).
- O usuário PostgreSQL de **runtime** ganha `INSERT` em `access.operacoes_acesso` e
  `INSERT` em `access.usuarios` (criação de conta pela interface), na migration e em
  `infra/docker/bps-reaplicar-privilegios.sql` no mesmo conjunto de trabalho.

**Rationale**: um só histórico para CLI, agendador e interface mantém a investigação num
lugar (`acesso revisar` e as consultas do guia de operação) e a regra "autoria nunca
genérica".

**Alternatives considered**: tabela separada para operações da interface (duas fontes de
auditoria); guardar o login (e-mail) do autor em vez do id (PII repetida e muda com a
correção de e-mail).

### D63 — Migration incremental `PerfisAdministracaoContas` (FR-059)

**Decision**: uma migration incremental, depois de `20261208125622_PermissoesAgendadorSessoes`
(a inicial continua congelada por hash):

1. colunas novas de `usuarios` com padrão para as linhas existentes (`CodigoPerfil =
   'usuario'`, `PreferenciaTema = 'Sistema'`, `ContaSuporte = false`,
   `PrimeiroAcessoConcluido = true`, demais nulas) e `DesativadaEm` preenchida com o
   `AtualizadoEm` (ou `CriadoEm`) das contas com `EstaAtivo = false`, motivo nulo;
2. CHECKs e índices novos (data-model);
3. colunas e CHECKs novos de `operacoes_acesso`, `LoginOperador` anulável;
4. `DROP TABLE access.permissoes_usuario` (remove a exceção de PK composta da §3 da 001);
5. GRANTs novos do runtime (D62) e retirada dos privilégios sobre a tabela removida.

Nenhuma conta vira Administrador (FR-059): a promoção é `conta trocar-perfil` pela CLI depois
da atualização, descrita no guia com a comparação antes/depois (contas, situação, perfis,
concessões antigas listadas antes do drop).

**Remoção sem fase de compatibilidade (registro do conflito com a regra de revisão)**: a
instrução de migrations pede migração retrocompatível e, para remoção direta, plano de
compatibilidade e rollback. Aqui: (a) a imagem anterior já não roda sobre um banco com a
migration nova (o runtime recusa migration desconhecida, regra da §8 da 001), então manter a
tabela não preserva rollback por imagem; (b) a recuperação de atualização com falha é a
restauração da cópia anterior (ADR 0008, `verificar-restauracao.sh`); (c) a spec manda
remover as concessões (FR-059). Plano: cópia antes da atualização, listagem das concessões no
guia, `Down` existe para desenvolvimento mas não é caminho de recuperação.

Validação (padrão da v2): banco novo (cadeia completa + reaplicação sem efeito); atualização
da versão publicada com dados sintéticos em A e B (contas ativas e desativadas, concessões,
sessões, registros de todos os tipos), migrando só A: contagens preservadas, perfis
`usuario`, concessões removidas, registros antigos válidos nos CHECKs novos, privilégios
exatamente os do data-model, B intacto; imagem `Dockerfile.migrations`; `verificar-restauracao.sh`
sobre uma cópia da v2.

**Rationale**: uma migration por etapa, aditiva onde possível, segue a regra de
congelamento da L4 e mantém um ponto único de validação.

**Alternatives considered**: manter `permissoes_usuario` sem uso por uma versão (não ajuda o
rollback, ver acima, e deixa uma tabela que o código não entende); converter concessões em
perfil automaticamente (FR-059 proíbe promover pela migração).

### D64 — CLI de operação com perfis e senha provisória (FR-050, FR-060)

**Decision** (detalhe em [contracts/operations.md](contracts/operations.md)):

- `conta criar --email --nome-exibicao --perfil <codigo> [--suporte]`: perfil obrigatório;
  `--suporte` exige `--perfil administrador`; senha lida por prompt ou entrada
  redirecionada (G32) e gravada como provisória.
- `conta trocar-perfil --id-usuario <id> --perfil <codigo>`: novo; encerra as sessões;
  respeita o último administrador (`ULTIMO_ADMINISTRADOR`, saída não zero, registro
  `Negado`).
- `conta redefinir-senha`: grava provisória. `conta reativar`: passa a ler a senha
  provisória nova (prompt/pipe), sem desfazer bloqueio administrativo.
- `conta desativar`: respeita o último administrador; motivo opcional `--motivo
  desligamento|afastamento|suspeita-uso-indevido|outro` (sem motivo, o detalhe mostra
  "definido pelo procedimento restrito"). Sobre a conta de suporte, a CLI faz tudo.
- `conta desbloquear --id-usuario`: novo (paridade com a interface e recuperação de
  bloqueio administrativo).
- `permissao conceder` e `permissao revogar`: continuam reconhecidos só para responder
  `COMANDO_SUBSTITUIDO` ("use conta trocar-perfil") com saída não zero, sem conectar ao
  banco e sem registro.
- `acesso revisar`: mostra perfil, situação (com motivo), suporte, senha provisória
  (pendente/vencida) e último acesso; perfil desconhecido do catálogo em destaque.
- Guias e scripts no mesmo conjunto de trabalho: `docs/operacao/publicacao.md` (preparação
  de empresa com cliente + suporte, atualização com promoção e comparação),
  `infra/scripts/preparar-acesso-local.ps1` (`--perfil administrador` em vez de
  `permissao conceder`) e os E2E (trocar a senha provisória no primeiro login).

**Rationale**: a CLI continua o caminho de recuperação (criar ou promover administrador) e
precisa das mesmas regras da interface; manter os comandos antigos como erro explicado evita
roteiro antigo falhar em silêncio.

**Alternatives considered**: remover os comandos antigos (erro genérico "comando
desconhecido" confunde quem segue um guia antigo); `conta reativar` sem senha nova
(contraria FR-046).

### D65 — Revisão L5 da ADR 0002 e do FR-033 (FR-056)

**Decision**: a primeira fase de tarefas (T0) escreve a seção "Revisão L5" da ADR 0002 com:
administração rotineira também pela interface; superfície nova (rotas autenticadas que criam
contas, trocam perfis e redefinem senhas) e mitigações: permissão por operação lida do banco,
CSRF, sessão revalidada a cada operação, sem escalada (comparação de conjuntos), último
administrador com trava, auditoria atômica com autoria de conta, senha provisória com prazo e
filtro padrão-negar, conta de suporte protegida, limite de taxa por conta (D61); **sem**
reautenticação extra nas ações destrutivas (justificativa em D61); runtime ganha `INSERT` em
`usuarios` e em `operacoes_acesso` (antes só a CLI escrevia ali); nome e e-mail anteriores no
histórico. O FR-033 da 001 ganha nota de revisão apontando para FR-056 da 002: administração
rotineira pela interface, permissões só pelo perfil, troca da própria senha.

**Rationale**: a spec exige a revisão explícita; registrar a ausência de reautenticação evita
que ela pareça esquecimento.

**Alternatives considered**: ADR nova em vez de revisão (a 0002 é a dona da regra "operação
de acesso local"; a revisão mantém o histórico num lugar só, como nas revisões L2.1 e L3).

### D66 — ADR 0009: base compartilhada, fundação e módulo (FR-069, FR-070)

**Decision**: ADR 0009 "Base compartilhada, fundação e módulos", escrita na fase T0, coerente
com a ADR 0005 e a ADR 0007 §2 e §4 (não as revisa).

| Categoria | O que é | Backend | Frontend |
|---|---|---|---|
| **Base compartilhada** | biblioteca técnica sem regra de negócio nem acesso a dados | namespaces `Platform.Domain.Results`, `Platform.Domain.Time`, `Platform.Domain.Identifiers`, `Platform.Application.Validation` (lista fechada) | `src/components/ui/`, `src/components/icons/` |
| **Fundação** | capacidades da plataforma (acesso, sessão, contas, tenancy, composição) | demais namespaces `Platform.*`, `App.Api`, `App.Composition` | `src/api`, `src/session`, `src/app`, `src/screens`, demais `src/components` |
| **Módulo** | capacidade de negócio (ADR 0007 §2) | projetos do módulo; dependência só por `<Modulo>.Contracts` | `src/modules/<id>/`; dependência só por `@modules/<id>` |

Regras de dependência:

- base não depende de fundação nem de módulo; no frontend, `ui` e `icons` importam só
  `react`, `react-dom`, `@base-ui/react/*` e a própria base;
- fundação não depende de módulo, exceto o ponto de composição (`App.Composition`;
  `src/app/composicao.ts`);
- módulo depende da base, das portas públicas da fundação (`Platform.Application` portas e
  `Platform.Modules` declaração; `src/api`, `src/session`) e de outro módulo só pela parte
  pública declarada (regra existente);
- código "comum a dois módulos" com regra de negócio não é base: vira módulo próprio com
  dependência declarada (ADR 0007 §2).

Verificações bloqueantes no CI:

- **Backend**: teste em `Platform.UnitTests/Architecture` (ao lado de `LayerDependencyTests`) que varre os arquivos `.cs` das pastas
  da base e falha em `using` de qualquer `Platform.*`/`App.*` fora da base, e teste de que o
  conjunto de namespaces da base é exatamente a lista fechada (pasta nova na base exige
  mudar a ADR). Sem projeto novo nem pacote (NetArchTest dispensado: a varredura de fonte
  basta e segue o estilo de `LayerDependencyTests`). Testes existentes de camada e de
  módulo continuam.
- **Frontend**: `no-restricted-imports` por pasta no ESLint (base sem `@/api`, `@/session`,
  `@/app`, `@/screens`, `@modules/*`; fundação sem `@modules/*` fora de `app/composicao.ts`)
  e teste Vitest que lê as importações dos arquivos da base e falha com qualquer origem fora
  da lista permitida (cobre importação relativa, que o lint por alias não pega).
- Cada regra tem um caso negativo no próprio teste (arquivo de exemplo proibido em
  fixture), para provar que a verificação falha (SC-017).

**Rationale**: a base já existe de fato (`Results`, `Time`, `Identifiers`, `Validation`) e o
kit visual da US10 é o primeiro caso no frontend; nomear e verificar agora evita a pasta
"comum" sem regra.

**Alternatives considered**: projeto `Platform.Shared` (mexe em referências de todos os
projetos sem ganho de verificação); NetArchTest (dependência nova para o que uma varredura
cobre); deixar só convenção (FR-070 exige verificação).

### D67 — Tema claro e escuro sem flash e sem script inline (FR-061–FR-065)

**Decision**:

- **Tokens**: variáveis CSS semânticas em `src/styles/app.css` (`--cor-fundo`,
  `--cor-superficie`, `--cor-texto`, `--cor-texto-suave`, `--cor-borda`, `--cor-primaria`,
  `--cor-perigo`, `--cor-sucesso`, `--cor-aviso`, `--cor-foco`...), registradas no `@theme`
  do Tailwind 4 como cores (`bg-fundo`, `text-texto`...). Valores claros em `:root`; escuros
  em `@media (prefers-color-scheme: dark) { :root:not([data-tema='claro']) { ... } }` e em
  `:root[data-tema='escuro']`. Telas e kit usam só os tokens (lint de classe de cor fixa nos
  arquivos de tela e do kit, por regra `no-restricted-syntax` sobre literais `slate-`,
  `blue-`...).
- `<meta name="color-scheme" content="light dark">` no `index.html` (controles nativos e
  barra de rolagem seguem o tema). Sem script inline: o primeiro quadro vem só do CSS
  (segue o sistema), o que vale para as telas sem sessão (FR-062).
- **Sem flash autenticado**: o provedor de sessão só sai de `carregando` depois do `/me`;
  ao receber a conta, chama `aplicarTema(preferencia)` (`src/session/aplicarTema.ts`) **antes**
  de mudar o estado para `autenticado`. A troca de `data-tema` acontece com a tela de
  carregamento à vista (FR-064). `Sistema` remove o atributo (o `@media` assume e acompanha
  mudanças do sistema sem script). Sair e trocar de conta removem o atributo.
- **Escolha**: `<select>` nativo "Tema" na barra do usuário (Sistema, Claro, Escuro), com
  rótulo visível e valor atual anunciado (FR-062); fica na casca, sem Base UI no
  carregamento inicial. Mutação `PUT /me/theme` otimista: aplica na hora; em falha, volta ao
  anterior e mostra aviso `role="alert"` na barra ("Não foi possível salvar o tema"). Sem
  registro no histórico (FR-063).
- **Outras abas**: passam ao novo tema na próxima revalidação de `/me` (eventos já
  existentes da 001), sem canal novo.
- **Verificação**: E2E com `colorScheme` do Playwright (`light`/`dark`) e preferência salva
  oposta; captura `data-tema` e cor computada do `<main>` no primeiro quadro com conteúdo
  autenticado (SC-014); axe com `color-contrast` nos dois temas em todas as telas.

**Rationale**: CSS com `prefers-color-scheme` resolve o primeiro quadro sem script; o tema
da conta só importa para conteúdo autenticado, que já espera o `/me` atrás da tela de
carregamento. Assim a CSP fica intacta e nada vai ao armazenamento do navegador.

**Alternatives considered**: script inline no `<head>` lendo cookie ou `localStorage`
(proibido pela CSP e por D36); cookie de preferência lido pelo servidor ao servir o
`index.html` (D36 veda cookie de preferência e o `index.html` é estático, ADR 0004); classe
`dark` do Tailwind (mesmo efeito; atributo semântico deixa os três estados explícitos).

### D68 — Telas responsivas, casca fina e kit visual (FR-066–FR-068)

**Decision**:

- **Critério de variante**: separar componente de celular e de computador **só quando a
  estrutura muda** (tabela × cartões, menu de ações inline × menu compacto). Mudança de
  espaçamento, quebra ou colunas fica no CSS responsivo do mesmo componente.
- **Uma variante por vez na árvore**: a variante é escolhida por renderização condicional
  com `useFaixaLargura()` (hook existente em `src/app/shell/faixaLargura.ts`, movido para
  `src/components/ui/`, `matchMedia` + `useSyncExternalStore`); a outra não é montada. Nada
  de esconder por CSS (`hidden lg:block`), que deixa a variante na árvore em alguns
  leitores e duplica ids. Corte: `lg` (1024 px): tabela a partir de `lg`, cartões abaixo.
- **Estado acima das variantes**: busca, filtros, página, campos e diálogo abertos ficam na
  casca da tela ou no endereço (D54); trocar de largura remonta só a apresentação.
- **Casca fina**: `Tela*` busca dados (Query), trata estados (carregando, erro, vazio,
  sem permissão) e orquestra mutações; apresentação em componentes da própria tela
  (`ListaContasTabela`, `ListaContasCartoes`...), sem chamada de API.
- **Kit `src/components/ui/`**: `Botao`, `Campo` (rótulo, ajuda, erro com
  `aria-describedby`), `Selecao` (`<select>` nativo), `Cartao`, `Tabela` (com `<th scope>`),
  `SeloSituacao`, `DialogoConfirmacao` (`<dialog>`), `MenuAcoes` (Base UI Menu),
  `Avisos` (Base UI Toast), `Paginacao`, `EstadoVazio`, `useFaixaLargura`. Só visual: sem
  `ClienteApi`, sem sessão, sem regra (D66).
- Telas existentes (`TelaContexto`, entrada, estados) migram para o kit e os tokens.
- **Lazy**: telas de contas e minha conta por `React.lazy` nas rotas, com
  `IndicadorCarregamento` no `Suspense`; TanStack Form, Zod e Base UI só nesses chunks.
- **Pastas novas** (lista fechada de `verificar-nomes-pastas.mjs`): `ui`
  (`src/components/ui`), `accounts` (`src/screens/accounts`), `settings`
  (`src/screens/settings`: minha conta, trocar senha, troca obrigatória). Backend
  (`TestesNomesPastas`): `Accounts` (App.Api, Application, Infrastructure e testes).
- **Verificação**: E2E em 320 px e 1280 px por tela: `scrollWidth <= clientWidth` no
  documento, presença de cada informação e ação, e contagem única dos nomes acessíveis
  (`getByRole(...).count() === 1`) para as ações e cabeçalhos principais (SC-015); zoom 200%
  simulado por viewport de 640 px com `deviceScaleFactor` 2.

**Rationale**: renderização condicional é a única forma de garantir "anunciado uma vez"
sem depender de cada leitor de tela; o hook já existe e é testado na casca.

**Alternatives considered**: CSS `display:none` nas duas variantes (frágil para ids e
leitores); tabela responsiva única com `display:block` nas células (perde a semântica de
tabela no computador ou cria tabela falsa no celular); container queries para a troca
(boas para estilo, mas a troca de estrutura ainda exige decidir no JS).

### D69 — Falhas da API simuladas no E2E (FR-076)

**Decision**: apoio `e2e/support/falhasApi.ts` com `page.route` sobre `/api/v1/**`:
`simularIndisponivel(page, padrao)` (503 `DEPENDENCY_UNAVAILABLE`), `simularLimiteTaxa`
(429 `RATE_LIMITED` com `Retry-After`) e `simularConflito(page, padrao, code)` (409 com o
código pedido), todos com Problem Details válido (`traceId` de 32 hex) e com `limpar()` que
chama `page.unroute`. Só a resposta é simulada; o restante passa para a stack real. Cenários
de contas: lista indisponível com "Tentar de novo", ação com 429 mostrando o aviso, ação com
409 atualizando o detalhe.

**Rationale**: a instrução de testes do frontend manda mockar só a fronteira HTTP; um apoio
comum evita cada spec montar Problem Details à mão.

**Alternatives considered**: derrubar o PostgreSQL no meio do E2E (lento e afeta outros
specs); variável de ambiente que faz a API falhar (código de teste no produto).

### D70 — Lista de contas no banco e meta de desempenho (FR-043, NFR-014)

**Decision**: consulta única com filtros, `COUNT(*) OVER()` ou contagem separada na mesma
transação, `ORDER BY` + `OFFSET/LIMIT`, sempre com `IdUsuario` como desempate. Busca:
`ILIKE` com escape de `%`, `_` e `\` em `NomeExibicao` e `NormalizedEmail` (termo
normalizado para maiúsculas no e-mail). Índices: `ix_usuarios_codigo_perfil`,
`ix_usuarios_ultimo_acesso_em`, `ix_usuarios_nome_exibicao` (btree). Sem `pg_trgm` na L5:
com 5.000 contas o scan sequencial filtrado fica abaixo da meta; o teste de carga decide.
**Verificação**: teste em `Platform.IntegrationTests/Load` com 5.000 contas sintéticas,
100 medições da primeira página e de buscas variadas pela API, p95 ≤ 1 s no ambiente de
validação (NFR-014).

**Rationale**: paginação no banco é exigida pela instrução de dados; o volume da meta é
pequeno para índice textual.

**Alternatives considered**: `pg_trgm` + GIN (extensão nova no banco e na restauração,
sem necessidade medida); paginação por cursor (a spec pede página no endereço).

### D71 — Rotas da interface e ids reservados (FR-054)

**Decision**: rotas da fundação na casca: `/contas` (lista), `/contas/nova`, `/contas/:id`
(detalhe com ações), `/minha-conta` (nome, tema, link para senha), `/minha-conta/senha`.
Fora da casca, em layout simples: `/trocar-senha` (troca obrigatória). Item "Contas" na
navegação só com `foundation.accounts.read` em `/context`; "Minha conta" e "Trocar minha
senha" na barra do usuário. `contas`, `minha-conta` e `trocar-senha` entram na lista de ids
reservados (backend `ValidadorComposicaoModulos` e frontend), com teste.

**Rationale**: segue a ADR 0007 §5 (módulos em `/<id>/…`) sem colidir com a fundação.

**Alternatives considered**: `/admin/contas` (prefixo sem uso e conflito com o modelo de
módulos); diálogo para a troca obrigatória (exige casca com dados, o que FR-057 proíbe).

### D72 — Estado de troca obrigatória no provedor de sessão (FR-057)

**Decision**: o `ProvedorSessao` ganha o estado `trocaSenhaObrigatoria` (ao lado de
`autenticado`, `reautenticando`...). Entra nele quando `/me` devolve `passwordStatus` diferente
de `definitive`, ou quando qualquer resposta traz 403 `PASSWORD_CHANGE_REQUIRED` (novo evento
`aoTrocaSenhaExigida` no ouvinte de sessão do `ClienteApi`). Nesse estado, o roteador mostra
só `/trocar-senha` (formulário com senha atual, nova e confirmação, regras visíveis, e
"Sair"); a casca e as consultas protegidas não montam. Com `provisionalExpired`, a tela mostra
só a orientação de pedir nova senha ao administrador e "Sair". Sucesso da troca: o cookie novo
já veio na resposta; o provedor refaz `/me` e vai para "Meu acesso" sem nova entrada.
Outras abas da mesma conta recebem 403 na próxima operação e entram no mesmo estado.

**Rationale**: a regra fica no lugar que já decide o que a aba mostra; o servidor continua a
barreira real (D59).

**Alternatives considered**: rota protegida comum que redireciona (montaria a casca e
dispararia consultas antes); guardar "precisa trocar" em armazenamento do navegador (D36).

---

## Conflitos resolvidos

1. **Atualizar o `openapi.json` da 001 e o `tipos.ts` já no plano** × teste de contrato
   promovido e G33 → contrato alvo na 002 e promoção por bloco (D60), aprovado no diálogo.
2. **Geração de tipos por ferramenta** × `npm audit` do CI e proibição de `overrides` →
   gerador próprio (D52), aprovado.
3. **React Aria** × CSP `style-src 'self'` → Base UI sem Select e sem ScrollArea (D56), aprovado.
4. **Remoção de `permissoes_usuario`** × regra de migração retrocompatível → remoção direta
   justificada: rollback por imagem já impossível pela cadeia de migrations, recuperação
   pela cópia, exigência da spec (D63).
5. **Lockout do Identity para bloqueio administrativo** × regra "desbloquear remove os
   dois" e bloqueio temporário da 001 → colunas próprias (D58).
6. **Nome e e-mail no histórico** × "nunca registrar PII" → exigência explícita da spec
   (FR-044, FR-058), só no banco da empresa, nunca em log; registrado na revisão da ADR 0002
   (D62, D65).

## Fechamento da pesquisa L5

Nenhum item do Technical Context fica como NEEDS CLARIFICATION. Dependências novas, todas
aprovadas em 2026-12-15 e com pin exato: `@tanstack/react-form` 1.33.6, `zod` 4.6.7 e
`@base-ui/react` 1.9.0 (frontend). Nenhuma no backend. ADRs a escrever na fase T0: revisão
L5 da 0002 (D65), revisão L5 da 0006 §1–§4 (D52–D56) e ADR 0009 (D66).
