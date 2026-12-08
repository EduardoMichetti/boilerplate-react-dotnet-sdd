# Quickstart: validar a L1, a L2, a L2.1 e a L3

**Date**: 2026-11-05 | **Revisão**: 2026-11-12 (Parada L2-5); 2026-11-23 (roteiro L3 §8–§12, design);
2026-11-24 (roteiro **L2.1** §7.1 — sessão por inatividade + teto absoluto; ajustes L3);
2026-11-30 (L3 implementada: §8–§12 com o roteiro real, T216; seção "Caminho SC-001" a partir
dos achados do teste manual, T219); 2026-12-01 (roteiro de validação **L4** §13–§18, design)
**References**: [plano](plan.md), [modelo](data-model.md),
[operações](contracts/operations.md), [API L2](contracts/openapi.json),
[README](../../README.md).

**Estado atual**: L1 e L2 **implementadas** (Paradas L2-1 a L2-5). Login, sessões,
host `Platform.Operations` e perfil `operations` existem; os comandos abaixo usam os
nomes reais (variáveis G4/G16 do `.env.local`, roles derivadas do banco G6, serviço
`operations`). A matriz §6 é o roteiro de aceite; a evidência da última execução fica
no checkpoint da Phase 18 em [tasks.md](tasks.md). **L2.1 implementada** (sessão por
inatividade + teto absoluto, §7.1; migration inicial regenerada — recriar bancos locais
pela §3); evidência no checkpoint da Phase 22 em [tasks.md](tasks.md). **L3 implementada**
(Phases 23–28: interface servida pela API, composição de módulos, E2E e CI do frontend;
migration inicial regenerada outra vez — recriar bancos locais pela §3); evidências locais
nos checkpoints Q0–Q5 e aceite final (CI verde e SC-001 manual) no checkpoint da Phase 29
em [tasks.md](tasks.md).

## Caminho SC-001: do clone limpo à tela autenticada (só a instalação A)

Comece por aqui se você quer **ver a aplicação funcionando**. São 10 passos para colar em
sequência, **na mesma janela** do PowerShell (Windows PowerShell 5.1 ou PowerShell 7), sem
editar arquivos à mão. As seções §1–§12 abaixo são a referência completa (instalações A e B,
matrizes de aceite, gates); não são necessárias para este caminho.

**Antes de começar**: Git, PowerShell e Docker Desktop instalados, com o Docker rodando
(`docker info` responde sem erro) e a porta 8080 livre. Não é preciso .NET nem Node.js: a API e
a interface são compiladas dentro das imagens.

**Duas credenciais diferentes** aparecem no caminho; não as confunda:

| Credencial | Para que serve | De onde vem |
|---|---|---|
| Login e senhas de infraestrutura (`LOGIN_OPERADOR_ACESSO`, `SENHA_*`) | Só para os containers e os comandos administrativos (`conta criar`, `permissao conceder`). **Nunca** para entrar na tela | Gerados no passo 3, ficam em `infra\.env.local`; você não precisa conhecê-los |
| Conta da interface (`acesso@example.invalid` + a senha que você escolher) | Entrar no navegador | Criada por você no passo 6 |

**1. Clonar** (pasta nova; troque a URL pela do repositório):

```powershell
git clone <url-do-repositório> boilerplate
Set-Location .\boilerplate
```

**2. Variáveis desta sessão** (os ids são os do `infra/.env.example`; se fechar a janela,
cole este bloco de novo):

```powershell
$compose = '.\infra\compose.yaml'
$localA = '.\infra\.env.local'
$tenantA = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
$ambienteA = '11111111-1111-4111-8111-111111111111'
$origemA = 'http://localhost:8080'
```

**3. Criar o arquivo privado `infra\.env.local`** a partir do exemplo, com senhas de
infraestrutura aleatórias (nada é exibido; o arquivo é ignorado pelo Git). A instalação começa
**inativa**, como a migration exige. Se o arquivo já existir, o bloco para sem alterá-lo:

```powershell
if (Test-Path $localA) { throw "$localA já existe. Apague-o só se for descartável ou siga com ele." }
function New-SegredoLocal {
    $alfabeto = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] 32
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    -join ($bytes | ForEach-Object { $alfabeto[$_ % $alfabeto.Length] })
}
$valores = @{
    EstadoTenant                = 'Inativo'
    SENHA_SUPERUSUARIO_POSTGRES = New-SegredoLocal
    SENHA_OWNER                 = New-SegredoLocal
    SENHA_RUNTIME               = New-SegredoLocal
    LOGIN_OPERADOR_ACESSO       = 'appdb_cliente_a_op_local'
    SENHA_OPERADOR_ACESSO       = New-SegredoLocal
}
$exemplo = [System.IO.File]::ReadAllLines((Resolve-Path '.\infra\.env.example').Path, [System.Text.Encoding]::UTF8)
[string[]] $linhas = $exemplo | ForEach-Object {
    $chave = ($_ -split '=', 2)[0]
    if ($_ -notmatch '^\s*#' -and $valores.ContainsKey($chave)) { "$chave=$($valores[$chave])" } else { $_ }
}
[System.IO.File]::WriteAllLines((Join-Path (Get-Location).Path $localA), $linhas, (New-Object System.Text.UTF8Encoding $false))
docker compose --project-name boilerplate-a -f $compose --env-file $localA config --quiet
```

Esperado: nenhuma saída (o `config --quiet` só fala se houver erro).

**4. Construir as imagens e criar o banco do zero.** O `down --volumes` apaga uma instalação A
local anterior (projeto `boilerplate-a`), inclusive o banco; só faça isso com dados descartáveis.
O build leva alguns minutos na primeira vez:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA down --volumes
docker compose --project-name boilerplate-a -f $compose --env-file $localA build api migrations operations
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d --wait postgres
```

**5. Aplicar a migration inicial** (a inicialização de banco vazio é autorizada só nesta
execução, pelo `-e`):

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile migrations run --rm -e Migracoes__PermitirInicializarBancoVazio=true migrations dotnet ef database update --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext -- --tenant-id $tenantA --environment-id $ambienteA
```

Esperado: termina com `Applying migration '…_EsquemaInicialAcessoTenant'.` e `Done.`. Uma
linha `Failed executing DbCommand … __EFMigrationsHistory` antes disso é **normal** num banco
vazio: o EF Core procura o histórico, não encontra e o cria.

**6. Criar a conta da interface.** Escolha a senha **antes**: 12 a 128 caracteres, com
maiúscula, minúscula, dígito e símbolo (ex.: o formato `Exemplo-Sc001-2026`), **sem acentos nem
`~ ^ ´ ¨ "`** (teclas de composição podem gerar caracteres diferentes no terminal do container).
O comando pede `Senha:` e `Confirmação da senha:` **sem mostrar o que é digitado**: escreva a senha
no Bloco de Notas, copie e cole com o botão direito nos dois prompts, e use a mesma cópia no
navegador.

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations conta criar --id-tenant $tenantA --id-ambiente $ambienteA --email acesso@example.invalid --nome-exibicao "Teste A"
```

Esperado: um JSON com `"resultado":"sucesso"` e um `idUsuario`. As linhas
`Cannot load library libgssapi_krb5.so.2` são **inofensivas** (o driver do PostgreSQL procura
Kerberos, não acha e segue com usuário e senha).

**7. Conceder a permissão** (cole o `idUsuario` do JSON quando pedido):

```powershell
$idUsuarioA = Read-Host 'Cole o idUsuario do JSON acima'
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations permissao conceder --id-tenant $tenantA --id-ambiente $ambienteA --id-usuario $idUsuarioA --codigo foundation.context.read
```

Esperado: JSON com `"operacao":"ConcederPermissao"` e `"resultado":"sucesso"`.

**8. Ativar a instalação e subir a API:**

```powershell
$caminhoA = (Resolve-Path $localA).Path
$texto = [System.IO.File]::ReadAllText($caminhoA) -replace '(?m)^EstadoTenant=Inativo', 'EstadoTenant=Ativo'
[System.IO.File]::WriteAllText($caminhoA, $texto, (New-Object System.Text.UTF8Encoding $false))
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d api
foreach ($tentativa in 1..30) { try { Invoke-RestMethod "$origemA/health/ready"; break } catch { Start-Sleep -Seconds 2 } }
```

Esperado: `status` = `ready` (a API leva alguns segundos para subir).

**9. Entrar no navegador** (Chrome, Edge ou Firefox atualizado):

```powershell
Start-Process "$origemA/"
```

A entrada mostra **Cliente A (Exemplo Local)**. Entre com **`acesso@example.invalid`** e a senha
do passo 6 — não com o login de infraestrutura. Esperado: a tela "Meu acesso" com a conta
(Teste A), a empresa, "Sessão válida até HH:MM, ou após 30 min sem uso" (com a data quando a
validade cai em outro dia) e a permissão "Consultar o próprio contexto de acesso —
`foundation.context.read`". **Sair** volta à entrada. Fim do caminho SC-001.

**10. Se a senha não for aceita**: a tela diz só "Email ou senha inválidos." (de propósito).
Confira o email e o Caps Lock. Cinco senhas erradas bloqueiam a conta por 15 minutos, e o login
aceita cinco tentativas por minuto (acima disso, espere um minuto). Em vez de insistir, redefina
a senha (mesmo cuidado do passo 6; a redefinição também desfaz o bloqueio) e entre de novo:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations conta redefinir-senha --id-tenant $tenantA --id-ambiente $ambienteA --id-usuario $idUsuarioA
```

Para encerrar: `docker compose --project-name boilerplate-a -f $compose --env-file $localA down`
(acrescente `--volumes` para apagar também o banco).

## 1. Pré-requisitos e regressão L1 disponível

- PowerShell na raiz do repositório, Git e Docker Linux/Compose v2 responsivo.
- SDK conforme `global.json`: base 10.0.404, roll-forward `latestFeature`, sem preview.
  Runtime/ASP.NET e pacotes permanecem na linha fixada do repositório.
- Ferramentas locais/lockfiles existentes; integração cria PostgreSQL real descartável,
  não usa configuração/dados de produção. Nenhuma senha padrão é necessária.

Executar cada comando separadamente e interromper no primeiro erro:

```powershell
dotnet --version
docker info
dotnet tool restore
dotnet restore .\backend\Boilerplate.slnx --locked-mode
dotnet build .\backend\Boilerplate.slnx --no-restore
dotnet format .\backend\Boilerplate.slnx --verify-no-changes --no-restore
dotnet test --solution .\backend\Boilerplate.slnx --no-restore --minimum-expected-tests 1
```

Esperado: saúde/OpenAPI, erros seguros, persistência/migrations A/B e as cinco rotas
L2 com seus controles, em PostgreSQL real descartável. Histórico e escopo das provas
estão em [tasks.md](tasks.md); a execução acima, não este documento, gera nova evidência.
O `nuget.config` da raiz limpa origens herdadas da máquina e usa somente `nuget.org`
(Central Package Management exige origem única, `NU1507`).

## 2. Preparação L2 (arquivos privados A/B)

> Só quer A funcionando no navegador? Use o [Caminho SC-001](#caminho-sc-001-do-clone-limpo-à-tela-autenticada-só-a-instalação-a).
> Esta seção e as §3–§4 cobrem A e B juntas. A primeira ação é o item 2 (copiar e preencher
> os arquivos privados); os itens 1 e 3–5 são contexto, sem ação. Os segredos de
> infraestrutura são valores que você inventa (só letras e dígitos); `LOGIN_OPERADOR_ACESSO`
> é um nome novo (`^[a-z][a-z0-9_]{0,62}$`, diferente das roles), ex.:
> `appdb_cliente_a_op_<nome>`. Nenhum deles serve para entrar na interface.

1. P0 de [plan.md](plan.md) está aplicado: `infra/docker/init-db.sh` cria
   `<BANCO_APP>_owner`, `<BANCO_APP>_runtime`, o grupo `<BANCO_APP>_operador` e o
   login individual `LOGIN_OPERADOR_ACESSO`; a migration inicial emite os GRANTs por
   tabela. PostgreSQL não é publicado; depuração opcional só no loopback com
   `infra/compose.depuracao.yaml` e `PORTA_POSTGRES_DEPURACAO`. A API nunca usa owner.
2. Copiar `infra/.env.example` para `infra/.env.local` (A) e `infra/.env.b.local` (B)
   e preencher os valores privados (`SENHA_SUPERUSUARIO_POSTGRES`, `SENHA_OWNER`,
   `SENHA_RUNTIME`, `LOGIN_OPERADOR_ACESSO`, `SENHA_OPERADOR_ACESSO`). `IdTenant`,
   `IdAmbiente`, `BANCO_APP`, `PORTA_API` e segredos devem ser distintos; volumes/redes
   já são separados pelo `--project-name`. Não basta trocar o header/argumento de tenant.
3. Key ring por instalação no volume `chaves_protecao_dados`
   (`ProtecaoDados__DiretorioChaves`), com discriminador
   `CodigoAplicacao/IdAmbiente/IdTenant`. Em produção, `ProtecaoDados__ArquivoCertificado`
   e `ProtecaoDados__ArquivoSenhaCertificado` por arquivos privados; sem secrets no Git,
   imagem ou build arguments.
4. Para HTTP local, o Compose já usa **Development + loopback** e cookie
   `bps-session`; fora disso, HTTPS e `__Host-bps-session`.
   Publicação da API restrita ao loopback do host; listener interno do container
   pode usar sua interface de rede. Gateway Docker não precisa ser loopback.
   Nenhum Host/header encaminhado livremente substitui esse isolamento.
5. O perfil `operations` recebe somente o segredo do operador de A ou B;
   cada operador usa login PostgreSQL individual e segredo não compartilhado;
   API não recebe esse segredo. Roles/grants são validados em volumes criados do
   zero (§3); não há volumes L1 a atualizar nem upgrade L1→L2 a provar.

Depois de preparar arquivos privados, validar sem imprimir secrets:

```powershell
$compose = '.\infra\compose.yaml'
$localA = '.\infra\.env.local'
$localB = '.\infra\.env.b.local'
$tenantA = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'
$tenantB = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb'
$ambienteA = '11111111-1111-4111-8111-111111111111'
$ambienteB = '22222222-2222-4222-8222-222222222222'
docker compose --project-name boilerplate-a -f $compose --env-file $localA config --quiet
docker compose --project-name boilerplate-b -f $compose --env-file $localB config --quiet
docker compose --project-name boilerplate-a -f $compose --env-file $localA build api migrations operations
docker compose --project-name boilerplate-b -f $compose --env-file $localB build api migrations operations
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d postgres
docker compose --project-name boilerplate-b -f $compose --env-file $localB up -d postgres
```

Não imprimir `compose config` completo, usar credencial de demonstração como secret
ou apagar volumes para contornar falha. Interromper diante de erro.

## 3. Criar os bancos locais do zero e aplicar a migration inicial

Ambiente **local de desenvolvimento**, sem dados: começar com volumes novos para que
os scripts de banco/grants rodem (o `init-db.sh` só executa na criação do volume).
Este comando só é aceitável aqui, em ambiente local descartável:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA down --volumes
docker compose --project-name boilerplate-b -f $compose --env-file $localB down --volumes
```

Parar ambas as APIs/writers, definir `EstadoTenant=Inativo` nos arquivos privados.
Banco novo vazio aprovado usa `Migracoes__PermitirInicializarBancoVazio=true` uma
vez; reaplicações com marcador correto usam false.

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA stop api
docker compose --project-name boilerplate-b -f $compose --env-file $localB stop api
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile migrations run --rm migrations dotnet ef database update --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext -- --tenant-id $tenantA --environment-id $ambienteA
docker compose --project-name boilerplate-b -f $compose --env-file $localB --profile migrations run --rm migrations dotnet ef database update --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext -- --tenant-id $tenantB --environment-id $ambienteB
```

Esperado: marcador criado e tabelas de contas, permissões, sessões e auditoria
vazias, com colunas `Id*`/`FkId*` e constraints `pk_/fk_/ix_/uq_/ck_` no padrão.
Reaplicar em manutenção não duplica nem perde dados. Histórico com migration fora
da cadeia conhecida é rejeitado como versão desconhecida.
Runtime tentando DDL e alvo A apontando a B falham.
Não gerar migration por cliente nem chamar migration pelo endpoint HTTP.

## 4. Preparar contas/permissões sem painel

Criar uma conta sintética por instalação com o host operacional (perfil `operations`).
Entrar senhas **diferentes** e privadas no prompt sem eco; não incluí-las no comando.
Em automação (G32), a senha e a confirmação podem ir por pipe, em duas linhas da entrada
padrão, com `run --rm -T operations ...` — como faz o roteiro da §10; nunca por argumento,
variável de ambiente ou arquivo.
Guardar os `idUsuario` retornados, não inferi-los de um exemplo.

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations conta criar --id-tenant $tenantA --id-ambiente $ambienteA --email acesso@example.invalid --nome-exibicao "Teste A"
docker compose --project-name boilerplate-b -f $compose --env-file $localB --profile operations run --rm operations conta criar --id-tenant $tenantB --id-ambiente $ambienteB --email acesso@example.invalid --nome-exibicao "Teste B"
$idUsuarioA = Read-Host 'Id de usuario retornado na instalacao A'
$idUsuarioB = Read-Host 'Id de usuario retornado na instalacao B'
docker compose --project-name boilerplate-a -f $compose --env-file $localA --profile operations run --rm operations permissao conceder --id-tenant $tenantA --id-ambiente $ambienteA --id-usuario $idUsuarioA --codigo foundation.context.read
docker compose --project-name boilerplate-b -f $compose --env-file $localB --profile operations run --rm operations permissao conceder --id-tenant $tenantB --id-ambiente $ambienteB --id-usuario $idUsuarioB --codigo foundation.context.read
```

Esperado: resultado JSON/exit code conforme [operations.md](contracts/operations.md)
e auditoria persistida da operação, sem senha/hash/conexão. Operador sem papel
autorizado não muda nada; API/runtime não pode executar esse procedimento.
Ativar A/B (`EstadoTenant=Ativo`; em reaplicações, `Migracoes__PermitirInicializarBancoVazio=false`) e iniciar:

```powershell
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d api
docker compose --project-name boilerplate-b -f $compose --env-file $localB up -d api
$origemA = 'http://localhost:8080'   # PORTA_API de A
$origemB = 'http://localhost:8081'   # PORTA_API de B
Invoke-RestMethod "$origemA/health/live"
Invoke-RestMethod "$origemA/health/ready"
Invoke-RestMethod "$origemB/health/ready"
```

Origens HTTP acima só para o modo local aprovado. HTTPS usa origem/certificado
confiável configurados, sem desabilitar validação TLS.

## 5. Consumidor independente — SC-005

Usar cliente HTTP com cookie jar e os contratos, sem frontend nem código interno.
Exemplo PowerShell para A, em sessão local privada. Não habilitar transcript/log
de requisições com corpo/cookie e não salvar o corpo de login em arquivo:

```powershell
$cabecalhosA = @{ 'X-Tenant-Id' = $tenantA }
$csrf = Invoke-RestMethod "$origemA/api/v1/antiforgery-token" -Headers $cabecalhosA -SessionVariable sessaoA
$credencial = Get-Credential -UserName 'acesso@example.invalid' -Message 'Senha sintetica da conta A'
$corpo = @{
    email = $credencial.UserName
    password = $credencial.GetNetworkCredential().Password
} | ConvertTo-Json -Compress
$cabecalhosA['X-CSRF-TOKEN'] = $csrf.requestToken
try {
    $login = Invoke-RestMethod "$origemA/api/v1/sessions" -Method Post -Headers $cabecalhosA -WebSession $sessaoA -ContentType 'application/json' -Body $corpo
} finally {
    Remove-Variable corpo, credencial
}
$csrf = Invoke-RestMethod "$origemA/api/v1/antiforgery-token" -Headers @{ 'X-Tenant-Id' = $tenantA } -WebSession $sessaoA
$cabecalhosA['X-CSRF-TOKEN'] = $csrf.requestToken
Invoke-RestMethod "$origemA/api/v1/me" -Headers $cabecalhosA -WebSession $sessaoA
Invoke-RestMethod "$origemA/api/v1/context" -Headers $cabecalhosA -WebSession $sessaoA
Invoke-WebRequest "$origemA/api/v1/sessions/current" -Method Delete -Headers $cabecalhosA -WebSession $sessaoA -UseBasicParsing
```

Não prosseguir se uma chamada falhar. Esperado: token CSRF, login 201 com
`tenantId/expiresAt`, identidade/contexto somente A e logout 204.
O replay do cookie capturado **somente na fixture de teste** antes do logout
retorna 401 depois do commit. Não copiar cookies reais para arquivos de evidência.
Remover objetos de credenciais limita sua retenção local, não promete zerar memória.

Repetir com B em outro jar. Portas no mesmo hostname não isolam cookies:
usar jars separados mesmo em localhost; o teste cruzado reenvia deliberadamente
cookie de A para B e deve falhar. Headers/respostas não contêm conexão ou senha.
O documento servido em `/openapi/v1.json` deve corresponder ao contrato promovido
L2, sem `x-planned-only=true` e sem operações ausentes da implementação.

## 6. Matriz de aceite L2

| Cenário | Resultado exigido |
|---|---|
| Login correto A/B, mesmo email e senhas distintas | Sessões independentes; senha A não autentica B; nova chave a cada login. |
| Header ausente/inválido/duplicado | 400 Problem Details, antes de lookup indevido. |
| Login divergente/inativo, email desconhecido/senha errada/conta bloqueada | 401 AUTH_INVALID genérico; sem enumeração nem sessão emitida. |
| Cookie A em B e header divergente em A | 401 para cookie não autenticável; 403 para header divergente válido fora do login; zero dados cruzados. |
| CSRF ausente/inválido/de identidade anterior | 400 CSRF_INVALID em login/logout; token novo após mudança de identidade. |
| Falta/revogação da concessão | `/context` 403 já na próxima operação; `/me` próprio continua sujeito à sessão válida. |
| Logout e replay / Renew concorrente | Revogação persistida antes de 204; replay 401; sem ressurreição ou extensão de prazo. |
| Novo login com sessão anterior e falha injetada no commit | 503; nenhuma sessão nova; a anterior continua válida com o mesmo `TetoAbsolutoEm`, janela e `UltimoUsoEm`. Revogação/lockout confirmados por outra operação durante a tentativa permanecem. |
| Dois logins concorrentes com a mesma sessão anterior (barreira) | Exatamente uma troca conclui (200); a outra recebe 409 SESSION_CONFLICT sem `Set-Cookie`; uma única sessão nova no banco; sessões de outros jars intactas. Repetição com novo GET antiforgery funciona. |
| Concorrência por entidade | Conta usa `ConcurrencyStamp` (sem `Versao`); concessão simultânea/retirada simultânea gera conflito explícito no host; falhas de senha concorrentes não perdem contagem. |
| Duas sessões da mesma conta em jars distintos | Novo login/logout em uma não invalida a outra. Reset/desativação/lockout/revogação operacional invalidam ambas, sem efeito em B. |
| Expiração e prazos configuráveis | **Substituídos na L2.1**: inatividade + teto absoluto, faixas, chave obsoleta `Sessao__PrazoAbsolutoMinutos`, fixação na emissão e registro de uso seguem a matriz da [§7.1](#71-l21--sessão-por-inatividade-e-teto-absoluto). |
| `sessao limpar`, retenção padrão | Corte pela expiração efetiva da L2.1 (`min(UltimoUsoEm + janela, TetoAbsolutoEm)`) ou pela `RevogadaEm`: encerradas há 30d+1µs removidas; exatamente 30d e menos de 30d mantidas; ativa nunca elegível. Um registro `Sucesso` com retenção, corte, quantidade, operador e correlação, sem ids de sessões/contas. Casos detalhados na §7.1. |
| `sessao limpar`, sem elegíveis / falha | Sem elegíveis: `sucesso`, `QuantidadeRemovida=0` e um registro. Falha injetada: rollback (nenhuma removida), um registro `Falha`, saída não zero. Dois operadores distintos aparecem com seus logins. |
| `sessao limpar`, retenção inválida | `OperacaoAcesso__RetencaoSessoesDias` `0`, `366` ou não inteiro: não zero antes de conectar, `RETENCAO_INVALIDA`, nada removido; `1` e `365` aceitos. Runtime não consegue DELETE em sessões e a API não tem job de limpeza. |
| Reset/desativação/revogação em A | Próxima operação A nega; conta/sessões/concessões B permanecem idênticas. |
| Lockout | Quinta falha bloqueia por 15 minutos e revoga todas as sessões da conta atomicamente, inclusive sob concorrência. Após o bloqueio, cookie anterior continua 401; novo login funciona; conta B independente. |
| Rate limit | Sexto pedido na janela de um minuto: 429 + Retry-After; IP forjado não contorna. Testar separadamente do lockout. |
| Instalação inativa após autenticar | `/me` e `/context` retornam 409 com sessão válida; login 401 genérico. Obter CSRF e encerrar sessão própria ainda válida continua permitido, com 204 somente após commit. |
| Reativação da instalação | Sessão não revogada retoma só se ainda não expirou por inatividade nem pelo teto fixados na emissão; o tempo com a instalação inativa conta (não pausa). Sessão expirada/revogada não retoma. |
| Banco/marker/key ring indisponível | 503 seguro; nunca 200, identidade vazia ou 401 silencioso por erro de banco. |
| Falha no commit do logout | Não confirmar 204 nem apagar cookie como se a revogação estivesse concluída. |
| Health com cookies válidos/inválidos | Nenhum lookup de sessão; liveness sem banco/chaves e readiness sem dados de conta. |
| Restart da API | Sessão ainda não expirada funciona com mesmo key ring/banco; o reinício não estende teto nem inatividade. |
| Operação sem autorização/auditoria indisponível | Não zero, sem mutação; sucesso somente com auditoria e commit. |
| Dois operadores individuais autorizados | Auditoria distingue seus logins autenticados e correlações. Nome/role informado em argumento livre não pode substituir a identidade verificada. |
| Base auditável de contas/permissões/sessões | Novos registros têm autor/data/correlação de criação. Alterações preservam criação e registram última alteração atomicamente; histórico operacional permanece imutável. |
| Autores não autenticados | Tentativa inválida é anônima; nenhum fluxo L2 grava autoria Sistema (limpeza é do operador); email/Id enviado não forja autor. |
| Migration/roles | Banco novo e reaplicação sem perda; histórico desconhecido rejeitado; runtime sem DDL e operador sem acesso a outro banco. |
| Convenções de modelo | PK `Id*` UUID v7 com timestamp igual ao `InstanteOperacao` do relógio de teste, sem geração pelo provider; FK `FkId*`; constraints minúsculas ≤63 caracteres; instantes UTC em microssegundos; exceções (marcador, concessão, tabelas auxiliares Identity vazias) em lista fechada; nenhum relógio estático, `Guid.NewGuid()`/`CreateVersion7()` sem argumento nem `ExecuteUpdate` em entidade auditável. |
| Histórico de versão incompatível | ID de migration desconhecida bloqueia runtime/readiness e tooling, mesmo sem pendentes. Não apagar histórico para obter aprovação. |
| Development HTTP em Docker | Requisição pelo loopback do host chega normalmente via gateway Docker; modo não fica publicado para acesso remoto. HTTPS continua obrigatório fora do recorte local. |

### SC-003 — prova quantitativa, exclusivamente no host de teste

Executar **200 operações sintéticas**, 100 por instalação, com leituras e gravações
intercaladas e IDs locais iguais. Usar os mesmos controles de sessão/permissão e
persistência da L2; endpoint/entidade sintética não é distribuído na API.
Uma barreira e contadores medem **pico efetivo >=20**, com A e B sobrepostos.
Conferir commits válidos, consultas, rollback/falha provocada em A e ausência de
alteração em B. Negar todas ou apenas lançar 200 tarefas não satisfaz o critério.
Não aplicar o limiter de login às operações do cenário: autenticar antes da carga.

Registrar quantitativos/pico/resultados e correlações sem dados secretos.
SC-002 exige todos os casos da matriz aplicável; SC-005 usa só contratos publicados.

## 7. Gates e evidências

Reexecutar os comandos da seção 1. Além deles:

```powershell
dotnet package list --project .\backend\Boilerplate.slnx --vulnerable --include-transitive --format json
gitleaks git --redact --exit-code 1 .
# sem gitleaks instalado: imagem oficial fixada, montando o repositório só para leitura
docker run --rm -v "${PWD}:/repo:ro" zricethezav/gitleaks:v8.24.3 git --redact --exit-code 1 /repo
```

Usar o scanner fixado/checksum e os critérios de bloqueio do workflow existente;
listar vulnerabilidades sem interpretar severidade não prova aprovação.
Zero testes, scan ausente/inconclusivo ou falha de gate nunca aprova.
Exercícios negativos controlados de compilação/formatação/acesso/persistência/
isolamento/scans devem falhar sem adicionar secrets reais ou dependência vulnerável.
Registrar bloqueio real dos checks obrigatórios; configuração de proteção exige
permissão do mantenedor e não é presumida por existir YAML.

Evidências: revisão testada/SDK selecionado, suites/quantidades, migration inicial,
matriz SC-002, 200/100/100/pico SC-003, consumidor SC-005, gates SC-006 e docs SC-008.
L3/L4 (frontend, módulos opcionais, publicação e recuperação real) não são
executadas nem declaradas concluídas pelas §1–§7. O roteiro L2.1 está na §7.1 e o
roteiro L3 nas §8–§12.

## 7.1 L2.1 — sessão por inatividade e teto absoluto

Reabertura da L2 (FR-006, SC-002; research [D31–D33](research.md#revisão-l21--2026-11-24-reabertura-da-l2-modelo-de-sessão)).
**Implementada** (Phases 19–22 de [tasks.md](tasks.md)); DEVE estar aprovada (checkpoint
R3, Backend CI verde) antes de qualquer passo das §8–§12.

### Configuração das duas chaves

| Variável (`.env.local` / Compose → API) | Padrão | Faixa inclusiva | Efeito |
|---|---|---|---|
| `Sessao__InatividadeMinutos` | 30 | 5–240 | Expira após esse tempo sem requisição autenticada aceita. |
| `Sessao__TetoAbsolutoMinutos` | 600 (10 h) | 30–720 | Prazo máximo desde o login; o uso nunca o estende. |

- Minutos inteiros, sem sinal, espaço ou separador. Ausente ou vazio usa o padrão.
- A API **não inicia** com valor fora da faixa, não inteiro, ou inatividade maior que o
  teto (igual é aceito); o diagnóstico cita só chaves e faixas.
- `Sessao__PrazoAbsolutoMinutos` foi **removida**: se ainda estiver nos arquivos privados
  com valor, a API não inicia — retire-a e, se quiser manter um prazo curto, use as duas
  chaves acima.
- Os valores são fixados em cada sessão no login; mudar a configuração e reiniciar não
  altera sessões já emitidas. Somente a API lê essas chaves.

### Preparação

A migration inicial é **regenerada** na L2.1 (research D32): recriar os bancos locais
A/B do zero pela §3 (único caso em que apagar volumes é o passo previsto, por serem
locais e sintéticos) e repetir a §4. Um volume antigo é recusado pela readiness por
histórico de migration desconhecido — é o comportamento esperado, não falha a contornar.

### Verificação manual rápida (A, valores padrão)

```powershell
# após §3/§4 e o login da §5 (cookie jar privado em $sessaoA; resposta do login em $login)
$login.expiresAt                # teto: ~10 h após o login (UTC)
$login.idleTimeoutMinutes       # 30
$me = Invoke-RestMethod "$origemA/api/v1/me" -Headers @{ 'X-Tenant-Id' = $tenantA } -WebSession $sessaoA
$me.sessionExpiresAt            # igual a $login.expiresAt
$me.sessionIdleTimeoutMinutes   # 30
# nenhuma resposta de /me ou /context traz Set-Cookie (imprime só o booleano)
foreach ($rota in 'me', 'context') {
    $r = Invoke-WebRequest "$origemA/api/v1/$rota" -Headers @{ 'X-Tenant-Id' = $tenantA } -WebSession $sessaoA -UseBasicParsing
    "$rota Set-Cookie presente: $($r.Headers.ContainsKey('Set-Cookie'))"   # False
}
```

Esperado: login 201 com `expiresAt` (teto) e `idleTimeoutMinutes`; `/me` com
`sessionExpiresAt` igual ao teto e `sessionIdleTimeoutMinutes` = 30; nenhuma resposta de
`/me` ou `/context` contém `Set-Cookie`.

Fixação na emissão e chave obsoleta (variáveis só no processo do shell, sem editar o
arquivo privado; o Compose repassa `Sessao__*` do ambiente ao serviço `api`):

```powershell
$env:Sessao__InatividadeMinutos = '5'
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d --force-recreate api
Invoke-RestMethod "$origemA/health/ready"
(Invoke-RestMethod "$origemA/api/v1/me" -Headers @{ 'X-Tenant-Id' = $tenantA } -WebSession $sessaoA).sessionIdleTimeoutMinutes   # 30 (fixado na emissão)
Remove-Item Env:\Sessao__InatividadeMinutos

# a API NÃO inicia com a chave obsoleta: repassada por um override temporário
$env:Sessao__PrazoAbsolutoMinutos = '30'
docker compose --project-name boilerplate-a -f $compose --env-file $localA run --rm --no-deps -e Sessao__PrazoAbsolutoMinutos api   # sai com erro; o diagnóstico cita Sessao:InatividadeMinutos e Sessao:TetoAbsolutoMinutos
Remove-Item Env:\Sessao__PrazoAbsolutoMinutos
docker compose --project-name boilerplate-a -f $compose --env-file $localA up -d --force-recreate api
```

Revogar pelo operador continua negando na próxima operação.

### Matriz de aceite L2.1 (testes automatizados com relógio controlado)

| Cenário | Resultado exigido |
|---|---|
| Inatividade padrão | Último uso gravado + 29:59 → 200; + 30:00 → 401 `AUTH_REQUIRED`. |
| Uso contínuo até o teto | Uso a cada 29 min e, em outro teste, a cada 1 min: válido até 599:59 após o login; 600:00 → 401 mesmo em uso. |
| Negadas não renovam | Requisições 403 (sem `foundation.context.read` em `/context`), 409 (instalação inativa) e 400 CSRF não alteram `UltimoUsoEm`; a sessão expira 30 min após o último uso aceito. |
| Revalidação renova | `GET /me` sem outra chamada (como a revalidação de foco da interface) a cada 29 min mantém a sessão válida até o teto; sem nenhuma chamada por 30 min → 401. |
| Motivo só no log | Sessões negadas por inatividade, teto, revogação, cookie inválido e ausência de cookie: as cinco respostas 401 `AUTH_REQUIRED` são idênticas exceto `traceId`; o log capturado tem `EventId 1002 SessaoNegada` com o `Motivo` correto e o mesmo `TraceId`, sem valor de cookie, id de sessão, id/email da conta ou IP. |
| Instalação inativa | Inativar não pausa: após reativar, sessão com mais de 30 min sem uso aceito (ou além do teto) → 401. |
| Limitação de gravação | Uso a +30 s do último registro: `UltimoUsoEm` e `Versao` inalterados, expiração conta do registro anterior; uso a +60 s grava. Tolerância documentada: negação no máximo 30 min após o último uso aceito e nunca antes de 29 min. |
| Faixas aceitas | Inatividade `5` e `240`; teto `30` e `720`; ausentes/vazios → 30/600. Sessão emitida com cada valor expira exatamente nele. |
| Faixas rejeitadas | Inatividade `4` ou `241`; teto `29` ou `721`; `30.5`, `" 30"`, `-5`, texto; inatividade `60` com teto `30`; chave obsoleta presente → API não inicia, diagnóstico seguro sem secrets. Inatividade igual ao teto inicia. |
| Fixado na emissão | Sessão emitida com 30/600; API reiniciada com 5/30: a sessão mantém janela 30 e teto original. |
| CHECKs no banco | Inserção direta com teto 29/721 min, janela 4/241 ou maior que o teto, ou `UltimoUsoEm` fora de `[CriadoEm, TetoAbsolutoEm)` → violação de constraint. |
| Concorrência | Duas requisições paralelas da mesma sessão após 60 s: uma grava, a outra descarta o conflito e responde normalmente. Logout, revogação operacional e bloqueio concorrentes com registro de uso concluem (repetição); dois logins com a mesma sessão anterior: um 201, outro 409 `SESSION_CONFLICT`. |
| Controles L2 mantidos | Troca atômica no login, falha injetada sem sessão nova, bloqueio revoga todas, sessões independentes por jar, logout só da corrente, revogação de A sem efeito em B (linhas da §6). |
| `sessao limpar` | Corte pela expiração efetiva: sessão expirada por inatividade há 30 d + 1 µs removida; exatamente 30 d mantida; ativa nunca elegível; revogada pela `RevogadaEm`. Um registro por execução. |
| Contrato | `openapi.json` 2.1.0 igual ao servido; consumidor independente (§5) continua aprovado. |

Evidência: suites verdes no CI, registro da execução da §7.1 em [tasks.md](tasks.md)
(seção L2.1) e ADR 0002 revisada. Só então a L3 pode começar.


## 8. L3 — pré-requisitos adicionais

As §8–§12 descrevem a validação da L3 conforme [plan.md](plan.md), com os comandos
conferidos na execução da Phase 28 (checkpoint Q5 em [tasks.md](tasks.md)). Para o caminho SC-001 (clone limpo → tela autenticada)
bastam Git, PowerShell e Docker/Compose v2: a interface é compilada dentro da imagem da
API. Node.js 26.x a partir de 26.13.1 (`frontend/.nvmrc`) só é necessário para desenvolver o frontend e
rodar seus testes localmente.

Navegadores suportados: duas últimas versões estáveis de Chrome, Edge ou Firefox desktop.
Cookies não são isolados por porta: use uma instalação por perfil de navegador
(ex.: A em `http://localhost:<PORTA_API>` e B em outro perfil ou em `http://127.0.0.1:<porta>`).

## 9. L3 — interface servida pela API (caminho SC-001)

O caminho cronometrado do SC-001 é o [Caminho SC-001](#caminho-sc-001-do-clone-limpo-à-tela-autenticada-só-a-instalação-a)
no início deste guia (passos 1–9). Esta seção é a referência equivalente para quem já
preparou A pelas §2–§4 (arquivos privados, bancos do zero, migration inicial única —
regenerada na L3 —, conta com `foundation.context.read`, API iniciada). Depois:

```powershell
Invoke-RestMethod "$origemA/api/v1/tenant"                 # id, displayName, buildId
(Invoke-WebRequest "$origemA/contexto" -UseBasicParsing).Headers['Content-Security-Policy']
Start-Process "$origemA/"
```

Esperado: `GET /api/v1/tenant` devolve id/nome de A e um `buildId` de 32 hex, sem
`X-Tenant-Id`; `/contexto` devolve a página com CSP e `Cache-Control: no-store`. No
navegador: `/` leva à entrada com o nome da empresa A; entrar com o **email e a senha da
conta criada na §4** (não com `LOGIN_OPERADOR_ACESSO`) leva à
tela de contexto com conta, empresa, validade da sessão (“Sessão válida até HH:MM, ou
após 30 min sem uso”, com a data quando a validade cai em outro dia) e a permissão com
descrição e código (“Consultar o próprio contexto de acesso — `foundation.context.read`”);
Sair volta à entrada.

Verificações rápidas (devem falhar do jeito descrito, nunca devolver a interface):

```powershell
Invoke-WebRequest "$origemA/api/v1/inexistente" -UseBasicParsing   # 404 Problem Details, no-store
Invoke-WebRequest "$origemA/assets/inexistente.js" -UseBasicParsing # 404, não index.html
```

## 10. L3 — frontend local, qualidade e E2E

```powershell
Set-Location .\frontend
npm ci
npm run formatar:verificar      # prettier --check
npm run lint                    # ESLint com tipos
npm run tipos                   # tsc --noEmit (estrito)
npm run testar                  # Vitest + Testing Library
npm run build                   # vite build + id de build
npm run orcamento               # JS inicial ≤ limite de orcamento.json (gzip)
npm audit --audit-level=high
npm run verificar:pastas        # nomes de pasta em inglês (lista fechada, G40)
npm run dev                     # vite dev com proxy de /api, /openapi, /health para a API local
```

E2E (Chromium + axe) contra a stack local com a API servindo a interface, preparada pelo
roteiro automatizado (mesmos passos das §2–§4 e §9, com valores sintéticos gerados, no
projeto Compose isolado `boilerplate-e2e`, porta 8090; exige PowerShell 7.4+):

```powershell
Set-Location ..                                          # raiz do repositório
pwsh .\infra\scripts\preparar-acesso-local.ps1           # build, migration, 3 contas por pipe (G32), API pronta
Set-Location .\frontend
npx playwright install chromium                          # uma vez por máquina (no CI: --with-deps)
npx playwright test                                      # 24 cenários; o do limite de login roda por último
pwsh ..\infra\scripts\preparar-acesso-local.ps1 -Encerrar # remove o projeto, volumes e arquivos privados
```

O roteiro grava `infra/.env.e2e.local` (segredos aleatórios, nunca impressos) e exporta ao
Playwright só `infra/.env.e2e.playwright.local` (origem, tenant e credenciais sintéticas),
ambos ignorados pelo Git. Os testes usam também `-ReiniciarInativa`/`-ReiniciarAtiva` e
`-RevogarSessoes <email>`.

Esperado: todos os cenários de [ui.md](contracts/ui.md) aprovados — inclusive os da
[§9 de ui.md](contracts/ui.md#9-cenários-e2e-bloqueantes-acrescentados-l3) (expiração com
conteúdo escondido e restauração, troca de conta, gravação não reenviada, várias abas,
novas entradas simultâneas com 409 resolvido por uma revalidação, axe do diálogo) —, zero violação séria/crítica do axe (também com o diálogo aberto), zero
mensagem de CSP no console e armazenamento do navegador vazio.

## 11. L3 — extensão modular (SC-004)

```powershell
dotnet test --solution .\backend\Boilerplate.slnx --no-restore --minimum-expected-tests 1
```

Esperado nos testes: validador rejeita cada caso de
[operations §9](contracts/operations.md#9-composição-de-módulos); `App.Api` e
`Platform.Operations` não iniciam com composição inválida; variante sem módulos:
`/api/v1/modules/teste-sintetico/eco` → 404 e `modules: []`; variante com o módulo
sintético: 200 com `teste-sintetico.eco.ler`, 403 sem ela, `modules` lista o módulo;
concessão do módulo fica inerte na variante sem ele; `/openapi/v1.json` idêntico nas
duas. O CI confirma zero referência ao módulo sintético em `backend/src/**`, no publish e
nas imagens `api`/`operations`.

Migration: a L3 regenera a migration inicial única (research D32) com o CHECK de
`CodigoPermissao` aceitando hífen no primeiro segmento. Recriar os bancos locais do zero
(§3); um banco anterior é recusado por histórico desconhecido (esperado). Validação:
`permissao conceder ... --codigo teste-sintetico.eco.ler` é aceito na variante com o
módulo sintético e recusado como `PERMISSAO_DESCONHECIDA` na variante sem ele. Inicialização
com permissão sem descrição falha com `PERMISSAO_DESCRICAO_INVALIDA` (teste).

## 12. L3 — aceite e evidências

- **SC-001 manual**: uma pessoa que não escreveu este guia executa §2–§4 e §9 para A a
  partir de clone limpo, sem assistência; registra em [tasks.md](tasks.md) tempo total
  (≤45 min), revisão Git testada, dúvidas e trechos do guia corrigidos.
- **SC-001 automatizado**: job E2E do `frontend-ci.yml` executa o roteiro e os testes em
  ambiente limpo, com duração registrada ≤45 min.
- **SC-004**: §11 verde no CI.
- **Regressão**: §1, §5, §6 (com as linhas de sessão substituídas pela §7.1), §7 e §7.1
  continuam aprovadas (SC-002/003/005/009).
- **Gates**: §7 mais os do frontend (§10), Gitleaks sobre `frontend/` e o build.
L4 (Dokploy/VPS, HSTS, backups, restauração) continua fora deste roteiro.

---

# L4 — publicação e recuperação (roteiro de validação)

**Revisão 2026-12-01** (plano L4; research [D40–D51](research.md#revisão-l4--2026-12-01);
[operations §10](contracts/operations.md#10-l4--publicação-recuperação-e-agendador);
[data-model §10](data-model.md#10-l4--publicação-recuperação-e-primeira-migration-incremental)).
**Alvo, ainda não implementado.** Esta parte diz **o que** validar e **qual resultado** esperar;
os passos operacionais completos ficam nos guias `docs/operacao/publicacao.md` e
`docs/operacao/recuperacao.md` (criados na Phase 31), que são o objeto do SC-007. Tudo com
dados sintéticos; nenhum valor secreto neste arquivo ou nos registros.

## 13. L4 — pré-requisitos fornecidos pelo mantenedor

Passo a passo a partir de uma conta de VPS na Hostinger:
[docs/operacao/preparacao-ambiente.md](../../docs/operacao/preparacao-ambiente.md).

| Item | Para quê | Conferência |
|---|---|---|
| VPS com Dokploy (v0.31.6 ou mais nova) e acesso SSH | publicação, comandos pontuais | `docker version` e painel acessível |
| Domínio com DNS editável: `a.hml.<domínio>`, `b.hml.<domínio>`, `ensaio-a.hml.<domínio>`, `ensaio-b.hml.<domínio>` apontando para a VPS | FR-029 | `nslookup` de cada nome |
| Conta Cloudflare com R2: buckets privados `bps-hml-a-copias` e `bps-hml-b-copias`, um token por bucket (Object Read & Write) | FR-031, D48 | “Test” da Destination no Dokploy; listar e apagar um objeto de teste com o token |
| Bot do Telegram e chat privado do mantenedor | NFR-009, D51 | mensagem de teste do Dokploy (Notifications → Test) |
| Pacotes privados no GHCR e token clássico `read:packages` | FR-030, D41 | Settings → Registry → Test; visibilidade “Private” dos quatro pacotes |
| Registro privado por instalação fora da VPS (ferramenta à escolha) | FR-031 | itens da lista de data-model §10.7 preenchidos |

## 14. L4 — validação local e no CI (antes de publicar)

1. Regressão completa da L3 (§12) verde.
2. `pwsh`/`bash`: `infra/scripts/verificar-restauracao.sh` — cópia com o comando do Dokploy,
   promoção recusada com a identidade de B (destino intacto), promovida com a de A,
   privilégios iguais aos de um banco recém-migrado, API pronta. Esperado: `OK` e código 0.
3. Testes de contrato de cabeçalhos (operations §10.1) e do log `AplicacaoIniciada`
   (§10.2) verdes; teste da migration inicial congelada verde (data-model §10.6).
4. `docker compose -f infra/dokploy/compose.publicacao.yaml config` com um `.env` sintético:
   sem `build:`, sem `ports:`, sem bind mount; `api` sem credencial de owner/operador;
   `agendador` (v2) só com a do agendador.
5. Workflow `publicacao-imagens.yml` verde num push em `main`: as quatro imagens com a
   mesma tag `sha-<12 hex>` no GHCR, privadas.
6. Na v2: testes da migration incremental (banco novo, atualização com dados, falha sem o
   grupo, B intacto — data-model §10.6) e do papel agendador (operations §10.4) verdes.

## 15. L4 — primeira publicação (v1) e cópias

Seguir `docs/operacao/publicacao.md` para A e depois B. Resultado esperado por empresa:

- Dokploy mostra `VERSAO_IMAGEM=sha-…` igual ao commit da `main`; o log da `api` tem
  `AplicacaoIniciada` com a mesma versão; nenhuma resposta anônima mostra versão.
- `curl -sI http://a.hml.<domínio>/` → `308` para `https://`;
  `curl -sI https://a.hml.<domínio>/` → `Strict-Transport-Security: max-age=31536000`
  (sem `includeSubDomains`/`preload`) e `X-Robots-Tag: noindex, nofollow`; certificado
  válido emitido pelo Let's Encrypt.
- `/health/live` e `/health/ready` 200; conta sintética entra pela interface e vê “Meu acesso”.
- Limite de login por cliente: seis logins inválidos de uma rede → 429; outra rede ainda
  recebe 401 (D45).
- Reiniciar `api` e `postgres` (Dokploy → Restart) preserva contas, concessões e a sessão
  em uso (FR-030).
- Três rotinas de cópia ativas; “Run manual backup” da diária cria o objeto em
  `<appName>_postgres/diaria/` no bucket da própria empresa; regras de expiração com esse
  prefixo; sonda do token (`infra/scripts/sonda-r2.sh`): grava, lista e apaga no próprio
  bucket e é negado (403) no da outra empresa.
- **Aviso de falha de cópia**: com a Secret Access Key da Destination de B trocada
  temporariamente por um valor inválido, “Run manual backup” falha e o aviso chega ao
  Telegram sem segredo (e sem a causa: `[command omitted]`); Destination restaurada e nova
  cópia com sucesso.

## 16. L4 — ensaio de restauração (SC-007, NFR-009)

Seguir `docs/operacao/recuperacao.md` para A e, separadamente, para B. Esperado:

- Antes: conta `antes-<data>@exemplo.invalido` criada; cópia manual; conta
  `depois-<data>@exemplo.invalido` criada; impressão da **outra** empresa registrada.
- Promoção com a identidade errada é recusada (`ALVO_DIVERGENTE`) e o destino de ensaio
  continua sem tabelas.
- Após promover: migrations sem pendência; `acesso revisar` antes da revogação →
  `negado SESSOES_NAO_REVOGADAS` (exige que a sessão guardada ainda esteja vigente: feito em
  até 30 min da última atividade dela); `api` do ensaio sobe **inativa** (`/health/ready`
  503); login com conta restaurada → “Email ou senha inválidos” genérico; cookie de sessão
  capturado antes da cópia → 401 em `/api/v1/me`.
- `sessao revogar-todas` → `sucesso` com `quantidadeRevogada` ≥ 1; `acesso revisar` →
  `sucesso` com a lista contendo `antes-…` e **não** `depois-…`, permissões conferidas.
- Reativado: login com a conta restaurada funciona; histórico de operações com
  `RevisarAcesso` (`Negado`), `RevogarTodasSessoes` e `RevisarAcesso` (`Sucesso`) atribuídos
  ao operador individual.
- Impressão da outra empresa idêntica à registrada; Compose de ensaio removido e a pasta dele
  no bucket apagada.
- Linha em `docs/operacao/ensaios-restauracao.md` com data, cópia, revisão, tempo por etapa
  e total (≤ RTO de 4 h), resultado, assistência e trechos corrigidos.

## 17. L4 — atualização para a v2, recuperação e agendador

Seguir `docs/operacao/publicacao.md` § “Atualizar uma empresa”. Esperado:

- **B, falha de migration (FR-032 a)**: migration v2 sem o passo privilegiado falha com
  “crie o grupo do agendador…”; histórico de B só com a migration inicial; `api` v1 religada
  e pronta; A não parou.
- **B, atualização**: passo privilegiado; pausa; cópia `pre-atualizacao`; migration aplicada;
  Deploy da v2; histórico com as duas migrations; dados sintéticos e permissões de
  `runtime`/`operador` iguais aos de antes (consulta de conferência do guia); duração da
  pausa registrada.
- **A, falha depois da migration (FR-032 b)**: v2 com `Sessao__InatividadeMinutos=999`
  não inicia; volta para a tag v1, restauração **substituindo** pela cópia pré-atualização
  (D49 com `--substituir`), inativa → revogar → revisar → reativar; dados do ponto da cópia;
  depois a atualização correta de A. Perda limitada ao intervalo, registrada.
- **Agendador**: Schedule Job semanal em A e B; “Run” manual de cada um → `sucesso`,
  registro `LimparSessoes` com `PapelExecutor=Agendador` e o login do agendador; o mesmo
  login tentando `conta criar` → `negado`, sem registro. Falha provocada em B com a senha do
  agendador errada só naquela execução (`docker exec -e StringsConexao__BancoApp=…` no
  container `agendador`, sem mexer no Environment nem fazer Deploy) → `ALVO_DIVERGENTE` e o
  aviso chega ao Telegram sem segredo; o “Run” seguinte do Schedule volta a dar sucesso.
  (Trocar a senha no Environment também serve, mas exige dois Deploys.)
- Um ensaio de restauração (§16) é feito antes da atualização com migration (NFR-009).

## 18. L4 — aceite e evidências

- **SC-007**: §15–§17 executados pelo mantenedor seguindo os guias, com tempo, revisão
  publicada, pontos de assistência, dúvidas e trechos corrigidos registrados no checkpoint
  da Phase 35 em [tasks.md](tasks.md). Antes da produção de um produto derivado, repetir com
  operador que não escreveu os guias, sem assistência.
- **FR-015**: evidências da §17 (ordem, versão alcançada, dados e permissões preservados).
- **NFR-009**: valores da clarificação registrados em `docs/operacao/recuperacao.md`;
  dois ensaios e dois avisos provocados.
- **SC-008**: publicação e recuperação localizáveis em README, `docs/operacao/` e ADR 0008.
- **Regressão**: SC-001 a SC-006 e SC-009 (§12 e anteriores) verdes no CI do PR de cada
  fase de código.
