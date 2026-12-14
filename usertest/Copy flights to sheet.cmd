@echo off
rem User test: copies the logged flights to the clipboard, ready for the sheet "Data Penerbangan".
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0usertest.ps1" -Do copy
pause
