# Fechar a tampa hiberna o notebook: ele desliga, quase sem gastar bateria, e o que estava aberto volta ao ligar.
# Leia docs/calor.md antes. Precisa de administrador (exceto -Simular).
#   tampa.ps1 -Simular     mostra como esta e o que mudaria
#   tampa.ps1              aplica no plano de energia ativo, na tomada e na bateria
#   tampa.ps1 -Desfazer    devolve os valores de antes
param([switch]$Simular, [switch]$Desfazer)
$ErrorActionPreference = 'Stop'
$Estado = "$env:ProgramData\windows-visual-mac\tampa.json"
$Energia = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power'
$Sessao = 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power'

function Invoke-Powercfg { $r = & powercfg.exe @args; if ($LASTEXITCODE) { throw "powercfg $args falhou: $r" }; $r }
function Get-Atual {
    $plano = [regex]::Match((Invoke-Powercfg /getactivescheme), '[0-9a-f-]{36}').Value
    # os dois ultimos valores 0x sao tomada e bateria, em qualquer idioma
    $v = [regex]::Matches(((Invoke-Powercfg /qh $plano SUB_BUTTONS LIDACTION) -join "`n"), '0x[0-9a-f]{8}')
    if (-not $plano -or $v.Count -lt 2) { throw 'Nao achei a opcao da tampa. Este computador tem tampa?' }
    [pscustomobject]@{ plano = $plano; tomada = [Convert]::ToInt32($v[$v.Count - 2].Value, 16); bateria = [Convert]::ToInt32($v[$v.Count - 1].Value, 16)
        hibernar = [int](Get-ItemProperty $Energia).HibernateEnabled; rapida = [int](Get-ItemProperty $Sessao).HiberbootEnabled }
}
function Set-Tampa($plano, [int]$tomada, [int]$bateria) {
    Invoke-Powercfg /setacvalueindex $plano SUB_BUTTONS LIDACTION $tomada | Out-Null
    Invoke-Powercfg /setdcvalueindex $plano SUB_BUTTONS LIDACTION $bateria | Out-Null
    # reaplica o plano ativo para valer ja, sem trocar o plano que a pessoa usa
    Invoke-Powercfg /setactive SCHEME_CURRENT | Out-Null
}
$nomes = 'nada', 'suspender', 'hibernar', 'desligar'
$a = Get-Atual
"agora: tampa na tomada = $($nomes[$a.tomada]), na bateria = $($nomes[$a.bateria]); hibernacao $(if ($a.hibernar) {'ligada'} else {'desligada'})"
if ($Simular) { 'mudaria: tampa = hibernar nos dois casos; hibernacao ligada; inicializacao rapida continua sem uso se a hibernacao estava desligada'; return }
$adm = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $adm) { throw 'Abra o PowerShell como administrador.' }

if ($Desfazer) {
    if (-not (Test-Path $Estado)) { 'Nada para desfazer.'; return }
    $e = Get-Content $Estado -Raw | ConvertFrom-Json
    if ("$($e.plano)" -notmatch '^[0-9a-f-]{36}$') { throw "Arquivo invalido: $Estado" }
    Set-Tampa $e.plano $e.tomada $e.bateria
    if (-not $e.hibernar) { Invoke-Powercfg /hibernate off | Out-Null }
    Set-ItemProperty $Sessao HiberbootEnabled ([int]$e.rapida)
    Remove-Item $Estado
} else {
    # guarda so a primeira vez: rodar de novo nao perde o original
    if (-not (Test-Path $Estado)) { New-Item -ItemType Directory -Force (Split-Path $Estado) | Out-Null; $a | ConvertTo-Json | Out-File $Estado -Encoding ascii }
    if (-not $a.hibernar) {
        Invoke-Powercfg /hibernate on | Out-Null
        Set-ItemProperty $Sessao HiberbootEnabled 0   # ligar a hibernacao ativaria junto a inicializacao rapida, que estava sem uso
    }
    Set-Tampa $a.plano 2 2
}
$a = Get-Atual
"pronto: tampa na tomada = $($nomes[$a.tomada]), na bateria = $($nomes[$a.bateria]); hibernacao $(if ($a.hibernar) {'ligada'} else {'desligada'})"
