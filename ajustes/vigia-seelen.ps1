# Vigia do Seelen UI: no login, abre a barra e os widgets se o serviço do Seelen falhar na primeira tentativa,
# e restaura janelas dele que ficaram minimizadas. Roda por até 2 minutos e sai.
#   vigia-seelen.ps1             vigia agora
#   vigia-seelen.ps1 -Instalar   cria a tarefa de login "Vigia do Seelen"
#   vigia-seelen.ps1 -Remover    apaga a tarefa
#   vigia-seelen.ps1 -Teste      confere a regra de decisão
param([switch]$Instalar, [switch]$Remover, [switch]$Teste, [int]$Segundos = 120)
$ErrorActionPreference = 'Stop'
$tarefa = 'Vigia do Seelen'
$log = "$env:LOCALAPPDATA\VisualMac\vigia-seelen.log"

# Só abre depois de 8 s fora do ar (o serviço costuma abrir em até 5 s) e espera 20 s entre tentativas.
function Deve-Abrir([bool]$rodando, [double]$foraHa, [double]$ultimaHa) { -not $rodando -and $foraHa -ge 8 -and $ultimaHa -ge 20 }

if ($Teste) {
  if ((Deve-Abrir $true 99 99) -or (Deve-Abrir $false 3 99) -or (Deve-Abrir $false 30 5) -or -not (Deve-Abrir $false 8 99)) { throw 'regra errada' }
  'vigia ok'; exit
}
if ($Remover) { Unregister-ScheduledTask $tarefa -Confirm:$false; "tarefa removida"; exit }
if ($Instalar) {
  $eu = "$env:USERDOMAIN\$env:USERNAME"
  $a = New-ScheduledTaskAction -Execute "$env:WINDIR\System32\conhost.exe" -Argument "--headless powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
  $c = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 5)
  $p = New-ScheduledTaskPrincipal -UserId $eu -LogonType Interactive -RunLevel Limited
  Register-ScheduledTask $tarefa -Action $a -Trigger (New-ScheduledTaskTrigger -AtLogOn -User $eu) -Settings $c -Principal $p -Force | Out-Null
  "tarefa criada"; exit
}

Add-Type @'
using System; using System.Runtime.InteropServices;
public class Vigia {
  delegate bool F(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(F f, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);
  public static int Restaurar(uint pid) { // 4 = mostra sem roubar o foco
    int n = 0;
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h) && IsIconic(h)) { ShowWindow(h, 4); n++; } return true; }, IntPtr.Zero);
    return n;
  }
}
'@
New-Item (Split-Path $log) -ItemType Directory -Force | Out-Null
function Nota($t) { "$(Get-Date -f s) $t" | Out-File $log -Append -Encoding utf8 }
$sessao = (Get-Process -Id $PID).SessionId
$inicio = Get-Date; $fora = $null; $ultima = [datetime]::MinValue
Nota 'inicio'
while (((Get-Date) - $inicio).TotalSeconds -lt $Segundos) {
  $ui = Get-Process seelen-ui -ErrorAction SilentlyContinue | Where-Object SessionId -eq $sessao | Select-Object -First 1
  if ($ui) { $fora = $null; $n = [Vigia]::Restaurar($ui.Id); if ($n) { Nota "restaurei $n janela(s)" } }
  elseif (-not $fora) { $fora = Get-Date }
  $foraHa = if ($fora) { ((Get-Date) - $fora).TotalSeconds } else { 0 }
  if ((Get-Process explorer -ErrorAction SilentlyContinue) -and (Deve-Abrir ([bool]$ui) $foraHa ((Get-Date) - $ultima).TotalSeconds)) {
    Nota 'Seelen fora do ar: abrindo'
    Start-Process 'shell:AppsFolder\Seelen.SeelenUI_p6yyn03m1894e!App'; $ultima = Get-Date
  }
  Start-Sleep 2
}
Nota 'fim'
