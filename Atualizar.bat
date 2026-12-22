@echo off
title Zika 99z Updater
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Updater.ps1"
