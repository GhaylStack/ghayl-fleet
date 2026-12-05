@echo off
setlocal EnableExtensions DisableDelayedExpansion
rem Uses a one-process execution-policy override only for this shipped script.
rem No system policy, credentials or Docker volumes are changed by this wrapper.
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0run-local.ps1" %*
exit /b %ERRORLEVEL%
