@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%windir%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:exe /warn:1 /out:UpdaterTests.exe /r:RobloxMultiHub.exe tests\UpdaterTests.cs
if errorlevel 1 exit /b 1
UpdaterTests.exe %*
exit /b %errorlevel%
