@echo off
rem Compila SomTeclas.exe (C# 5, .NET Framework 4.0) nesta pasta.
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize /out:"%~dp0SomTeclas.exe" "%~dp0SomTeclas.cs"
if errorlevel 1 (
  echo Falha na compilacao.
  exit /b 1
)
echo Compilado: %~dp0SomTeclas.exe
