# Volta o visual antigo SO neste usuario.
$d = "$env:LOCALAPPDATA\VisualMac"; $s = (Get-Process -Id $PID).SessionId
New-Item $d -ItemType Directory -Force | Out-Null
'desligado' | Out-File "$d\desligado.txt"
Get-Process Bolinhas,SomTeclas,seelen-ui -ErrorAction SilentlyContinue | Where-Object SessionId -eq $s | Stop-Process -Force
Get-AppxPackage Seelen.SeelenUI | Remove-AppxPackage
if (Test-Path "$d\antes-cursor.reg") {
  $k = 'HKCU:\Control Panel\Cursors'
  (Get-Item $k).Property | Where-Object { $_ -match '^(Arrow|Help|AppStarting|Wait|Crosshair|IBeam|NWPen|No|Size.*|UpArrow|Hand|Pin|Person)$' } | ForEach-Object { Set-ItemProperty $k $_ '' }
  reg.exe import "$d\antes-cursor.reg" | Out-Null
}
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' DisabledHotkeys -ErrorAction SilentlyContinue
if (-not (Get-Process explorer -ErrorAction SilentlyContinue | Where-Object SessionId -eq $s)) { Start-Process explorer.exe }
'Pronto. Saia da conta e entre de novo.'; Start-Sleep 6
