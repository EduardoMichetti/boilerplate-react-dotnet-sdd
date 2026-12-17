# Data Model: L5 — perfis, contas pela interface, senha provisória e tema

**Spec**: [spec.md](spec.md) | **Pesquisa**: [research.md](research.md) | **Data**: 2026-12-15

Delta sobre o [data-model da 001](../001-fullstack-foundation/data-model.md). Convenções de
nomes (§2), identificadores (§3), base auditável (§4), data e hora (§5) e congelamento da
migration inicial (§10.6) continuam valendo. Tudo abaixo entra numa única migration
incremental, `PerfisAdministracaoContas` ([D63](research.md#d63--migration-incremental-perfisadministracaocontas-fr-059)).

## 1. Declarações em código (não persistidas)

### Perfil de acesso — `CodigosPerfil` (`Platform.Domain/Access`)

| Código | Nome pt-BR | Permissões efetivas |
|---|---|---|
| `administrador` | Administrador | todo o catálogo efetivo (fundação + módulos compostos), calculado |
| `usuario` | Usuário | `foundation.context.read` + inclusões declaradas pelos módulos |

- Formato do código: `^[a-z][a-z0-9-]*$`, 1–64. Nunca reaproveitado nem renomeado sem
  migração de dados. Produto derivado acrescenta perfis em código, no mesmo formato.
- `CatalogoPerfisEfetivo` (singleton em `Platform.Modules`): código → nome e conjunto de
  permissões, montado na composição a partir de `CodigosPerfil` e das `InclusoesPerfil` dos
  módulos.
- **Administrador ativo** (FR-048): conta com `DesativadaEm` nulo, `BloqueadaEm` nulo e
  perfil cujo conjunto contém todo o catálogo efetivo. Bloqueio temporário por tentativas
  não conta.

### Inclusões de módulo — `DeclaracaoModulo.InclusoesPerfil`

Propriedade opcional: mapa `código do perfil → códigos de permissão do próprio módulo`.
Validação na composição (`ValidadorComposicaoModulos`), códigos novos:

| Código | Regra |
|---|---|
| `PERFIL_DESCONHECIDO` | perfil não declarado em `CodigosPerfil` |
| `PERFIL_PERMISSAO_INVALIDA` | permissão que não pertence às declaradas pelo próprio módulo |
| `PERFIL_ADMINISTRADOR_IMPLICITO` | inclusão no `administrador`, que já recebe tudo |

### Permissões novas — `CodigosPermissao`

| Código | Descrição pt-BR (D34) | Perfil padrão |
|---|---|---|
| `foundation.accounts.read` | Listar e consultar as contas da empresa | Administrador |
| `foundation.accounts.manage` | Criar contas e alterar perfil, situação, senha e sessões | Administrador |

### Enumerações fechadas

| Enum (código) | Valores persistidos (texto) | Contrato |
|---|---|---|
| `PreferenciaTema` | `Sistema`, `Claro`, `Escuro` | `system`, `light`, `dark` |
| `MotivoSituacaoConta` | `Desligamento`, `Afastamento`, `SuspeitaUsoIndevido`, `Outro` | `dismissal`, `leave`, `suspectedMisuse`, `other` |
| `SituacaoConta` (derivada, não persistida) | — | `active`, `blocked`, `deactivated` |
| `SituacaoSenha` (derivada) | — | `definitive`, `provisional`, `provisionalExpired` |
| `EstadoUltimoAcesso` (derivado) | — | `recorded`, `never`, `unknown` |
| `PapelExecutorOperacao` | `Operador`, `Agendador`, **`Usuario`** | — |

## 2. `access.usuarios`

Colunas novas (todas com `/// <summary>` e `.HasComment(...)`):

| Coluna | Tipo / regra | Valor nas linhas existentes |
|---|---|---|
| `CodigoPerfil` | `character varying(64)` não nulo; CHECK `ck_usuarios_codigo_perfil` (`^[a-z][a-z0-9-]*$`). Texto, não FK: o catálogo é código. | `usuario` |
| `PreferenciaTema` | `character varying(16)` não nulo; CHECK `ck_usuarios_preferencia_tema` (`Sistema`, `Claro`, `Escuro`). | `Sistema` |
| `ContaSuporte` | `boolean` não nulo; só a CLI marca, na criação. | `false` |
| `PrimeiroAcessoConcluido` | `boolean` não nulo; vira `true` na primeira troca da senha provisória da criação, nunca volta. | `true` |
| `SenhaProvisoriaAte` | `timestamptz` anulável; preenchido = senha provisória, vence nesse instante. | nulo |
| `UltimoAcessoEm` | `timestamptz` anulável; gravado só no login bem-sucedido. | nulo |
| `BloqueadaEm` | `timestamptz` anulável; bloqueio administrativo vigente. | nulo |
| `MotivoBloqueio` | `character varying(32)` anulável; CHECK do enum `MotivoSituacaoConta`. | nulo |
| `DesativadaEm` | `timestamptz` anulável. | `AtualizadoEm` ou `CriadoEm` quando `EstaAtivo = false` |
| `MotivoDesativacao` | `character varying(32)` anulável; CHECK do enum. | nulo |

CHECKs novos:

| Constraint | Regra |
|---|---|
| `ck_usuarios_desativacao` | `"EstaAtivo" = ("DesativadaEm" IS NULL)` e `"MotivoDesativacao" IS NULL OR "DesativadaEm" IS NOT NULL` |
| `ck_usuarios_bloqueio` | `"MotivoBloqueio" IS NULL OR "BloqueadaEm" IS NOT NULL` |
| `ck_usuarios_suporte_administrador` | `NOT "ContaSuporte" OR "CodigoPerfil" = 'administrador'` (o perfil da conta de suporte não muda pela interface) |
| `ck_usuarios_motivo_bloqueio` / `ck_usuarios_motivo_desativacao` | valores do enum ou nulo |

Índices novos: `ix_usuarios_codigo_perfil`, `ix_usuarios_ultimo_acesso_em`,
`ix_usuarios_nome_exibicao`. A unicidade de `NormalizedEmail` (existente) cobre FR-041,
inclusive desativadas e criação simultânea (violação vira 409 `CONTA_EMAIL_JA_CADASTRADO`).

### Regras derivadas (servidor)

- **Situação exibida**: `deactivated` se `DesativadaEm`; senão `blocked` se `BloqueadaEm`
  ou `LockoutEnd > agora`; senão `active`. `temporaryBlockUntil` = `LockoutEnd` quando
  vigente. `administrativeBlock` = `BloqueadaEm` não nulo (pode coexistir com desativada).
- **Pode entrar / sessão válida**: regra da 001 (`EstaAtivo`, lockout) **e** `BloqueadaEm`
  nulo **e** senha provisória não vencida (vencida só recusa o login; sessão aberta
  continua limitada à lista permitida, D59).
- **Situação da senha**: `definitive` se `SenhaProvisoriaAte` nulo; `provisional` se
  futuro; `provisionalExpired` se passado (relógio do `TimeProvider`).
- **Último acesso**: `recorded` com `UltimoAcessoEm`; `never` se nulo e
  `PrimeiroAcessoConcluido = false`; `unknown` se nulo e `PrimeiroAcessoConcluido = true`
  (conta anterior à L5). Filtros: `never` = estado `never`; `over30`/`over90` =
  `UltimoAcessoEm < agora - 30/90 dias` (estado `unknown` fica fora dos dois).
- **Correção de nome/e-mail pelo administrador**: só com `PrimeiroAcessoConcluido = false`
  (`CONTA_PRIMEIRO_ACESSO_CONCLUIDO` caso contrário). Corrigir o e-mail atualiza `Email`,
  `NormalizedEmail`, `UserName`, `NormalizedUserName` e o `SecurityStamp`.

### Transições

| Ação | Pré-condições (além de permissão, não ser a própria conta, sem escalada) | Efeito | Encerra sessões | Tipo no histórico |
|---|---|---|---|---|
| Criar | e-mail livre; perfil conhecido | conta ativa, provisória +7 dias, `PrimeiroAcessoConcluido = false` | — | `CriarConta` |
| Corrigir dados | não desativada; primeiro acesso não concluído; não suporte | nome e/ou e-mail | não (stamp muda com e-mail) | `CorrigirDadosConta` |
| Trocar perfil | não desativada; perfil diferente; não suporte; último admin | `CodigoPerfil` | sim | `TrocarPerfil` |
| Bloquear | não desativada; sem bloqueio administrativo; motivo; último admin | `BloqueadaEm`, `MotivoBloqueio` | sim | `BloquearConta` |
| Desbloquear | não desativada; algum bloqueio (adm. ou temporário) | limpa bloqueio adm., `LockoutEnd`, `AccessFailedCount` | — (não restaura) | `DesbloquearConta` |
| Desativar | não desativada; motivo; último admin | `DesativadaEm`, `MotivoDesativacao`, `EstaAtivo = false` | sim | `DesativarConta` |
| Reativar | desativada; senha nova na política; não suporte | limpa desativação; senha provisória nova; bloqueio adm. mantido | — | `ReativarConta` |
| Redefinir senha | não desativada; não suporte | senha provisória nova +7 dias; não reabre correção | sim | `RedefinirSenha` |
| Encerrar sessões | não desativada; não suporte | revoga sessões vigentes | sim | `RevogarSessoes` |
| Trocar a própria senha | atual correta; nova diferente e na política; provisória não vencida | hash novo, `SenhaProvisoriaAte` nulo, `PrimeiroAcessoConcluido = true` | todas + sessão nova | `TrocarPropriaSenha` |
| Corrigir o próprio nome | sessão válida sem provisória pendente | `NomeExibicao` | — | `CorrigirProprioNome` |
| Mudar o tema | sessão válida sem provisória pendente | `PreferenciaTema` | — | nenhum |

"Encerra sessões" = revogação de todas as sessões vigentes da conta com versão conferida e
troca do `SecurityStamp`, na mesma transação da ação e do registro (regra da 001). Ações que
podem reduzir administradores ativos tomam `pg_advisory_xact_lock` antes de contar
([D58](research.md#d58--estado-da-conta-e-situação-derivada-fr-040fr-050)).

## 3. `access.operacoes_acesso`

| Coluna | Mudança |
|---|---|
| `PapelExecutor` | aceita `Usuario` |
| `IdUsuarioAutor` | **nova**, UUID anulável, sem FK (como `IdUsuarioAlvo`); conta autenticada autora |
| `LoginOperador` | passa a **anulável** |
| `TipoOperacao` | aceita `BloquearConta`, `DesbloquearConta`, `TrocarPerfil`, `TrocarPropriaSenha`, `CorrigirDadosConta`, `CorrigirProprioNome`; `ConcederPermissao`/`RevogarPermissao` continuam aceitos (registros antigos), não são mais gerados |
| `CodigoPerfilAnterior` / `CodigoPerfilNovo` | **novas**, `character varying(64)` anuláveis; `CriarConta` (só novo) e `TrocarPerfil` (os dois) |
| `MotivoSituacao` | **nova**, `character varying(32)` anulável; `BloquearConta`, `DesativarConta` (anulável na CLI) |
| `NomeAnterior` / `NomeNovo` | **novas**, `character varying(120)` anuláveis; `CorrigirDadosConta`, `CorrigirProprioNome` |
| `EmailAnterior` / `EmailNovo` | **novas**, `character varying(254)` anuláveis; `CorrigirDadosConta` |

CHECKs:

| Constraint | Regra |
|---|---|
| `ck_operacoes_acesso_papel_executor` (substitui) | `Operador`: `LoginOperador` presente e `IdUsuarioAutor` nulo; `Agendador`: idem e `TipoOperacao = 'LimparSessoes'`; `Usuario`: `IdUsuarioAutor` presente, `LoginOperador` nulo e tipo fora de `LimparSessoes`, `RevogarTodasSessoes`, `RevisarAcesso`, `ConcederPermissao`, `RevogarPermissao` |
| `ck_operacoes_acesso_perfil` | colunas de perfil só em `CriarConta`/`TrocarPerfil`; `TrocarPerfil` exige as duas |
| `ck_operacoes_acesso_motivo` | `MotivoSituacao` só em `BloquearConta`/`DesativarConta`; obrigatório em `BloquearConta` com `PapelExecutor = 'Usuario'` e em `DesativarConta` com `Usuario` |
| `ck_operacoes_acesso_correcao` | nome só em `CorrigirDadosConta`/`CorrigirProprioNome`; e-mail só em `CorrigirDadosConta`; `CorrigirDadosConta` exige ao menos um par completo |
| `ck_operacoes_acesso_tipo_operacao` (substitui) | lista anterior + os seis tipos novos |
| `ck_operacoes_acesso_limpeza` | inalterado |

Índice novo: `ix_operacoes_acesso_id_usuario_autor_registrada_em`. Linhas existentes
continuam válidas (todas `Operador`/`Agendador` com `LoginOperador`). Nunca há senha, hash,
ticket, cookie ou dado de sessão em coluna nenhuma.

## 4. `access.permissoes_usuario` — removida

A migration lista nada (a listagem é passo do guia, antes de atualizar) e remove a tabela,
seus índices e constraints, e os privilégios de runtime e operador sobre ela. A exceção de
PK composta da §3 da 001 deixa de existir. Justificativa e plano de recuperação em
[D63](research.md#d63--migration-incremental-perfisadministracaocontas-fr-059).

## 5. Privilégios PostgreSQL (depois da migration)

| Identidade | `access.usuarios` | `access.sessoes_autenticacao` | `access.operacoes_acesso` |
|---|---|---|---|
| `<banco>_runtime` | `SELECT, INSERT, UPDATE` (**+INSERT**) | `SELECT, INSERT, UPDATE` | **`INSERT`** (novo) |
| `<banco>_operador` | `SELECT, INSERT, UPDATE` | `SELECT, UPDATE, DELETE` | `INSERT` |
| `<banco>_agendador` | — | `SELECT, DELETE` | `INSERT` |

Nenhuma identidade tem `UPDATE`/`DELETE` em `operacoes_acesso`. O runtime continua sem DDL e
sem acesso às tabelas auxiliares do Identity. `infra/docker/bps-reaplicar-privilegios.sql`
reflete esta tabela no mesmo conjunto de trabalho; o teste de atualização compara
`information_schema.role_table_grants` com ela.

## 6. Estado da interface (memória da aba)

| Estado | Onde (D54) | Observação |
|---|---|---|
| Sessão (`carregando`, `indisponivel`, `anonimo`, `autenticado`, `reautenticando`, `empresaIndisponivel`, **`trocaSenhaObrigatoria`**) | `ProvedorSessao` | novo estado (D72) |
| `CurrentUser` com `profile`, `themePreference`, `passwordStatus` | `ProvedorSessao` | vem de `/me` |
| Tema aplicado | `data-tema` no `<html>` | escrito só por `aplicarTema` (D67) |
| Lista, detalhe, perfis | TanStack Query (`['foundation','accounts',…]`, `['foundation','profiles']`) | D53 |
| Filtros e página | endereço (`/contas?busca=&situacao=&perfil=&acesso=&ordem=&pagina=`) | normalizados (D54) |

Nada vai ao armazenamento do navegador (D36); `queryClient.clear()` na troca de conta e no
"Sair" (regra existente).
