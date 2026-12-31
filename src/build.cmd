@echo off
setlocal
cd /d "%~dp0"
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "meta=%WINDIR%\System32\WinMetadata"
set "refs=/r:System.Management.dll /r:System.Runtime.Serialization.dll /r:%meta%\Windows.Foundation.winmd /r:%meta%\Windows.Devices.winmd /r:%meta%\Windows.UI.winmd /r:%meta%\Windows.Media.winmd /r:%meta%\Windows.Storage.winmd"
for %%i in (System.Runtime System.Runtime.InteropServices.WindowsRuntime System.Runtime.WindowsRuntime) do call :reference %%i
if errorlevel 1 exit /b 1
if /I "%~1"=="test" goto test
"%compiler%" /nologo /target:winexe /platform:x64 /define:FAN_ONLY /optimize+ /codepage:65001 /out:FanHelper.exe GccFans.cs Language.cs
if errorlevel 1 exit /b 1
cd Lighting
"%compiler%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:PowerMenuLights.exe %refs% Agent.cs ..\Lamps.cs ..\Language.cs
if errorlevel 1 exit /b 1
"%compiler%" /nologo /codepage:65001 /out:Pack.exe /r:System.Drawing.dll Pack.cs
if errorlevel 1 exit /b 1
Pack.exe
if errorlevel 1 exit /b 1
cd ..
"%compiler%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:PowerMenu.ico /resource:FanHelper.exe,FanHelper.exe /out:PowerMenu.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll %refs% /resource:Lighting\PowerMenuLighting.msix,PowerMenuLighting.msix *.cs
exit /b %errorlevel%
:test
if not exist ..\local mkdir ..\local
"%compiler%" /nologo /target:exe /define:UI_TEST /main:PowerMenu.Tests /platform:x64 /codepage:65001 /win32icon:PowerMenu.ico /out:..\local\Tests.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll %refs% *.cs ..\tests\*.cs
if errorlevel 1 exit /b 1
cd ..
local\Tests.exe ru
if errorlevel 1 exit /b 1
local\Tests.exe en
exit /b %errorlevel%
:reference
for /d %%d in ("%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\%1\v4*") do set "refs=%refs% /r:%%d\%1.dll"
exit /b 0
