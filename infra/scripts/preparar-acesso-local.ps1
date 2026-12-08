#Requires -Version 7.4
<#
.SYNOPSIS
    Prepara a stack local do E2E (T210): mesmos passos das quickstart §2–§4 e §9, com valores
    sintéticos gerados, no projeto Compose isolado `boilerplate-e2e`.

.DESCRIPTION
    Sem parâmetros: gera `infra/.env.e2e.local` (senhas aleatórias, nunca impressas), recria só
    os volumes deste projeto, constrói `api`/`migrations`/`operations`, aplica as migrations
    (inicialização de banco vazio autorizada apenas nessa execução), cria três contas pelo host
    operacional com a senha por pipe (G32) — `pessoa.a` e `pessoa.b` com `foundation.context.read`,
    `pessoa.sem` sem permissão —, ativa a instalação, sobe a API e espera `/health/ready`.
    Exporta para o Playwright, em `infra/.env.e2e.playwright.local`, só a origem, o tenant e as
    credenciais sintéticas.

    Parâmetros usados pelos E2E (T211):
      -Encerrar               `down --volumes` deste projeto e remoção dos arquivos privados.
      -ReiniciarInativa       reinicia a API com `EstadoTenant=Inativo` (empresa indisponível).
      -ReiniciarAtiva         reinicia a API com `EstadoTenant=Ativo` e espera a readiness.
      -RevogarSessoes <email> revoga as sessões da conta sintética pelo host operacional.

.EXAMPLE
    pwsh ./infra/scripts/preparar-acesso-local.ps1
    pwsh ./infra/scripts/preparar-acesso-local.ps1 -RevogarSessoes pessoa.a@example.invalid
#>
[CmdletBinding(DefaultParameterSetName = 'Preparar')]
param(
    [Parameter(ParameterSetName = 'Encerrar', Mandatory)]
    [switch] $Encerrar,

    [Parameter(ParameterSetName = 'Inativa', Mandatory)]
    [switch] $ReiniciarInativa,

    [Parameter(ParameterSetName = 'Ativa', Mandatory)]
    [switch] $ReiniciarAtiva,

    [Parameter(ParameterSetName = 'Revogar', Mandatory)]
    [ValidatePattern('^[^@\s]+@[^@\s]+$')]
    [string] $RevogarSessoes
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$Raiz = (Resolve-Path (Join-Path $PSScriptRoot '..' '..')).Path
$Compose = Join-Path $Raiz 'infra' 'compose.yaml'
$ArquivoEnv = Join-Path $Raiz 'infra' '.env.e2e.local'
$ArquivoPlaywright = Join-Path $Raiz 'infra' '.env.e2e.playwright.local'
$Projeto = 'boilerplate-e2e'
$PortaApi = 8090
$Origem = "http://localhost:$PortaApi"

# Contas sintéticas: chave curta, email, nome de exibição e se recebe foundation.context.read.
$Contas = @(
    [pscustomobject]@{ Chave = 'A'; Email = 'pessoa.a@example.invalid'; Nome = 'Pessoa A'; ComPermissao = $true }
    [pscustomobject]@{ Chave = 'B'; Email = 'pessoa.b@example.invalid'; Nome = 'Pessoa B'; ComPermissao = $true }
    [pscustomobject]@{ Chave = 'SEM'; Email = 'pessoa.sem@example.invalid'; Nome = 'Pessoa Sem Permissão'; ComPermissao = $false }
)

function Write-Etapa([string] $Texto) {
    Write-Host "==> $Texto"
}

function New-SegredoAlfanumerico([int] $Tamanho = 32) {
    # Segredos de infraestrutura: só letras e dígitos (infra/.env.example).
    [System.Security.Cryptography.RandomNumberGenerator]::GetString(
        'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789', $Tamanho)
}

function New-SenhaConta {
    # Política do Identity: ≥ 12, maiúscula, minúscula, dígito e não alfanumérico. Sem `#`, `=`,
    # aspas ou espaço, para o arquivo de ambiente do Playwright não precisar de escape.
    $rng = [System.Security.Cryptography.RandomNumberGenerator]
    -join @(
        $rng::GetString('ABCDEFGHJKLMNPQRSTUVWXYZ', 2)
        $rng::GetString('abcdefghijkmnopqrstuvwxyz', 2)
        $rng::GetString('23456789', 2)
        $rng::GetString('-_.!', 2)
        (New-SegredoAlfanumerico 16)
    )
}

function Read-ArquivoEnv([string] $Caminho) {
    if (-not (Test-Path $Caminho)) {
        throw "Arquivo privado ausente: $Caminho. Rode o roteiro sem parâmetros primeiro."
    }
    $valores = [ordered]@{}
    foreach ($linha in Get-Content -LiteralPath $Caminho) {
        if ($linha -match '^\s*#' -or $linha -notmatch '=') { continue }
        $partes = $linha.Split('=', 2)
        $valores[$partes[0].Trim()] = $partes[1]
    }
    $valores
}

function Write-ArquivoEnv([string] $Caminho, [System.Collections.IDictionary] $Valores, [string] $Cabecalho) {
    $linhas = @("# $Cabecalho", '# Gerado por infra/scripts/preparar-acesso-local.ps1 — privado, ignorado pelo Git.')
    foreach ($chave in $Valores.Keys) {
        $linhas += "$chave=$($Valores[$chave])"
    }
    Set-Content -LiteralPath $Caminho -Value $linhas -Encoding utf8NoBOM
}

function Set-EstadoTenant([string] $Estado) {
    $valores = Read-ArquivoEnv $ArquivoEnv
    $valores['EstadoTenant'] = $Estado
    Write-ArquivoEnv $ArquivoEnv $valores 'Instalação sintética do E2E (projeto boilerplate-e2e).'
}

function Invoke-Compose {
    # Todos os comandos usam só o projeto boilerplate-e2e e o arquivo privado dele.
    if ($MyInvocation.ExpectingInput) {
        $input | docker compose --project-name $Projeto -f $Compose --env-file $ArquivoEnv @args
    }
    else {
        docker compose --project-name $Projeto -f $Compose --env-file $ArquivoEnv @args
    }
}

function Invoke-Operacao([string[]] $Comando, [string[]] $Opcoes, [string] $Senha) {
    $valores = Read-ArquivoEnv $ArquivoEnv
    $argumentos = @('--profile', 'operations', 'run', '--rm', '-T', 'operations') + $Comando +
        @('--id-tenant', $valores['IdTenant'], '--id-ambiente', $valores['IdAmbiente']) + $Opcoes
    if ($Senha) {
        # G32: senha e confirmação por pipe (duas linhas da entrada padrão), nunca argv/env/arquivo.
        $saida = "$Senha`n$Senha" | Invoke-Compose @argumentos
    }
    else {
        $saida = Invoke-Compose @argumentos
    }
    $json = @($saida | Where-Object { $_ -like '{*' }) | Select-Object -Last 1
    if (-not $json) {
        throw "O host operacional não devolveu resultado para '$($Comando -join ' ')'."
    }
    $resultado = $json | ConvertFrom-Json
    if ($resultado.resultado -ne 'sucesso') {
        throw "Operação '$($Comando -join ' ')' terminou com '$($resultado.resultado)' ($($resultado.codigo))."
    }
    $resultado
}

function Wait-Endpoint([string] $Caminho, [int] $Segundos = 180) {
    $limite = (Get-Date).AddSeconds($Segundos)
    while ((Get-Date) -lt $limite) {
        try {
            $resposta = Invoke-WebRequest "$Origem$Caminho" -SkipHttpErrorCheck -TimeoutSec 5
            if ($resposta.StatusCode -eq 200) { return }
        }
        catch {
            # API ainda subindo.
        }
        Start-Sleep -Seconds 2
    }
    throw "Tempo esgotado esperando $Origem$Caminho."
}

function Restart-Api([string] $Estado) {
    Set-EstadoTenant $Estado
    Write-Etapa "Reiniciando a API com EstadoTenant=$Estado"
    Invoke-Compose up -d --force-recreate --no-deps api
    if ($Estado -eq 'Ativo') {
        Wait-Endpoint '/health/ready'
    }
    else {
        # Inativa: a readiness responde 503 por definição; basta o processo estar vivo.
        Wait-Endpoint '/health/live'
    }
}

switch ($PSCmdlet.ParameterSetName) {
    'Encerrar' {
        if (Test-Path $ArquivoEnv) {
            Write-Etapa "Removendo o projeto $Projeto e seus volumes"
            Invoke-Compose --profile migrations --profile operations down --volumes --remove-orphans
        }
        Remove-Item -LiteralPath $ArquivoEnv, $ArquivoPlaywright -Force -ErrorAction SilentlyContinue
        return
    }
    'Inativa' { Restart-Api 'Inativo'; return }
    'Ativa' { Restart-Api 'Ativo'; return }
    'Revogar' {
        $valores = Read-ArquivoEnv $ArquivoEnv
        $conta = $Contas | Where-Object { $_.Email -eq $RevogarSessoes }
        if (-not $conta) { throw "Conta sintética desconhecida: $RevogarSessoes." }
        Write-Etapa "Revogando as sessões de $RevogarSessoes"
        $null = Invoke-Operacao @('conta', 'revogar-sessoes') @('--id-usuario', $valores["E2E_ID_USUARIO_$($conta.Chave)"])
        return
    }
}

# --- Preparação completa (quickstart §2–§4 e §9) ------------------------------------------------
$idTenant = (New-Guid).Guid
$idAmbiente = (New-Guid).Guid
$senhasContas = @{}
foreach ($conta in $Contas) { $senhasContas[$conta.Chave] = New-SenhaConta }

# §2: arquivo privado com valores sintéticos; inativo durante a migration (§3).
$valoresEnv = [ordered]@{
    CodigoAplicacao                         = 'boilerplate-react-dotnet-sdd'
    IdAmbiente                              = $idAmbiente
    IdTenant                                = $idTenant
    NomeExibicaoTenant                      = 'Empresa E2E (Sintética)'
    EstadoTenant                            = 'Inativo'
    PORTA_API                               = $PortaApi
    BANCO_APP                               = 'appdb_e2e'
    SENHA_SUPERUSUARIO_POSTGRES             = New-SegredoAlfanumerico
    SENHA_OWNER                             = New-SegredoAlfanumerico
    SENHA_RUNTIME                           = New-SegredoAlfanumerico
    LOGIN_OPERADOR_ACESSO                   = 'appdb_e2e_op_roteiro'
    SENHA_OPERADOR_ACESSO                   = New-SegredoAlfanumerico
    # v2: o init cria o grupo do agendador, exigido pela migration PermissoesAgendadorSessoes.
    LOGIN_AGENDADOR                         = 'appdb_e2e_agendador_1'
    SENHA_AGENDADOR                         = New-SegredoAlfanumerico
    Migracoes__PermitirInicializarBancoVazio = 'false'
}
Write-ArquivoEnv $ArquivoEnv $valoresEnv 'Instalação sintética do E2E (projeto boilerplate-e2e).'

if ($env:GITHUB_ACTIONS -eq 'true') {
    # No CI, mascara os valores privados em qualquer log posterior.
    foreach ($segredo in @($valoresEnv.SENHA_SUPERUSUARIO_POSTGRES, $valoresEnv.SENHA_OWNER, $valoresEnv.SENHA_RUNTIME, $valoresEnv.SENHA_OPERADOR_ACESSO, $valoresEnv.SENHA_AGENDADOR) + @($senhasContas.Values)) {
        Write-Host "::add-mask::$segredo"
    }
}

Write-Etapa 'Validando a configuração do Compose'
Invoke-Compose config --quiet

# §3: só este projeto, ambiente local descartável.
Write-Etapa "Recriando do zero os volumes do projeto $Projeto"
Invoke-Compose --profile migrations --profile operations down --volumes --remove-orphans

Write-Etapa 'Construindo api, migrations e operations'
Invoke-Compose build api migrations operations

Write-Etapa 'Subindo o PostgreSQL'
Invoke-Compose up -d --wait postgres

Write-Etapa 'Aplicando as migrations (inicialização de banco vazio autorizada só nesta execução)'
Invoke-Compose --profile migrations run --rm -T -e Migracoes__PermitirInicializarBancoVazio=true migrations `
    dotnet ef database update --project Platform.Infrastructure --startup-project App.Api --context AcessoTenantDbContext `
    '--' --tenant-id $idTenant --environment-id $idAmbiente # '--' entre aspas: sem aspas o PowerShell o consome

# §4: contas pelo host operacional, senha por pipe (G32).
foreach ($conta in $Contas) {
    Write-Etapa "Criando a conta $($conta.Email)"
    $criada = Invoke-Operacao @('conta', 'criar') @('--email', $conta.Email, '--nome-exibicao', $conta.Nome) $senhasContas[$conta.Chave]
    $valoresEnv["E2E_ID_USUARIO_$($conta.Chave)"] = $criada.idUsuario
    if ($conta.ComPermissao) {
        Write-Etapa "Concedendo foundation.context.read a $($conta.Email)"
        $null = Invoke-Operacao @('permissao', 'conceder') @('--id-usuario', $criada.idUsuario, '--codigo', 'foundation.context.read')
    }
}
Write-ArquivoEnv $ArquivoEnv $valoresEnv 'Instalação sintética do E2E (projeto boilerplate-e2e).'

# §4/§9: instalação ativa e API servindo a interface.
Restart-Api 'Ativo'

# Exporta ao Playwright apenas origem, tenant e credenciais sintéticas.
$valoresPlaywright = [ordered]@{
    E2E_ORIGEM     = $Origem
    E2E_ID_TENANT  = $idTenant
    E2E_NOME_EMPRESA = $valoresEnv.NomeExibicaoTenant
}
foreach ($conta in $Contas) {
    $valoresPlaywright["E2E_EMAIL_$($conta.Chave)"] = $conta.Email
    $valoresPlaywright["E2E_SENHA_$($conta.Chave)"] = $senhasContas[$conta.Chave]
}
Write-ArquivoEnv $ArquivoPlaywright $valoresPlaywright 'Credenciais sintéticas do E2E para o Playwright.'

Write-Etapa "Pronto: $Origem (projeto $Projeto). Encerrar com -Encerrar."
