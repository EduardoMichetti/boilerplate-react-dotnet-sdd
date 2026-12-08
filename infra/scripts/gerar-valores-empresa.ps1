<#
.SYNOPSIS
  Gera os valores novos de UMA empresa para o registro da instalação
  (docs/operacao/publicacao.md §2) e para a aba Environment do Dokploy.

.DESCRIPTION
  Imprime um bloco de texto pronto para colar numa anotação segura (Bitwarden).
  NÃO grava arquivo: os valores são segredos e nunca entram no repositório.
  Com -Copiar, o bloco vai para a área de transferência (limpe-a depois de colar).

.EXAMPLE
  pwsh ./infra/scripts/gerar-valores-empresa.ps1 -Sufixo b -NomeOperador eduardo -Copiar
#>
param(
    # Letra/sigla da empresa: a, b, ... (usada em banco, login e nome)
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9]{0,15}$')][string]$Sufixo,
    # Parte final do login individual do operador (ex.: seu primeiro nome)
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9]{0,15}$')][string]$NomeOperador,
    # Ensaio de restauração (recuperacao.md §6): reutilize os ids e o nome do banco da empresa real
    # (o marcador da cópia precisa conferir); as senhas continuam novas.
    [guid]$IdTenant = [guid]::NewGuid(),
    [guid]$IdAmbiente = [guid]::NewGuid(),
    [string]$Rotulo = "Homologacao",
    [switch]$Copiar
)

$ErrorActionPreference = 'Stop'

function Novo-Hex([int]$bytes) {
    $b = [byte[]]::new($bytes)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($b)
    -join ($b | ForEach-Object { $_.ToString('x2') })
}

$banco = "appdb_cliente_$Sufixo"
$login = "${banco}_op_$NomeOperador"
# v2 (D43): login individual do agendador de `sessao limpar`, distinto do login do operador.
$agendador = "${banco}_agendador_1"
if ($banco.Length -gt 41) { throw "BANCO_APP excede 41 caracteres: $banco" }

$bloco = @"
# Registro da instalação — bps-hml-$Sufixo (gerado em $(Get-Date -Format 'yyyy-MM-dd'))
# Cole na anotação segura da pasta bps-hml-$Sufixo. Valores SEM aspas na aba Environment.

IdTenant=$IdTenant
IdAmbiente=$IdAmbiente
NomeExibicaoTenant=Cliente $($Sufixo.ToUpper()) ($Rotulo)
BANCO_APP=$banco
SENHA_SUPERUSUARIO_POSTGRES=$(Novo-Hex 24)
SENHA_OWNER=$(Novo-Hex 24)
SENHA_RUNTIME=$(Novo-Hex 24)
LOGIN_OPERADOR_ACESSO=$login
SENHA_OPERADOR_ACESSO=$(Novo-Hex 24)
LOGIN_AGENDADOR=$agendador
SENHA_AGENDADOR=$(Novo-Hex 24)

# Preencher depois:
# Endereço hml = https://$Sufixo.hml.<seu-dominio>
# appName (Dokploy, com o sufixo aleatório que aparece depois do Save; ls /etc/dokploy/compose/) =
# REDE_PROXY_CIDR = sub-rede da rede <appName> (publicacao.md §8)
# Conta sintética: pessoa.$Sufixo@exemplo.invalido  (idUsuario: anotar da saída)
"@

Write-Output $bloco
if ($Copiar) {
    Set-Clipboard -Value $bloco
    Write-Host "`n(copiado para a área de transferência)" -ForegroundColor Yellow
}
