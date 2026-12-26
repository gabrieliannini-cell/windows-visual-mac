# Volta o visual antigo SO neste usuario.
$d = "$env:LOCALAPPDATA\VisualMac"; $s = (Get-Process -Id $PID).SessionId
New-Item $d -ItemType Directory -Force | Out-Null
'desligado' | Out-File "$d\desligado.txt"
Get-Process Bolinhas,SomTeclas,seelen-ui -ErrorAction SilentlyContinue | Where-Object SessionId -eq $s | Stop-Process -Force
# so desinstala o Seelen se foi o aplicar.ps1 que instalou
if (Test-Path "$d\instalei-seelen.txt") { Get-AppxPackage Seelen.SeelenUI | Remove-AppxPackage }
elseif (Test-Path "$d\antes-seelen") { Copy-Item "$d\antes-seelen\*" "$env:APPDATA\com.seelen.seelen-ui" -Recurse -Force }
if (Test-Path "$d\antes-cursor.reg") {
  $k = 'HKCU:\Control Panel\Cursors'
  (Get-Item $k).Property | Where-Object { $_ -match '^(Arrow|Help|AppStarting|Wait|Crosshair|IBeam|NWPen|No|Size.*|UpArrow|Hand|Pin|Person)$' } | ForEach-Object { Set-ItemProperty $k $_ '' }
  reg.exe import "$d\antes-cursor.reg" | Out-Null
}
$adv = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
if (Test-Path "$d\antes-atalhos.txt") { Set-ItemProperty $adv DisabledHotkeys (Get-Content "$d\antes-atalhos.txt" -Raw).Trim() }
else { Remove-ItemProperty $adv DisabledHotkeys -ErrorAction SilentlyContinue }
if (-not (Get-Process explorer -ErrorAction SilentlyContinue | Where-Object SessionId -eq $s)) { Start-Process explorer.exe }
'Pronto. Saia da conta e entre de novo.'; Start-Sleep 6
