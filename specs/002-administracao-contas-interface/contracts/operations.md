# Contracts: API de contas e operação restrita — L5

**Date**: 2026-12-15 | **Status**: alvo L5, não implementado.
**Base**: [operations.md da 001](../../001-fullstack-foundation/contracts/operations.md) (§4
contrato HTTP, §5 host operacional, §9 composição, §10 L4). Tudo o que não está aqui continua
como lá. **References**: [plano](../plan.md), [pesquisa](../research.md) D57–D65,
[modelo](../data-model.md), [contrato alvo](openapi-alvo.json), [interface](ui.md).

## 1. Promoção do contrato

O contrato alvo ([openapi-alvo.json](openapi-alvo.json), 2.5.0) não é servido. Cada bloco
promove suas operações para `specs/001-fullstack-foundation/contracts/openapi.json` no mesmo
conjunto de trabalho da rota (G33), regenera `frontend/src/api/contrato.gen.ts` (D52) e
incrementa a versão menor:

| Versão | Bloco | Conteúdo |
|---|---|---|
| 2.4.0 | perfis e própria conta | `listProfiles`, `updateCurrentUser`, `updateThemePreference`, `changeOwnPassword`; `CurrentUser` com `profile`, `themePreference`, `passwordStatus`; `PASSWORD_CHANGE_REQUIRED` e `AUTH_PASSWORD_EXPIRED` |
| 2.5.0 | contas | `listAccounts`, `getAccount`, `createAccount`, `correctAccount` e os sete comandos |

`VersaoContratoVigente` do teste de contrato acompanha cada promoção.

## 2. Ordem de validação (estende §4 da 001 e G31)

Rotas de contas, perfis e própria conta, nesta ordem
([D61](../research.md#d61--ordem-das-verificações-e-limite-de-taxa-fr-052-fr-056)):

1. `X-Tenant-Id` e marcador → 400 `TENANT_REQUIRED` / 403 `TENANT_ACCESS_DENIED`;
2. sessão → 401 `AUTH_REQUIRED`;
3. corpo e parâmetros (desserialização rígida, FluentValidation) → 400 `INPUT_INVALID`;
4. CSRF (mutações) → 400 `CSRF_INVALID`;
5. instalação ativa → 409 `TENANT_UNAVAILABLE`;
6. senha provisória pendente, fora da lista permitida → 403 `PASSWORD_CHANGE_REQUIRED`;
7. permissão do perfil → 403 `TENANT_ACCESS_DENIED`;
8. limite de taxa (mutações) → 429 `RATE_LIMITED` + `Retry-After`;
9. registro de uso da sessão (só requisição aceita até aqui);
10. handler: conta-alvo (404 `CONTA_NAO_ENCONTRADA`), regras (409/422), gravação + histórico.

Nada da conta-alvo é lido antes do passo 7. Recusa nos passos 1–8 não renova a sessão.

**Lista permitida com senha provisória** (metadado de endpoint, verificada por teste que
enumera todas as rotas): `GET /api/v1/me`, `GET /api/v1/tenant`, `GET /api/v1/antiforgery-token`,
`DELETE /api/v1/sessions/current`, `PUT /api/v1/me/password`. Rotas de saúde e da interface
estática não são protegidas. Rota protegida nova fica fora da lista por padrão.

## 3. Login e sessão (delta da §4)

- `POST /api/v1/sessions`: além das regras da 001, recusa conta com `BloqueadaEm` (genérico
  `AUTH_INVALID`); com a senha provisória **correta e vencida**, 401 `AUTH_PASSWORD_EXPIRED`
  sem criar sessão e sem contar falha; senha errada segue `AUTH_INVALID` e conta falha.
  Sucesso grava `UltimoAcessoEm` na mesma transação da emissão da sessão.
- Validação da sessão a cada operação: lê também `BloqueadaEm`, `CodigoPerfil` e
  `SenhaProvisoriaAte` na mesma consulta da conta; bloqueio administrativo invalida como
  conta bloqueada (401 `AUTH_REQUIRED`).
- `GET /api/v1/context`: `permissions` e `permissionDetails` passam a ser as permissões do
  perfil (catálogo efetivo), calculadas a cada operação.
- `GET /api/v1/me`: devolve `profile`, `themePreference` e `passwordStatus`.

## 4. Rotas de contas, perfis e própria conta

Operações, corpos, respostas e códigos no [contrato alvo](openapi-alvo.json) e na tabela de
códigos de [D60](../research.md#d60--contrato-http-das-contas-dos-perfis-e-da-própria-conta-fr-053-fr-055).
Regras transversais:

- **Sem escalada**: o autor precisa conter o conjunto do perfil-alvo (criar, trocar perfil)
  e o do perfil atual da conta-alvo (qualquer ação) → 422 `CONTA_ESCALADA_VEDADA`.
- **Própria conta**: comandos de administração sobre a própria conta → 422
  `CONTA_PROPRIA_ACAO_VEDADA` (a própria conta usa `PATCH /me` e `PUT /me/password`).
- **Conta de suporte**: só `block`, `unblock` e `deactivate` → demais 422
  `CONTA_SUPORTE_PROTEGIDA`.
- **Ordem das regras no handler** (determina o código quando várias se aplicam): conta
  existe (404) → própria conta (422) → suporte protegida (422) → escalada (422) → perfil
  desconhecido (422) → desativada (409) → situação já aplicada (409) → primeiro acesso
  concluído (409) → último administrador (409, depois do lock) → e-mail em uso (409) →
  concorrência na gravação (409).
- **Encerrar sessões** dentro de uma ação: revoga todas as sessões vigentes da conta-alvo com
  versão conferida e troca o `SecurityStamp`, na transação da ação e do histórico.
- **Histórico**: exatamente um registro `Sucesso` por ação bem-sucedida, com
  `PapelExecutor = Usuario`, `IdUsuarioAutor`, `IdUsuarioAlvo`, colunas do tipo
  ([data-model §3](../data-model.md#3-accessoperacoes_acesso)); falha ao gravar → rollback e
  503 `DEPENDENCY_UNAVAILABLE`. Recusas não geram registro.
- **Log** (NFR-017): recusa e sucesso registram rota, código, `IdOperacao` e `traceId`;
  nunca e-mail, nome, senha, IP, cookie ou id de sessão. Teste captura o log das rotas de
  contas e procura os valores sintéticos usados.
- **Limite de taxa**: 10 mutações/min por conta autenticada somando as rotas de contas;
  3/min em `PUT /me/password`; janela fixa, fila zero, `PartitionedRateLimiter` nativo.
- **Cache**: `Cache-Control: no-store` em todas (regra existente).

Arquivo de exemplos: `backend/src/App.Api/Accounts/contas.http`, com variáveis
(`{{base}}`, `{{tenantId}}`, `{{csrf}}`), e-mails `@exemplo.test` e senha como variável
sem valor; sem cookie, token ou domínio real (FR-055).

## 5. Host operacional — delta da §5 e da §10.3

```text
conta criar --id-tenant UUID --id-ambiente UUID --email EMAIL --nome-exibicao NOME --perfil CODIGO [--suporte]
conta trocar-perfil --id-tenant UUID --id-ambiente UUID --id-usuario UUID --perfil CODIGO
conta desativar --id-tenant UUID --id-ambiente UUID --id-usuario UUID [--motivo MOTIVO]
conta reativar --id-tenant UUID --id-ambiente UUID --id-usuario UUID
conta desbloquear --id-tenant UUID --id-ambiente UUID --id-usuario UUID
conta redefinir-senha --id-tenant UUID --id-ambiente UUID --id-usuario UUID
conta revogar-sessoes --id-tenant UUID --id-ambiente UUID --id-usuario UUID
sessao limpar | sessao revogar-todas | acesso revisar   (inalterados, salvo a saída de acesso revisar)
permissao conceder | permissao revogar                  (substituídos, ver abaixo)
```

`MOTIVO` ∈ `desligamento`, `afastamento`, `suspeita-uso-indevido`, `outro`. `CODIGO` = código
de perfil do catálogo efetivo.

| Comando | Mudança | Registro | Códigos novos |
|---|---|---|---|
| `conta criar` | `--perfil` obrigatório; `--suporte` só com `administrador`; senha (prompt/pipe, G32) gravada como **provisória** (+7 dias); `PrimeiroAcessoConcluido = false` | `CriarConta` com `CodigoPerfilNovo` | `PERFIL_DESCONHECIDO`, `SUPORTE_EXIGE_ADMINISTRADOR` |
| `conta trocar-perfil` | **novo**; encerra as sessões; trava de último administrador; vale também para a conta de suporte (perfil só pode ser `administrador` enquanto for suporte) | `TrocarPerfil` | `PERFIL_DESCONHECIDO`, `PERFIL_JA_APLICADO`, `ULTIMO_ADMINISTRADOR`, `SUPORTE_EXIGE_ADMINISTRADOR` |
| `conta desativar` | trava de último administrador; `--motivo` opcional | `DesativarConta` com `MotivoSituacao` ou nulo | `ULTIMO_ADMINISTRADOR`, `MOTIVO_DESCONHECIDO` |
| `conta reativar` | lê a **senha provisória nova** (prompt/pipe); a anterior deixa de valer; mantém bloqueio administrativo | `ReativarConta` | `SENHA_FORA_DA_POLITICA` |
| `conta desbloquear` | **novo**; limpa bloqueio administrativo e temporário | `DesbloquearConta` | `SITUACAO_JA_APLICADA` |
| `conta redefinir-senha` | senha gravada como **provisória** (+7 dias); continua removendo lockout | `RedefinirSenha` | — |
| `permissao conceder` / `revogar` | reconhecidos só para falhar com `COMANDO_SUBSTITUIDO` ("use conta trocar-perfil"), saída não zero, **sem conectar ao banco** e sem registro | — | `COMANDO_SUBSTITUIDO` |
| `acesso revisar` | `contas[]` passa a `{ idUsuario, email, nomeExibicao, perfil, perfilConhecido, situacao, motivo, contaSuporte, senhaProvisoria: nenhuma\|pendente\|vencida, ultimoAcessoEm, bloqueadaAte }`; sem `permissoes` | `RevisarAcesso` | — |

Todas as regras da §5 continuam: preflight, papel operador, autoria por login individual
(`PapelExecutor = Operador`), resultado JSON só com código, `negado`/`falha` registrados em
transação separada quando o alvo foi validado, senha nunca em argumento. A CLI pode tudo sobre
a conta de suporte (é o caminho do mantenedor) e é o caminho de recuperação: criar ou promover
um administrador. A regra de último administrador vale para ela (FR-048).

## 6. Preparação de empresa e atualização (guia `docs/operacao/publicacao.md`)

**Empresa nova** (substitui `conta criar` + `permissao conceder`):

1. `conta criar ... --perfil administrador` para o administrador do cliente (senha
   provisória digitada pelo operador, entregue ao cliente por canal próprio);
2. `conta criar ... --perfil administrador --suporte` para a conta de suporte do mantenedor
   naquela empresa (senha guardada no cofre do mantenedor, fora do repositório);
3. conferir com `acesso revisar` (instalação inativa): exatamente duas contas
   `administrador`, ambas `senhaProvisoria = pendente`, uma com `contaSuporte = true`.

**Atualização de empresa existente para a L5**:

1. antes: `acesso revisar` na versão anterior (lista contas e concessões) guardado fora do
   repositório; cópia do banco (ADR 0008);
2. aplicar a migration (perfil `migrations`);
3. `acesso revisar`: toda conta com `perfil = usuario`, concessões ausentes, contagem de
   contas igual;
4. promover a conta escolhida com `conta trocar-perfil --perfil administrador`; criar a
   conta de suporte (passo 2 acima) se ainda não existir;
5. reativar a instalação e conferir a entrada do administrador.

Recuperação de atualização com falha: restauração da cópia (ADR 0008); o `Down` da migration
não é caminho de recuperação ([D63](../research.md#d63--migration-incremental-perfisadministracaocontas-fr-059)).

## 7. Composição de módulos (delta da §9)

- `DeclaracaoModulo.InclusoesPerfil` (opcional) e os códigos `PERFIL_DESCONHECIDO`,
  `PERFIL_PERMISSAO_INVALIDA`, `PERFIL_ADMINISTRADOR_IMPLICITO` no `ValidadorComposicaoModulos`.
- Ids reservados acrescentados: `contas`, `minha-conta`, `trocar-senha`
  (`MODULO_ID_RESERVADO`).
- Módulo de exemplo dos testes ganha uma inclusão no perfil `usuario`, para provar que a
  permissão chega à conta sem migração (FR-038).
