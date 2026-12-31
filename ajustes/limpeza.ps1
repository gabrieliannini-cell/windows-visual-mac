# Limpeza opcional do Windows 11. Leia docs/limpeza.md antes. Precisa de administrador.
#   limpeza.ps1 -Simular -Xbox -Telemetria     mostra o que faria, sem mudar nada
#   limpeza.ps1 -Xbox -Telemetria -Atualizacoes -Epic   aplica so as partes escolhidas
#   limpeza.ps1 -Desfazer                      devolve registro, servicos e tarefas
#   limpeza.ps1 -Teste                         testa o guardar e o desfazer em uma chave temporaria
param([switch]$Xbox, [switch]$Epic, [switch]$Telemetria, [switch]$Atualizacoes,
      [switch]$Simular, [switch]$Desfazer, [switch]$Teste)
$ErrorActionPreference = 'Stop'
$Estado = "$env:ProgramData\windows-visual-mac\limpeza.json"
$script:antes = @()

function Read-Estado { if (Test-Path $Estado) { $j = Get-Content $Estado -Raw -Encoding UTF8 | ConvertFrom-Json; $script:antes = @($j | ForEach-Object { $_ }) } }
function Save-Estado {
    New-Item -ItemType Directory -Force (Split-Path $Estado) | Out-Null
    ConvertTo-Json -InputObject @($script:antes) -Depth 4 | Out-File $Estado -Encoding utf8
}
# guarda so o primeiro valor: rodar duas vezes nao perde o original
function Add-Antes($item) {
    if (-not ($script:antes | Where-Object { $_.tipo -eq $item.tipo -and $_.alvo -eq $item.alvo -and $_.nome -eq $item.nome })) {
        $script:antes += [pscustomobject]$item; Save-Estado
    }
}
function Set-Valor($chave, $nome, $valor, $tipo = 'DWord') {
    if ($Simular) { "registro: $chave\$nome = $valor"; return }
    $k = if (Test-Path $chave) { Get-Item $chave }
    $existia = $k -and ($k.GetValueNames() -contains $nome)
    Add-Antes @{ tipo = 'registro'; alvo = $chave; nome = $nome; existia = [bool]$existia
        valor = $(if ($existia) { $k.GetValue($nome) }); formato = $(if ($existia) { "$($k.GetValueKind($nome))" }) }
    if (-not $k) { New-Item $chave -Force | Out-Null }
    New-ItemProperty $chave -Name $nome -Value $valor -PropertyType $tipo -Force | Out-Null
    "registro: $chave\$nome = $valor"
}
function Disable-Servico($nome) {
    $chave = "HKLM:\SYSTEM\CurrentControlSet\Services\$nome"
    if (-not (Test-Path $chave)) { return }
    Set-Valor $chave 'Start' 4
    if (-not $Simular) { Stop-Service $nome -Force -ErrorAction SilentlyContinue }
}
function Disable-Tarefa($caminho, $nome) {
    $t = Get-ScheduledTask -TaskPath $caminho -TaskName $nome -ErrorAction SilentlyContinue
    if (-not $t -or $t.State -eq 'Disabled') { return }
    if (-not $Simular) { Add-Antes @{ tipo = 'tarefa'; alvo = $caminho; nome = $nome }; $t | Disable-ScheduledTask | Out-Null }
    "tarefa desligada: $caminho$nome"
}
function Undo-Tudo {
    $falhou = @()
    foreach ($i in $script:antes) {
        try {  # uma tarefa removida por atualizacao nao pode parar o resto
            if ($i.tipo -eq 'tarefa') { Enable-ScheduledTask -TaskPath $i.alvo -TaskName $i.nome | Out-Null }
            elseif ($i.existia) { New-ItemProperty $i.alvo -Name $i.nome -Value $i.valor -PropertyType $i.formato -Force | Out-Null }
            else { Remove-ItemProperty $i.alvo -Name $i.nome -ErrorAction SilentlyContinue }
            "devolvido: $($i.alvo) $($i.nome)"
        } catch { $falhou += $i; "Aviso: nao devolvi $($i.alvo) $($i.nome) ($($_.Exception.Message))" }
    }
    $script:antes = @($falhou)  # so o que falhou fica guardado, para o proximo -Desfazer
}

if ($Teste) {
    $c = "HKCU:\SOFTWARE\windows-visual-mac-teste"; $Estado = "$env:TEMP\limpeza-teste.json"; $Simular = $false
    try {
        New-Item $c -Force | Out-Null; New-ItemProperty $c -Name A -Value 7 -PropertyType DWord | Out-Null
        Set-Valor $c A 0 | Out-Null; Set-Valor $c A 1 | Out-Null; Set-Valor $c B 'x' String | Out-Null
        $script:antes = @(); Read-Estado
        if ($script:antes.Count -ne 2) { throw 'deveria guardar 2 valores' }
        Undo-Tudo | Out-Null; $k = Get-Item $c
        if ($k.GetValue('A') -ne 7) { throw 'A nao voltou para 7' }
        if ($k.GetValueNames() -contains 'B') { throw 'B deveria sumir' }
        'teste ok'
    } finally { Remove-Item $c -Recurse -Force; Remove-Item $Estado -ErrorAction SilentlyContinue }
    return
}
if (-not ($Xbox -or $Epic -or $Telemetria -or $Atualizacoes -or $Desfazer)) { Get-Content $PSCommandPath -TotalCount 5; return }
$adm = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $adm -and -not $Simular) { throw 'Abra o PowerShell como administrador.' }
Read-Estado
if ($Desfazer) {
    if (-not $script:antes) { 'Nada para desfazer.'; return }
    if ($Simular) { $script:antes | ForEach-Object { "devolveria: $($_.alvo) $($_.nome)" }; return }
    Undo-Tudo
    if ($script:antes) { Save-Estado; 'Aviso: alguns itens nao voltaram (veja acima). Rode -Desfazer de novo.'; return }
    Remove-Item $Estado
    'Pronto. Reinicie o computador. Os aplicativos removidos precisam ser instalados de novo.'
    return
}
if (-not $Simular) { try { Checkpoint-Computer -Description 'Antes da limpeza' -RestorePointType MODIFY_SETTINGS } catch { "Aviso: sem ponto de restauracao ($($_.Exception.Message))" } }
$pol = 'HKLM:\SOFTWARE\Policies\Microsoft'

if ($Xbox) {
    foreach ($n in 'Microsoft.GamingApp', 'Microsoft.XboxGamingOverlay', 'Microsoft.XboxGameOverlay', 'Microsoft.XboxSpeechToTextOverlay',
        'Microsoft.XboxIdentityProvider', 'Microsoft.Xbox.TCUI', 'Microsoft.Edge.GameAssist') {
        Get-AppxPackage -Name $n | ForEach-Object {
            if (-not $Simular) { try { $_ | Remove-AppxPackage } catch { "Aviso: $n nao saiu ($($_.Exception.Message))"; return } }
            "aplicativo removido: $n"
        }
    }
    Set-Valor "$pol\Windows\GameDVR" AllowGameDVR 0
    'XblAuthManager', 'XblGameSave', 'XboxGipSvc', 'XboxNetApiSvc', 'BcastDVRUserService' | ForEach-Object { Disable-Servico $_ }
    Disable-Tarefa '\Microsoft\XblGameSave\' 'XblGameSaveTask'
}
if ($Telemetria) {
    'DiagTrack', 'dmwappushservice', 'WerSvc', 'InventorySvc' | ForEach-Object { Disable-Servico $_ }
    $w = '\Microsoft\Windows\'
    Disable-Tarefa "${w}Application Experience\" 'Microsoft Compatibility Appraiser Exp'
    Disable-Tarefa "${w}Autochk\" 'Proxy'
    Disable-Tarefa "${w}Customer Experience Improvement Program\" 'Consolidator'
    Disable-Tarefa "${w}Customer Experience Improvement Program\" 'UsbCeip'
    Disable-Tarefa "${w}Device Information\" 'Device'
    Disable-Tarefa "${w}Device Information\" 'Device User'
    Disable-Tarefa "${w}Feedback\Siuf\" 'DmClient'
    Disable-Tarefa "${w}Feedback\Siuf\" 'DmClientOnScenarioDownload'
    Disable-Tarefa "${w}Windows Error Reporting\" 'QueueReporting'
    Set-Valor "$pol\Windows\DataCollection" AllowTelemetry 0
    Set-Valor "$pol\Windows\DataCollection" DoNotShowFeedbackNotifications 1
    Set-Valor "$pol\Windows\DataCollection" LimitDiagnosticLogCollection 1
    Set-Valor "$pol\Windows\DataCollection" LimitDumpCollection 1
    Set-Valor "$pol\Windows\Windows Error Reporting" Disabled 1
    Set-Valor "$pol\Windows\CloudContent" DisableWindowsConsumerFeatures 1
    Set-Valor "$pol\Windows\AdvertisingInfo" DisabledByGroupPolicy 1
    Set-Valor "$pol\Windows\System" PublishUserActivities 0
    Set-Valor "$pol\Windows\System" UploadUserActivities 0
    Set-Valor "$pol\Windows\AppCompat" AITEnable 0
    Set-Valor "$pol\Windows\AppCompat" DisableInventory 1
    Set-Valor "$pol\Windows\DeliveryOptimization" DODownloadMode 0
    Set-Valor "$pol\Edge" DiagnosticData 0
    $u = 'HKCU:\SOFTWARE'
    Set-Valor "$u\Policies\Microsoft\Windows\Explorer" DisableSearchBoxSuggestions 1
    Set-Valor "$u\Policies\Microsoft\office\common\clienttelemetry" sendtelemetry 3
    Set-Valor "$u\Microsoft\Siuf\Rules" NumberOfSIUFInPeriod 0
    Set-Valor "$u\Microsoft\InputPersonalization" RestrictImplicitInkCollection 1
    Set-Valor "$u\Microsoft\InputPersonalization" RestrictImplicitTextCollection 1
    Set-Valor "$u\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy" HasAccepted 0
}
if ($Atualizacoes) {
    $versao = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').DisplayVersion
    Set-Valor "$pol\Windows\WindowsUpdate" ExcludeWUDriversInQualityUpdate 1
    Set-Valor "$pol\Windows\WindowsUpdate" SetAllowOptionalContent 0
    Set-Valor "$pol\Windows\WindowsUpdate" TargetReleaseVersion 1
    Set-Valor "$pol\Windows\WindowsUpdate" ProductVersion 'Windows 11' String
    Set-Valor "$pol\Windows\WindowsUpdate" TargetReleaseVersionInfo $versao String
    Set-Valor 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings' IsContinuousInnovationOptedIn 0
}
if ($Epic) {
    $jogos = @(Get-ChildItem "$env:ProgramData\Epic\EpicGamesLauncher\Data\Manifests\*.item" -ErrorAction SilentlyContinue |
        ForEach-Object { (Get-Content $_.FullName -Raw -Encoding UTF8 | ConvertFrom-Json).DisplayName })
    $app = Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' |
        Where-Object { $_.DisplayName -eq 'Epic Games Launcher' -and $_.PSChildName -match '^\{[0-9A-F-]{36}\}$' } | Select-Object -First 1
    if (-not $app) { 'Epic Games Launcher nao encontrado.' }
    else {
        "O desinstalador da Epic tambem apaga os jogos dela: $(if ($jogos) { $jogos -join ', ' } else { 'nenhum registrado' })"
        if ($Simular) { 'desinstalaria: Epic Games Launcher' }
        elseif ((Read-Host 'Digite SIM para desinstalar') -ceq 'SIM') {
            $p = Start-Process msiexec.exe -ArgumentList "/x $($app.PSChildName) /qb /norestart" -Wait -PassThru
            "Epic: codigo $($p.ExitCode) (0 ou 3010 = certo)"
        } else { 'Epic mantida.' }
    }
}
if (-not $Simular) { 'Pronto. Reinicie o computador.' }
