@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set OUT=dist\RiotAkakiri.exe

if not exist dist mkdir dist

echo Building %OUT% ...
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /utf8output ^
  /out:"%OUT%" ^
  /win32icon:assets\app.ico ^
  /resource:assets\app.ico,RiotAkakiri.app.ico ^
  /resource:assets\app_icon.png,RiotAkakiri.app_icon.png ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Security.dll ^
  /reference:System.Net.Http.dll ^
  /reference:System.Web.Extensions.dll ^
  /reference:System.Management.dll ^
  src\AssemblyInfo.cs ^
  src\Logger.cs ^
  src\Models.cs ^
  src\CryptoStore.cs ^
  src\RiotService.cs ^
  src\RankService.cs ^
  src\UpdateService.cs ^
  src\Theme.cs ^
  src\ModernControls.cs ^
  src\ModernMenu.cs ^
  src\ModernDialog.cs ^
  src\AddAccountForm.cs ^
  src\SettingsForm.cs ^
  src\TrayPopupForm.cs ^
  src\Program.cs

if errorlevel 1 (
  echo Build FAILED.
  exit /b 1
)

echo Build SUCCEEDED: %OUT%
dir "%OUT%"
endlocal
