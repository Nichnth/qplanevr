@echo off
rem Practice: same steps as "Copy flights to sheet.cmd", with made-up flights from the dummy folder.
echo DUMMY DATA for practice. Clear it from the sheet before the real test.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0usertest.ps1" -Do copy -Runs "%~dp0dummy\runs"
pause
