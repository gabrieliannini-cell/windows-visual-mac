@echo off
rem Compila ThinkPad.exe (C# 5, .NET Framework 4.0) nesta pasta.
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:x64 /optimize /out:"%~dp0ThinkPad.exe" "%~dp0ThinkPad.cs"
if errorlevel 1 (
  echo Falha na compilacao.
  exit /b 1
)
echo Compilado: %~dp0ThinkPad.exe
