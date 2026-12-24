# EXEMPLO: ajuste antes de usar (nao testado de ponta a ponta).
# Admin. Copia o pacote para uma pasta que usuarios comuns nao alteram e cria a entrada de login. -Desfazer remove.
param([Parameter(Mandatory)][string]$Origem, [switch]$Desfazer)
$ErrorActionPreference = 'Stop'; $d = 'C:\Program Files\VisualMac'; $log = "$env:ProgramData\VisualMac\ativar.log"; New-Item (Split-Path $log) -ItemType Directory -Force | Out-Null
$menu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs"; $sis = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System'
function Atalho($onde, $script, $desc) {
  $a = (New-Object -ComObject WScript.Shell).CreateShortcut($onde); $a.TargetPath = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
  $a.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$d\$script`""; $a.WindowStyle = 7; $a.Description = $desc; $a.Save()
}
try {
  if ($Desfazer) {
    Remove-Item "$menu\StartUp\Visual Mac.lnk","$menu\Desfazer Visual Mac.lnk" -ErrorAction SilentlyContinue
    Remove-ItemProperty $sis DisableAcrylicBackgroundOnLogon -ErrorAction SilentlyContinue; 'desfeito' | Out-File $log -Encoding utf8; exit
  }
  New-Item $d -ItemType Directory -Force | Out-Null
  robocopy $Origem $d /MIR /NFL /NDL /NJH /NJS | Out-Null; if ($LASTEXITCODE -ge 8) { throw "robocopy $LASTEXITCODE" }
  icacls $d /reset /T /Q | Out-Null
  Atalho "$menu\StartUp\Visual Mac.lnk" 'aplicar.ps1' 'Aplica o visual Mac no login'
  Atalho "$menu\Desfazer Visual Mac.lnk" 'desfazer.ps1' 'Volta o visual antigo neste usuario'
  New-ItemProperty $sis DisableAcrylicBackgroundOnLogon -Value 1 -PropertyType DWord -Force | Out-Null
  "ok arquivos=$((Get-ChildItem $d -Recurse -File).Count) nitida=$((Get-ItemProperty $sis).DisableAcrylicBackgroundOnLogon)" | Out-File $log -Encoding utf8
  Get-AppxPackage -AllUsers Seelen.SeelenUI | ForEach-Object { "$($_.PackageFullName) $($_.PackageUserInformation)" } | Out-File $log -Append -Encoding utf8
} catch { "ERRO $_" | Out-File $log -Encoding utf8 }
