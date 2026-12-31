@echo off
setlocal
rem Run only the local build script. Never change the machine or user policy.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "%~dp0Source\Build.ps1"
exit /b %errorlevel%
