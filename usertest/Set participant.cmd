@echo off
rem User test: choose who flies next (runs\participant.txt). Do this on the home page, before the pre-test.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0usertest.ps1" -Do set
pause
