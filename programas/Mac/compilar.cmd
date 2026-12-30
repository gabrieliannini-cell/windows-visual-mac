@echo off
set "NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
"%NET%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:"%~dp0Mac.manifest" /lib:"%NET%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"%~dp0Mac.exe" "%~dp0Mac.cs" "%~dp0Dock.cs" "%~dp0Barra.cs"
if errorlevel 1 (echo FALHA na compilacao & exit /b 1) else (echo Compilado: "%~dp0Mac.exe")
