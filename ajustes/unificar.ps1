# Pula a tela do relogio e abre direto a de senha. -Desfazer volta ao normal. A senha continua exigida.
param([switch]$Desfazer)
$log = Join-Path $PSScriptRoot 'unificar.log'
$k = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Personalization'
try {
  if ($Desfazer) {
    Remove-ItemProperty $k -Name NoLockScreen -ErrorAction SilentlyContinue
  } else {
    $antes = (Get-ComputerRestorePoint | Measure-Object SequenceNumber -Maximum).Maximum
    Checkpoint-Computer -Description 'Antes de unificar a tela de bloqueio' -RestorePointType MODIFY_SETTINGS -WarningVariable aviso -ErrorAction Stop
    $depois = Get-ComputerRestorePoint | Sort-Object SequenceNumber | Select-Object -Last 1
    "ponto antes=$antes ultimo=$($depois.SequenceNumber) $($depois.Description) aviso=$aviso" | Out-File $log -Encoding utf8
    if (-not $depois) { throw 'sem nenhum ponto de restauracao' }
    if (-not (Test-Path $k)) { New-Item $k -Force | Out-Null }
    New-ItemProperty $k -Name NoLockScreen -Value 1 -PropertyType DWord -Force | Out-Null
  }
  "NoLockScreen=$((Get-ItemProperty $k -ErrorAction SilentlyContinue).NoLockScreen) ok" | Out-File $log -Append -Encoding utf8
} catch { $m = "ERRO $_"; Write-Host $m -ForegroundColor Red; $m | Out-File $log -Append -Encoding utf8 }
