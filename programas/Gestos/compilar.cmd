@echo off
rem Compila Gestos.exe (C# 5, .NET Framework 4.0) nesta pasta.
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /out:"%~dp0Gestos.exe" "%~dp0Gestos.cs"
if errorlevel 1 (
  echo Falha na compilacao.
  exit /b 1
)
echo Compilado: %~dp0Gestos.exe
