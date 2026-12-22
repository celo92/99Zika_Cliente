@echo off
setlocal
cd /d "%~dp0"
title Compilar Zika 99z Launcher

set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo .NET Framework 4 nao encontrado em %CSC%
  pause
  exit /b 1
)

if not exist "Zika 99z Game.exe" (
  echo Falta o arquivo "Zika 99z Game.exe" nesta pasta.
  echo Renomeie o exe ORIGINAL do jogo para: Zika 99z Game.exe
  echo e rode este arquivo de novo.
  pause
  exit /b 1
)

echo Extraindo icone do jogo...
powershell -NoProfile -ExecutionPolicy Bypass -Command "try { Add-Type -AssemblyName System.Drawing; $i=[System.Drawing.Icon]::ExtractAssociatedIcon((Join-Path (Get-Location) 'Zika 99z Game.exe')); $f=[IO.File]::Create((Join-Path (Get-Location) 'icon.ico')); $i.Save($f); $f.Close() } catch { Write-Host 'Sem icone.' }"

set "ICON="
if exist "icon.ico" set "ICON=/win32icon:icon.ico"

echo Compilando...
"%CSC%" /nologo /target:winexe /optimize+ %ICON% /out:"Zika 99z.exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll Launcher.cs
if errorlevel 1 (
  echo.
  echo ERRO ao compilar. Se o Zika 99z.exe estiver aberto, feche e tente de novo.
  pause
  exit /b 1
)

echo.
echo Pronto: "Zika 99z.exe" gerado (e o launcher). O jogo real e o "Zika 99z Game.exe".
pause
