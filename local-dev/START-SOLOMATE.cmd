@echo off
rem Double-click to start SoloMate (backend + admin web + Flutter app).
rem First run also sets up your local database. See local-dev\README.md.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0start-all.ps1" %*
pause
