@echo off
setlocal
set "TARGET=%LOCALAPPDATA%\Programs\VinsorIsland"
if not exist "%TARGET%" mkdir "%TARGET%"
copy /y "%~dp0VinsorIsland.exe" "%TARGET%\VinsorIsland.exe" >nul
copy /y "%~dp0uninstall.cmd" "%TARGET%\uninstall.cmd" >nul
powershell -NoProfile -ExecutionPolicy Bypass -Command "$s=New-Object -ComObject WScript.Shell; $q=[char]34; $exe='%TARGET%\VinsorIsland.exe'; $l=$s.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'VINSOR Island.lnk')); $l.TargetPath=$exe; $l.WorkingDirectory='%TARGET%'; $l.IconLocation=$exe+',0'; $l.Save(); $m=$s.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'VINSOR Island.lnk')); $m.TargetPath=$exe; $m.WorkingDirectory='%TARGET%'; $m.IconLocation=$exe+',0'; $m.Save(); $u='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VinsorIsland'; if (Test-Path $u) { Remove-Item $u -Recurse -Force }; New-Item -Path $u -Force | Out-Null; Set-ItemProperty -Path $u -Name DisplayName -Value 'VINSOR Island'; Set-ItemProperty -Path $u -Name DisplayVersion -Value '1.0.0'; Set-ItemProperty -Path $u -Name Publisher -Value 'VINSOR'; Set-ItemProperty -Path $u -Name DisplayIcon -Value $exe; Set-ItemProperty -Path $u -Name UninstallString -Value ($q+'%TARGET%\uninstall.cmd'+$q); Start-Process $exe"
exit /b 0
