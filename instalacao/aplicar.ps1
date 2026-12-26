# EXEMPLO: ajuste antes de usar (nao testado de ponta a ponta).
# Visual Mac: roda no login de cada usuario. Primeira vez aplica; depois so liga os programas.
# -Usuarios: nomes de usuario que recebem o visual (vazio = ninguem). -Dono: usuario que roda os programas a partir da propria pasta.
param([string]$Destino = "$env:LOCALAPPDATA\VisualMac", [string]$Dados = "$env:APPDATA\com.seelen.seelen-ui", [string]$Perfil = $env:USERPROFILE, [string[]]$Usuarios = @(), [string]$Dono = '', [switch]$Teste)
$ErrorActionPreference = 'Stop'
if ($Dono -and $env:USERNAME -eq $Dono -and -not $Teste) {
  foreach ($e in @(@('Bolinhas','--animar --menu-desktop'), @('SomTeclas',''))) {
    if (-not (Get-Process $e[0] -ErrorAction SilentlyContinue)) {
      $x = "$env:USERPROFILE\$($e[0])\$($e[0]).exe"
      if ($e[1]) { Start-Process $x -ArgumentList $e[1] } else { Start-Process $x }
    }
  }
  exit
}
if ($env:USERNAME -notin $Usuarios -and -not $Teste) { exit }
if (Test-Path "$Destino\desligado.txt") { exit }
New-Item $Destino -ItemType Directory -Force | Out-Null
$log = "$Destino\aplicar.log"
function Nota($t) { "$(Get-Date -f s) $t" | Out-File $log -Append -Encoding utf8 }
function Etapa($nome, $acao) { try { & $acao; Nota "ok $nome" } catch { Nota "FALHOU $nome : $_" } }
$utf8 = New-Object Text.UTF8Encoding $false
if (-not (Test-Path "$Destino\aplicado.txt")) {
  Etapa 'programas' { Copy-Item "$PSScriptRoot\Bolinhas","$PSScriptRoot\SomTeclas","$PSScriptRoot\Cursor","$PSScriptRoot\Imagens" $Destino -Recurse -Force }
  Etapa 'barra: arquivos' {
    if ((Test-Path $Dados) -and -not (Test-Path "$Destino\antes-seelen")) { Copy-Item $Dados "$Destino\antes-seelen" -Recurse }
    New-Item $Dados -ItemType Directory -Force | Out-Null
    Copy-Item "$PSScriptRoot\seelen\*" $Dados -Recurse -Force
    Get-ChildItem $Dados -Recurse -File -Include *.yml,settings.json | ForEach-Object {
      $t = [IO.File]::ReadAllText($_.FullName)
      if ($t.Contains('__PERFIL')) {
        $t = $t.Replace('__PERFIL2__', $Perfil.Replace('\','\\\\')).Replace('__PERFILJ__', $Perfil.Replace('\','\\')).Replace('__PERFIL__', $Perfil)
        [IO.File]::WriteAllText($_.FullName, $t, $utf8)
      }
    }
    # tira do dock o programa que este usuario nao tem
    $a = "$Dados\data\seelen-weg\state.yml"; $d = [IO.File]::ReadAllText($a) | ConvertFrom-Json
    $d.center = @($d.center | Where-Object { $_.type -ne 'AppOrFile' -or $_.displayName -match '^(Explor|File Expl|Config)' -or ($_.path -and (Test-Path $_.path)) })
    [IO.File]::WriteAllText($a, ($d | ConvertTo-Json -Depth 30), $utf8)
  }
  if (-not $Teste) {
    Etapa 'cursor e atalho' {
      $k = 'HKCU:\Control Panel\Cursors'; $m = Get-Content "$PSScriptRoot\cursor.json" -Raw | ConvertFrom-Json
      if (-not (Test-Path "$Destino\antes-cursor.reg")) { reg.exe export 'HKCU\Control Panel\Cursors' "$Destino\antes-cursor.reg" /y | Out-Null }
      Set-Item $k 'Mac'
      foreach ($p in $m.PSObject.Properties) { Set-ItemProperty $k $p.Name "$Destino\Cursor\$($p.Value)" -Type ExpandString }
      $adv = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; $h = (Get-ItemProperty $adv).DisabledHotkeys
      if ($h -and $h -ne 'D') { $h | Out-File "$Destino\antes-atalhos.txt" }
      Set-ItemProperty $adv DisabledHotkeys 'D'
      Add-Type 'using System;using System.Runtime.InteropServices;public class VM{[DllImport("user32")]public static extern bool SystemParametersInfo(uint a,uint b,IntPtr c,uint d);}'
      [void][VM]::SystemParametersInfo(0x57,0,[IntPtr]::Zero,0); [void][VM]::SystemParametersInfo(0x1043,0,[IntPtr]1,3)
    }
    Etapa 'foto da tela de senha' {
      Add-Type -AssemblyName System.Runtime.WindowsRuntime
      [void][Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]; [void][Windows.System.UserProfile.LockScreen,Windows.System.UserProfile,ContentType=WindowsRuntime]
      $m = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
      $f = ($m | Where-Object { $_.IsGenericMethod -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0].MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null, @([Windows.Storage.StorageFile]::GetFileFromPathAsync("$Destino\Imagens\curto.jpg")))
      if (-not $f.Wait(15000)) { throw 'demorou' }
      $a = ($m | Where-Object { -not $_.IsGenericMethod -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0].Invoke($null, @([Windows.System.UserProfile.LockScreen]::SetImageFileAsync($f.Result)))
      if (-not $a.Wait(15000)) { throw 'demorou' }
    }
    Etapa 'barra: programa' {
      if (-not (Get-AppxPackage Seelen.SeelenUI)) {
        $p = Get-ChildItem 'C:\Program Files\WindowsApps' -Directory -Filter 'Seelen.SeelenUI_*_x64__p6yyn03m1894e' -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -Last 1
        $man = if ($p) { "$($p.FullName)\AppxManifest.xml" } else { (Get-Content "$PSScriptRoot\seelen-manifesto.txt" -Raw).Trim() }
        Add-AppxPackage -Register $man -DisableDevelopmentMode
        'ok' | Out-File "$Destino\instalei-seelen.txt"
      }
    }
  }
  'ok' | Out-File "$Destino\aplicado.txt"
}
if (-not $Teste) {
  Etapa 'ligar' {
    if (-not (Get-Process seelen-ui -ErrorAction SilentlyContinue | Where-Object SessionId -eq (Get-Process -Id $PID).SessionId)) { Start-Process 'shell:AppsFolder\Seelen.SeelenUI_p6yyn03m1894e!App' }
    Start-Process "$Destino\Bolinhas\Bolinhas.exe" -ArgumentList '--animar --menu-desktop'
    Start-Process "$Destino\SomTeclas\SomTeclas.exe"
  }
}
