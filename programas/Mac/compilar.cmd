@echo off
set "NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
set "WINMD=%SystemRoot%\System32\WinMetadata"
"%NET%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:"%~dp0Mac.manifest" /lib:"%NET%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.Runtime.dll /r:"%WINMD%\Windows.Foundation.winmd" /r:"%WINMD%\Windows.Devices.winmd" /r:"%WINMD%\Windows.Media.winmd" /r:"%WINMD%\Windows.Storage.winmd" /out:"%~dp0Mac.exe" /res:"%~dp0fontes\InterMac-Regular.ttf",InterMac-Regular.ttf /res:"%~dp0fontes\InterMac-Medium.ttf",InterMac-Medium.ttf /res:"%~dp0fontes\InterMac-SemiBold.ttf",InterMac-SemiBold.ttf /res:"%~dp0fontes\InterMac-Bold.ttf",InterMac-Bold.ttf "%~dp0*.cs"
if errorlevel 1 (echo FALHA na compilacao & exit /b 1) else (echo Compilado: "%~dp0Mac.exe")
