@echo off
setlocal
cd /d "%~dp0"
node desktop/armory/catalog.cjs
if errorlevel 1 exit /b 1
set "compiler=%SystemRoot%/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%/Microsoft.NET/Framework/v4.0.30319/csc.exe"
"%compiler%" /nologo /target:winexe /optimize+ /out:D3Watch.exe /resource:monitor/ReconnectPrompt.png,Prompt.png /resource:desktop/GearIcons.png,GearIcons.png /resource:desktop/Hunter.png,Hunter.png /resource:desktop/Heroes.png,Heroes.png /resource:obj/Armory.json,Armory.json /r:System.Runtime.Serialization.dll desktop/armory/*.cs desktop/Program.cs keyhelper/Profiles.cs keyhelper/KeyEngine.cs keyhelper/GameInput.cs keyhelper/OverlayLink.cs keyhelper/HelperForm.cs desktop/GearOverlay.cs desktop/GearCard.cs desktop/Armory.cs monitor/D3Watch.cs monitor/Prompt.cs monitor/Diagnostics.cs /r:System.Management.dll /r:Microsoft.VisualBasic.dll monitor/Evidence.cs monitor/Timeline.cs monitor/Dashboard.cs desktop/Theme.cs monitor/SpeedEvents.cs /win32icon:desktop/D3Watch.ico
if errorlevel 1 exit /b 1
"%compiler%" /nologo /target:winexe /optimize+ /out:D3Tools-Setup.exe /resource:D3Watch.exe,D3Watch.D3Watch.exe desktop/Armory.cs setup/D3WatchSetup.cs desktop/Theme.cs /win32icon:desktop/D3Watch.ico
if errorlevel 1 exit /b 1
D3Tools-Setup.exe /check
if errorlevel 1 exit /b 1
echo Build completed.
