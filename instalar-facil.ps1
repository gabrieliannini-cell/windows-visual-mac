# Instalação fácil / easy install: tema do Mac + widget de calendário no Seelen UI. Sem administrador.
#   instalar-facil.ps1             aplica / apply
#   instalar-facil.ps1 -Desfazer   volta o settings.json de antes / undo
#   instalar-facil.ps1 -Teste      confere tudo em uma pasta temporária / self-test
param([switch]$Desfazer, [switch]$Teste, [string]$Dados = "$env:APPDATA\com.seelen.seelen-ui")
$ErrorActionPreference = 'Stop'
$utf8 = New-Object Text.UTF8Encoding $false
$app = 'shell:AppsFolder\Seelen.SeelenUI_p6yyn03m1894e!App'
$real = $Dados -eq "$env:APPDATA\com.seelen.seelen-ui"

if ($Teste) {
  $t = Join-Path $env:TEMP "visual-mac-$PID"; New-Item $t -ItemType Directory | Out-Null
  try {
    $antes = '{"activeThemes":["@default/theme","@outro/tema"],"byWidget":{"@seelen/weg":{"enabled":true,"size":40}},"outra":"a\u00e7\u00e3o"}'
    [IO.File]::WriteAllText("$t\settings.json", $antes, $utf8)
    & $PSCommandPath -Dados $t | Out-Null; & $PSCommandPath -Dados $t | Out-Null   # duas vezes: não pode duplicar nem perder a cópia
    $s = [IO.File]::ReadAllText("$t\settings.json") | ConvertFrom-Json
    if (($s.activeThemes -join ',') -ne '@default/theme,@outro/tema,@gabriel/mac') { throw "temas: $($s.activeThemes)" }
    if (-not $s.byWidget.'@gabriel/calendario'.enabled -or $s.byWidget.'@seelen/weg'.size -ne 40 -or $s.outra -ne "a$([char]231)$([char]227)o") { throw 'settings.json' }
    if (-not (Test-Path "$t\themes\mac-gabriel\metadata.yml") -or -not (Test-Path "$t\widgets\calendario\index.js")) { throw 'arquivos' }
    & $PSCommandPath -Dados $t -Desfazer | Out-Null
    if ([IO.File]::ReadAllText("$t\settings.json") -ne $antes) { throw 'desfazer' }
    'instalar-facil ok'
  } finally { Remove-Item $t -Recurse -Force }
  exit
}

$cfg = "$Dados\settings.json"; $copia = "$Dados\settings.antes-visual-mac.json"
function Fechar { if ($real) { Get-Process seelen-ui -ErrorAction SilentlyContinue | Where-Object SessionId -eq (Get-Process -Id $PID).SessionId | Stop-Process -Force } }
function Abrir { if ($real) { Start-Process $app } }

if ($Desfazer) {
  if (-not (Test-Path $copia)) { throw 'Nada para desfazer / nothing to undo.' }
  Fechar; Move-Item $copia $cfg -Force; Abrir
  'Desfeito / undone.'; exit
}
if ($real -and -not (Get-AppxPackage Seelen.SeelenUI)) { throw 'Instale o Seelen UI pela Microsoft Store e abra uma vez / install Seelen UI from the Microsoft Store and open it once.' }
if (-not (Test-Path $cfg)) { throw 'Abra o Seelen UI uma vez antes / open Seelen UI once first.' }

function Definir($o, $nome, $valor) { $o | Add-Member -NotePropertyName $nome -NotePropertyValue $valor -Force }
$s = [IO.File]::ReadAllText($cfg) | ConvertFrom-Json
Definir $s 'activeThemes' @(@(if ($s.activeThemes) { $s.activeThemes } else { '@default/theme' }) + '@gabriel/mac' | Where-Object { $_ } | Select-Object -Unique)
if (-not $s.byWidget) { Definir $s 'byWidget' ([pscustomobject]@{}) }
Definir $s.byWidget '@gabriel/calendario' ([pscustomobject]@{ enabled = $true })
$json = $s | ConvertTo-Json -Depth 100

Fechar
if (-not (Test-Path $copia)) { Copy-Item $cfg $copia }
foreach ($p in @("$PSScriptRoot\seelen\tema", 'themes\mac-gabriel'), @("$PSScriptRoot\seelen\widgets\calendario\pronto", 'widgets\calendario')) {
  $d = Join-Path $Dados $p[1]; New-Item $d -ItemType Directory -Force | Out-Null; Copy-Item "$($p[0])\*" $d -Recurse -Force
}
[IO.File]::WriteAllText($cfg, $json, $utf8)
Abrir
'Pronto / done. Para desfazer / to undo: instalar-facil.ps1 -Desfazer'
