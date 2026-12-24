@echo off
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /win32manifest:"%~dp0Bolinhas.manifest" /r:System.Drawing.dll /out:"%~dp0Bolinhas.exe" "%~dp0Bolinhas.cs"
if errorlevel 1 (echo FALHA na compilacao) else (echo Compilado: "%~dp0Bolinhas.exe")
