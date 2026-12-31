# Instalador: detecta o computador e instala só o que serve, sem Seelen UI. / Installer: detects this computer and installs only what fits, without Seelen UI.
#   INSTALAR.cmd (duplo clique)    instalar.ps1 -Simular    instalar.ps1 -Desfazer    instalar.ps1 -Teste
param([switch]$Desfazer, [switch]$Teste, [switch]$Simular, [string]$Dados = "$env:LOCALAPPDATA\VisualMac",
  [string]$Inicio = [Environment]::GetFolderPath('Startup'), [ValidateSet('verificar', 'teste', 'desfazer')][string]$Elevado, [string]$Origem, [string]$Usuario, [string]$Hashes)
$ErrorActionPreference = 'Stop'
$tarefa = 'Visual Mac - Ventoinha ThinkPad'
$pf = Join-Path $env:ProgramFiles 'VisualMac\Ventoinha'
$urlModulo = 'https://github.com/namazso/PawnIO.Modules/releases/download/0.2.12/release_0_2_12.zip'
$hashModulo = '09698897ce19b92f1043a2e322cfcf0b1fe823e0b576971b178a65244fb0af9d'

function L($pt, $en) { if ((Get-UICulture).Name -like 'pt*') { $pt } else { $en } }
function Aviso($t) { Write-Host $t -ForegroundColor Yellow }
function Perguntar($t, $padrao) {
  $r = Read-Host ("$t " + $(if ($padrao) { '[S/n]' } else { '[s/N]' }))
  if ($r -eq '') { $padrao } elseif ($r -match '^(s|sim|y|yes)$') { $true } else { $false }
}
function Generico($t) { (-not $t) -or $t -match 'O\.E\.M|System Product Name|Default string|Not Applicable|To be filled|Undefined' }
function Detectar {
  $b = Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\BIOS'
  $pnp = @(Get-PnpDevice -ErrorAction SilentlyContinue)
  [pscustomobject]@{
    Fabricante = [string]$b.SystemManufacturer; Modelo = [string]$b.SystemProductName; Versao = [string]$b.SystemVersion
    Build = (Get-CimInstance Win32_OperatingSystem).BuildNumber
    Notebook = [bool](Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue)
    Seelen = [bool](Get-Process -Name 'seelen*' -ErrorAction SilentlyContinue)
    Touchpad = [bool]($pnp | Where-Object { $_.Class -in 'Mouse', 'HIDClass' -and $_.FriendlyName -match 'ELAN' -and $_.FriendlyName -notmatch 'Precis' })
    Vpc = [bool]($pnp | Where-Object InstanceId -like 'ACPI\VPC2004*')
  }
}
function Escolher-Ventoinha($fabricante, $versao, $vpc) {
  if ($fabricante -eq 'LENOVO' -and $versao -like 'ThinkPad *') { 'thinkpad' }
  elseif ($fabricante -eq 'LENOVO' -and $vpc) { 'lenovo' }
  else { 'nenhuma' }
}
function Registrar($linha) {
  New-Item $Dados -ItemType Directory -Force | Out-Null
  Add-Content -Path (Join-Path $Dados 'instalado.txt') -Value $linha -Encoding UTF8
}
function Confirmar-Hash($arquivo, $esperado) {
  if ((Get-FileHash -Path $arquivo -Algorithm SHA256).Hash -ne $esperado) {
    Remove-Item $arquivo -Force
    throw (L 'SHA256 diferente do esperado: arquivo apagado.' 'SHA256 mismatch: file deleted.')
  }
}
function Elevar($acao, $pasta) {
  $eu = [Security.Principal.WindowsIdentity]::GetCurrent().Name
  $h = if ($acao -eq 'verificar') { (Get-FileHash "$pasta\ThinkPad.exe", "$pasta\LpcACPIEC.bin").Hash -join ';' } else { '-' }
  $a = '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Elevado', $acao, '-Origem', "`"$pasta`"", '-Usuario', "`"$eu`"", '-Hashes', "`"$h`""
  (Start-Process powershell -ArgumentList $a -Verb RunAs -Wait -PassThru).ExitCode
}
function Compilar($nome, $exeNome) {
  $dir = Join-Path $PSScriptRoot "programas\$nome"; $antes = (Get-Date).AddSeconds(-2)
  & "$dir\compilar.cmd" | ForEach-Object { Write-Host $_ }
  $exe = Join-Path $dir $exeNome
  if (-not (Test-Path $exe) -or (Get-Item $exe).LastWriteTime -lt $antes) { throw (L "não compilou $exeNome" "did not build $exeNome") }
  $exe
}
# Pede para fechar e espera: com o programa aberto, o Windows não deixa trocar nem apagar o arquivo.
function Parar($exe) {
  if (-not (Test-Path $exe)) { return }
  try { & $exe --sair | Out-Null } catch {}
  $nome = [IO.Path]::GetFileNameWithoutExtension($exe)
  for ($n = 0; $n -lt 200 -and (Get-Process $nome -ErrorAction SilentlyContinue | Where-Object Path -eq $exe); $n++) { Start-Sleep -Milliseconds 100 }
}
function Abrir($exe, $argumentos) { if ($argumentos) { Start-Process $exe $argumentos } else { Start-Process $exe } }
function Instalar-Programa($nome, $origem, $argumentos) {
  $pasta = Join-Path $Dados $nome; $exe = Join-Path $pasta "$nome.exe"; $lnk = Join-Path $Inicio "Visual Mac - $nome.lnk"
  Parar $exe
  New-Item $pasta, $Inicio -ItemType Directory -Force | Out-Null
  Copy-Item $origem $exe -Force
  $l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
  $l.TargetPath = $exe; $l.Arguments = $argumentos; $l.WorkingDirectory = $pasta; $l.Save()
  Registrar "programa|$nome"; Registrar "pasta|$pasta"; Registrar "atalho|$lnk"
  if (-not $Teste) { Abrir $exe $argumentos }
}
# Script de Python que alimenta um widget: copia, cria o atalho de início e abre.
function Instalar-Script($nome, $origem, $pyw) {
  $pasta = Join-Path $Dados $nome; $lnk = Join-Path $Inicio "Visual Mac - $nome.lnk"; $py = Join-Path $pasta (Split-Path $origem -Leaf)
  Parar-Script $origem $pyw  # vale para uma cópia aberta de qualquer pasta
  New-Item $pasta, $Inicio -ItemType Directory -Force | Out-Null
  Copy-Item $origem $pasta -Force
  $l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
  $l.TargetPath = $pyw; $l.Arguments = "`"$py`""; $l.WorkingDirectory = $pasta; $l.Save()
  Registrar "programa|$nome"; Registrar "pasta|$pasta"; Registrar "atalho|$lnk"
  if (-not $Teste) { Start-Process $pyw "`"$py`"" }
}
function Parar-Script($py, $pyw) {
  $nome = Split-Path $py -Leaf
  if ($Teste -or -not $pyw -or $nome -notin 'limites.py', 'consumo.py') { return }
  Start-Process $pyw "`"$py`" --sair" -Wait
  for ($n = 0; $n -lt 300 -and (Get-CimInstance Win32_Process -Filter "Name='pythonw.exe'" | Where-Object { "$($_.CommandLine)" -match "[\\/]$([regex]::Escape($nome))" }); $n++) { Start-Sleep -Milliseconds 100 }
}
# A ventoinha nao tem saida limpa (--sair): encerra pelo caminho completo na linha de comando.
# Sem o finally dela, o driver para sozinho em ~9 s sem renovacao e a ventoinha volta ao firmware.
function Parar-Ventoinha($py) {
  $alvo = [regex]::Escape($py)
  $vivos = @(Get-CimInstance Win32_Process -Filter "Name='pythonw.exe'" | Where-Object { "$($_.CommandLine)" -match $alvo })
  if (-not $vivos) { return }
  $vivos | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  Start-Sleep -Seconds 10
}
function Achar-Pythonw {
  $py = Achar-Python
  if (-not $py) { return $null }
  $env:PYTHONIOENCODING = 'utf-8'; [Console]::OutputEncoding = [Text.Encoding]::UTF8  # nome de usuário com acento
  Join-Path (Split-Path (& $py -c 'import sys; print(sys.executable)').Trim()) 'pythonw.exe'
}
function Achar-Python {
  foreach ($c in 'python', 'py') {
    if (Get-Command $c -ErrorAction SilentlyContinue) { & $c -c 'import sys' | Out-Null; if ($LASTEXITCODE -eq 0) { return $c } }
  }
  $null
}
function Ventoinha-ThinkPad {
  Aviso (L 'EXPERIMENTAL: nunca testado em um ThinkPad de verdade; instala um driver de kernel de terceiros (PawnIO, assinado, https://pawnio.eu).' 'EXPERIMENTAL: never tested on a real ThinkPad; installs a third-party kernel driver (PawnIO, signed, https://pawnio.eu).')
  if ((Read-Host (L 'Digite SIM para continuar' 'Type SIM to continue')) -cne 'SIM') { return }
  $exe = Compilar 'Ventoinha' 'ThinkPad.exe'
  $staging = Join-Path $env:TEMP ('vm-ventoinha-' + [guid]::NewGuid().ToString('N'))
  New-Item $staging -ItemType Directory | Out-Null
  try {
    Copy-Item $exe $staging
    & "$staging\ThinkPad.exe" verificar | Out-Host
    $c = $LASTEXITCODE
    if ($c -eq 1) { Aviso (L 'Este modelo não é aceito pelo programa. Nada foi instalado.' 'This model is not accepted by the program. Nothing was installed.'); return }
    $dll = Join-Path $env:ProgramFiles 'PawnIO\PawnIOLib.dll'
    if (-not (Test-Path $dll)) { & winget install --id namazso.PawnIO --exact --source winget | Out-Host }
    if (-not (Test-Path $dll)) { throw (L 'o PawnIO não foi instalado' 'PawnIO was not installed') }
    Invoke-WebRequest $urlModulo -OutFile "$staging\modulos.zip" -UseBasicParsing
    Confirmar-Hash "$staging\modulos.zip" $hashModulo
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead("$staging\modulos.zip")
    try {
      $e = $zip.Entries | Where-Object Name -eq 'LpcACPIEC.bin' | Select-Object -First 1
      if (-not $e) { throw 'LpcACPIEC.bin não está no zip' }
      [IO.Compression.ZipFileExtensions]::ExtractToFile($e, "$staging\LpcACPIEC.bin", $true)
    } finally { $zip.Dispose() }
    Registrar "tarefa|$tarefa"  # antes de elevar: o -Desfazer limpa mesmo se parar no meio
    if ((Elevar 'verificar' $staging) -ne 0) { Aviso (L 'O driver não passou na verificação elevada. Nada mais foi feito.' 'The driver failed the elevated check. Nothing else was done.'); return }
    if ((Read-Host (L 'Digite SIM para rodar o teste (a ventoinha acelera)' 'Type SIM to run the test (fan speeds up)')) -cne 'SIM') { return }
    if ((Elevar 'teste' $staging) -ne 0) { Aviso (L 'Teste falhou: a tarefa não foi criada.' 'Test failed: task not created.'); return }
    Write-Host (L 'Ventoinha ThinkPad instalada: roda no login, com privilégios elevados.' 'ThinkPad fan control installed: runs at logon, elevated.')
  } finally { Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue }
}
function Ventoinha-Lenovo {
  $py = Achar-Python
  if (-not $py) {
    if (-not (Perguntar (L 'Python 3 não encontrado. Instalar pelo winget (Python.Python.3.12)?' 'Python 3 not found. Install with winget (Python.Python.3.12)?') $true)) { return }
    & winget install --id Python.Python.3.12 --exact --source winget
    if ($LASTEXITCODE -ne 0) { throw 'winget (Python) falhou' }
    Aviso (L 'Python instalado. Abra um terminal novo e rode o instalador de novo para a ventoinha.' 'Python installed. Open a new terminal and run the installer again for the fan.')
    return
  }
  $src = Join-Path $PSScriptRoot 'programas\Ventoinha\ventoinha.py'
  & $py $src verificar | Out-Host
  if ($LASTEXITCODE -ne 0) {
    Aviso (L 'O driver não respondeu neste computador. Nada foi instalado.' 'The driver did not respond on this computer. Nothing was installed.')
    if (Perguntar (L 'Abrir o suporte da Lenovo para procurar "Energy Management" do seu modelo? (não baixo nada sozinho)' 'Open Lenovo support to search "Energy Management" for your model? (nothing is downloaded by me)') $false) { Start-Process 'https://pcsupport.lenovo.com' }
    return
  }
  if (Perguntar (L 'Rodar o teste? A ventoinha deve acelerar por uns 8 segundos.' 'Run the test? The fan should speed up for about 8 seconds.') $true) { & $py $src teste | Out-Host }
  else { Aviso (L 'Sem o teste, a ventoinha não é instalada.' 'Without the test, fan control is not installed.'); return }
  if (-not (Perguntar (L 'A ventoinha acelerou?' 'Did the fan speed up?') $false)) { return }
  $dir = Join-Path $Dados 'Ventoinha'
  New-Item $dir -ItemType Directory -Force | Out-Null
  Copy-Item $src $dir -Force
  $pyw = Achar-Pythonw
  $lnk = Join-Path $Inicio 'Visual Mac - Ventoinha.lnk'
  $l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
  $l.TargetPath = $pyw; $l.Arguments = "`"$dir\ventoinha.py`""; $l.WorkingDirectory = $dir; $l.Save()
  Registrar 'programa|Ventoinha'; Registrar "pasta|$dir"; Registrar "atalho|$lnk"
  Start-Process $pyw "`"$dir\ventoinha.py`""
}
function Desfazer-Tudo {
  $arq = Join-Path $Dados 'instalado.txt'
  if (-not (Test-Path $arq)) { Write-Host (L 'Nada instalado por este instalador.' 'Nothing installed by this installer.'); return }
  $linhas = @(Get-Content $arq -Encoding UTF8)
  $nomes = 'Mac', 'Bolinhas', 'Gestos', 'Ventoinha', 'Consumo', 'Limites', 'Agenda'
  $pyw = Achar-Pythonw
  $atalhos = $nomes | ForEach-Object { Join-Path $Inicio "Visual Mac - $_.lnk" }
  $pastas = $nomes | ForEach-Object { Join-Path $Dados $_ }
  foreach ($l in $linhas) {
    $p = $l -split '\|', 2
    if ($p[0] -eq 'atalho') { if ($atalhos -contains $p[1]) { Remove-Item $p[1] -Force -ErrorAction SilentlyContinue } else { Aviso "ignorado: $($p[1])" } }
    elseif ($p[0] -eq 'pasta') {
      if ($pastas -notcontains $p[1]) { Aviso "ignorado: $($p[1])"; continue }
      $dir = $p[1]
      if (-not (Test-Path $dir)) { continue }
      foreach ($f in @(Get-ChildItem $dir -File | Where-Object { $_.Extension -eq '.exe' -or $_.Name -in 'ventoinha.py', 'consumo.py', 'limites.py', 'sincronizar.py' })) {
        if ($f.Extension -eq '.exe') { Parar $f.FullName } elseif ($f.Name -eq 'ventoinha.py') { Parar-Ventoinha $f.FullName } else { Parar-Script $f.FullName $pyw }
        try { Remove-Item $f.FullName -Force } catch { Aviso ((L 'Em uso, ficou: {0}' 'In use, left behind: {0}') -f $f.FullName) }
      }
      try { if (-not (Get-ChildItem $dir -Force)) { Remove-Item $dir -Force } } catch { Aviso ((L 'Em uso, ficou: {0}' 'In use, left behind: {0}') -f $dir) }
    }
  }
  Remove-Item (Join-Path $Dados 'dados\eventos.json') -Force -ErrorAction SilentlyContinue  # agenda pessoal, gravada por sincronizar.py
  if ($linhas -contains "tarefa|$tarefa") { Elevar 'desfazer' '' | Out-Null }
  Remove-Item $arq -Force
  Write-Host (L 'Desfeito. PawnIO e Python (se instalados) ficam. Para remover: winget uninstall --id namazso.PawnIO --exact e winget uninstall --id Python.Python.3.12 --exact. Se a ventoinha do Python estiver rodando, feche o pythonw.exe dela no Gerenciador de Tarefas.' 'Undone. PawnIO and Python (if installed) stay. To remove: winget uninstall --id namazso.PawnIO --exact and winget uninstall --id Python.Python.3.12 --exact. If the Python fan is running, close its pythonw.exe in Task Manager.')
}

if ($Elevado) {
  if ($Elevado -eq 'desfazer') {
    Parar "$pf\ThinkPad.exe"
    Unregister-ScheduledTask -TaskName $tarefa -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item $pf -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Split-Path $pf) -ErrorAction SilentlyContinue
    exit 0
  }
  if ([Security.Principal.WindowsIdentity]::GetCurrent().Name -ne $Usuario) {
    Aviso (L 'A conta de administrador não é a mesma que abriu o instalador: não dá para instalar a ventoinha assim.' 'The administrator account is not the one that opened the installer: fan control cannot be installed this way.')
    Start-Sleep 6; exit 4
  }
  if ($Elevado -eq 'verificar') {  # copia uma vez só e confere: depois tudo roda de Arquivos de Programas, onde só o administrador escreve
    New-Item $pf -ItemType Directory -Force | Out-Null
    Parar "$pf\ThinkPad.exe"
    Copy-Item "$Origem\ThinkPad.exe", "$Origem\LpcACPIEC.bin" $pf -Force
    $h = $Hashes -split ';'
    Confirmar-Hash "$pf\ThinkPad.exe" $h[0]; Confirmar-Hash "$pf\LpcACPIEC.bin" $h[1]
  }
  & "$pf\ThinkPad.exe" $Elevado
  $c = $LASTEXITCODE
  if ($Elevado -eq 'teste' -and $c -eq 0) {
    $acao = New-ScheduledTaskAction -Execute "$env:WINDIR\System32\conhost.exe" -Argument "--headless `"$pf\ThinkPad.exe`"" -WorkingDirectory $pf
    $regras = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
    $gatilho = New-ScheduledTaskTrigger -AtLogOn -User $Usuario
    $principal = New-ScheduledTaskPrincipal -UserId $Usuario -LogonType Interactive -RunLevel Highest
    Register-ScheduledTask -TaskName $tarefa -Action $acao -Trigger $gatilho -Principal $principal -Settings $regras -Force | Out-Null
    Start-ScheduledTask $tarefa
  }
  exit $c
}

if ($Teste) {
  $t = Join-Path $env:TEMP "vm-teste-$PID"
  New-Item $t -ItemType Directory -Force | Out-Null
  $Dados = "$t\dados"; $Inicio = "$t\inicio"
  try {
    Set-Content "$t\falso.exe" 'falso' -Encoding ASCII
    New-Item "$Dados\Mac" -ItemType Directory -Force | Out-Null
    Set-Content "$Dados\Mac\dock.txt" 'dock' -Encoding ASCII
    Instalar-Programa 'Mac' "$t\falso.exe" ''
    Instalar-Programa 'Bolinhas' "$t\falso.exe" '--menu-iniciar --menu-desktop'
    if (-not (Test-Path "$Dados\Bolinhas\Bolinhas.exe")) { throw 'cópia' }
    $lnk = (New-Object -ComObject WScript.Shell).CreateShortcut("$Inicio\Visual Mac - Bolinhas.lnk")
    if ($lnk.Arguments -ne '--menu-iniciar --menu-desktop' -or $lnk.TargetPath -ne "$Dados\Bolinhas\Bolinhas.exe") { throw 'atalho' }
    Instalar-Script 'Consumo' (Join-Path $PSScriptRoot 'programas\Dados\consumo.py') 'C:\py\pythonw.exe'
    if ((New-Object -ComObject WScript.Shell).CreateShortcut("$Inicio\Visual Mac - Consumo.lnk").Arguments -ne "`"$Dados\Consumo\consumo.py`"") { throw 'atalho do script' }
    if ((Get-Content "$Dados\instalado.txt") -notcontains 'programa|Bolinhas') { throw 'registro' }
    if ((Escolher-Ventoinha 'LENOVO' 'ThinkPad T430' $false) -ne 'thinkpad') { throw 'T430' }
    if ((Escolher-Ventoinha 'LENOVO' 'Lenovo ideapad S145-15IIL' $true) -ne 'lenovo') { throw 'IdeaPad com VPC2004' }
    if ((Escolher-Ventoinha 'LENOVO' 'Lenovo ideapad S145-15IIL' $false) -ne 'nenhuma') { throw 'IdeaPad sem VPC2004' }
    if ((Escolher-Ventoinha 'Dell Inc.' 'Inspiron 15' $true) -ne 'nenhuma') { throw 'Dell' }
    $f = "$t\pawn.bin"; Set-Content $f 'x' -Encoding ASCII
    Confirmar-Hash $f (Get-FileHash $f).Hash
    Set-Content $f 'x' -Encoding ASCII
    $ok = $true; try { Confirmar-Hash $f '0' } catch { $ok = $false }
    if ($ok -or (Test-Path $f)) { throw 'SHA256 errado aceito' }
    Desfazer-Tudo
    if (Test-Path "$Dados\Bolinhas") { throw 'pasta Bolinhas ficou' }
    if ((Test-Path "$Dados\Consumo") -or (Test-Path "$Inicio\Visual Mac - Consumo.lnk")) { throw 'Consumo ficou' }
    if (Test-Path "$Inicio\Visual Mac - Bolinhas.lnk") { throw 'atalho ficou' }
    if (-not (Test-Path "$Dados\Mac\dock.txt")) { throw 'dock.txt sumiu' }
    if (Test-Path "$Dados\instalado.txt") { throw 'registro ficou' }
    Write-Host 'instalar ok'
  } finally { Remove-Item $t -Recurse -Force -ErrorAction SilentlyContinue }
  exit 0
}

if ($Desfazer) { Desfazer-Tudo; exit 0 }

$i = Detectar
$exibir = "$($i.Fabricante) $($i.Modelo) ($($i.Versao))"
if (((Generico $i.Fabricante) -or (Generico $i.Modelo)) -and -not $Simular) {
  $digitado = Read-Host (L 'Modelo não detectado. Digite o modelo (só para registro)' 'Model not detected. Type the model (for the record only)')
  if ($digitado) { Registrar "modelo|$digitado"; $exibir = $digitado }
}
Write-Host ((L 'Este computador: {0}' 'This computer: {0}') -f $exibir)
Write-Host ((L 'Windows build {0}; notebook: {1}; Seelen UI em execução: {2}; touchpad ELAN não-preciso: {3}; ACPI\VPC2004: {4}' 'Windows build {0}; laptop: {1}; Seelen UI running: {2}; non-precision ELAN touchpad: {3}; ACPI\VPC2004: {4}') -f $i.Build, $i.Notebook, $i.Seelen, $i.Touchpad, $i.Vpc)
$seelenAviso = L 'O Seelen UI está em execução: ele e esta barra não convivem. Feche o Seelen e desligue o início automático dele nas configurações do próprio Seelen. A barra não será instalada agora.' 'Seelen UI is running: it and this bar do not work together. Close Seelen and turn off its autostart in Seelen''s own settings. The bar will not be installed now.'
$confirmado = $Simular -or (Perguntar (L 'É este?' 'Is this it?') $true)
$tipo = if ($confirmado) { Escolher-Ventoinha $i.Fabricante $i.Versao $i.Vpc } else { 'nenhuma' }

# Widgets que dependem de um script; só aparecem para quem pode usar.
$scripts = @(@{ Nome = 'Consumo'; Arquivo = 'consumo.py'; Texto = (L 'uso de CPU, GPU e memória na área de trabalho' 'CPU, GPU and memory usage on the desktop') })
if (Test-Path "$HOME\.claude.json") { $scripts += @{ Nome = 'Limites'; Arquivo = 'limites.py'; Texto = (L 'limites de uso do Claude' 'Claude usage limits') } }
if (Test-Path "$HOME\Agenda\endereco.txt") { $scripts += @{ Nome = 'Agenda'; Arquivo = 'sincronizar.py'; Texto = (L 'eventos do Google Agenda, lidos a cada login (baixa o pacote tzdata, de fusos horários)' 'Google Calendar events, read at each logon (downloads the tzdata time zone package)') } }

if ($Simular) {
  Write-Host "Ventoinha: $tipo"
  if ($i.Seelen) { Aviso $seelenAviso } else { Write-Host (L 'Faria: barra, dock, calendário, agenda e central de ajustes' 'Would: bar, dock, calendar, agenda and control center') }
  Write-Host (L 'Faria: Bolinhas (com --menu-iniciar --menu-desktop)' 'Would: Bolinhas (with --menu-iniciar --menu-desktop)')
  if (-not $i.Seelen) { foreach ($s in $scripts) { Write-Host ((L 'Faria, se houver Python: {0}' 'Would, if Python is present: {0}') -f $s.Texto) } }
  if ($i.Touchpad) { Write-Host (L 'Faria: gestos de quatro dedos' 'Would: four-finger gestures') }
  exit 0
}

$fazer = @()
if ($i.Seelen) { Aviso $seelenAviso } elseif (Perguntar (L 'Instalar barra, dock, calendário, agenda e central de ajustes?' 'Install bar, dock, calendar, agenda and control center?') $true) { $fazer += 'Mac' }
Aviso (L 'Bolinhas: botões vermelho, amarelo e verde nas janelas. Com elas, Win+D fecha a janela da frente em vez de mostrar a área de trabalho.' 'Bolinhas: red, yellow and green window buttons. With them, Win+D closes the front window instead of showing the desktop.')
if (Perguntar (L 'Instalar as Bolinhas?' 'Install the window buttons?') $true) { $fazer += 'Bolinhas' }
if ($i.Touchpad -and (Perguntar (L 'Instalar gestos de quatro dedos?' 'Install four-finger gestures?') $true)) { $fazer += 'Gestos' }
$argsDe = @{ Mac = ''; Bolinhas = '--menu-iniciar --menu-desktop'; Gestos = '' }
foreach ($n in $fazer) {
  try { Instalar-Programa $n (Compilar $n "$n.exe") $argsDe[$n] }
  catch { Aviso ((L 'Falhou {0}: {1}' 'Failed {0}: {1}') -f $n, $_.Exception.Message) }
}
if ($fazer -contains 'Mac') {
  $pyw = Achar-Pythonw
  # O Python da Microsoft Store pode gravar em uma cópia particular do AppData, que o Mac.exe não vê.
  if ($pyw -like '*\WindowsApps\*') { Aviso (L 'O Python da Microsoft Store não serve para estes widgets; use o de python.org.' 'The Microsoft Store Python does not work for these widgets; use the one from python.org.'); $pyw = $null }
  if (-not $pyw) { Write-Host (L 'Sem Python: os widgets de consumo, limites e Google Agenda ficam de fora. Instale o Python 3 e rode de novo se quiser.' 'No Python: the usage, limits and Google Calendar widgets are skipped. Install Python 3 and run again if you want them.') }
  else {
    foreach ($s in $scripts) {
      if (-not (Perguntar ((L 'Instalar o widget: {0}?' 'Install the widget: {0}?') -f $s.Texto) $true)) { continue }
      if ($s.Nome -eq 'Agenda') { Start-Process ($pyw -replace 'pythonw\.exe$', 'python.exe') '-m pip install --user --quiet tzdata' -Wait -NoNewWindow }
      try { Instalar-Script $s.Nome (Join-Path $PSScriptRoot "programas\Dados\$($s.Arquivo)") $pyw }
      catch { Aviso ((L 'Falhou {0}: {1}' 'Failed {0}: {1}') -f $s.Nome, $_.Exception.Message) }
    }
  }
}
if ($tipo -ne 'nenhuma' -and (Perguntar (L 'Instalar o controle da ventoinha?' 'Install fan control?') $false)) {
  try { if ($tipo -eq 'thinkpad') { Ventoinha-ThinkPad } else { Ventoinha-Lenovo } }
  catch { Aviso ((L 'Falhou a ventoinha: {0}' 'Fan failed: {0}') -f $_.Exception.Message) }
}
Write-Host (L 'Pronto. Para desfazer: INSTALAR.cmd -Desfazer' 'Done. To undo: INSTALAR.cmd -Desfazer')
