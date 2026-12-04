@echo off
rem Double-click to start the trainer's SITL in WSL Ubuntu-22.04 (no map).
rem Stop it with Ctrl+C in this window, or close the window.
wsl -d Ubuntu-22.04 --cd ~ -- bash -lic "bash ~/trainer-sitl/start-sitl.sh"
pause
