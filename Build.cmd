@echo off
setlocal
cd /d "%~dp0"
set "compiler=%SystemRoot%/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%/Microsoft.NET/Framework/v4.0.30319/csc.exe"
"%compiler%" /nologo /target:winexe /out:D3Watch.exe /resource:ReconnectPrompt.png,Prompt.png D3Watch.cs Prompt.cs Diagnostics.cs /r:System.Management.dll /r:Microsoft.VisualBasic.dll Evidence.cs Timeline.cs Dashboard.cs Theme.cs SpeedEvents.cs /win32icon:D3Watch.ico
if errorlevel 1 exit /b 1
"%compiler%" /nologo /target:winexe /out:D3Watch-Setup.exe /resource:D3Watch.exe,D3Watch.D3Watch.exe @Armory.rsp D3WatchSetup.cs Theme.cs /win32icon:D3Watch.ico
if errorlevel 1 exit /b 1
D3Watch-Setup.exe /check
if errorlevel 1 exit /b 1
echo Build completed.
