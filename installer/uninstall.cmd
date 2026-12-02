@echo off
if /i "%~1"=="/run" goto run
copy /y "%~f0" "%TEMP%\vinsor_uninstall.cmd" >nul
start "" "%TEMP%\vinsor_uninstall.cmd" /run
exit /b 0
:run
taskkill /im VinsorIsland.exe /f >nul 2>nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\VinsorIsland" /f >nul 2>nul
del "%USERPROFILE%\Desktop\VINSOR Island.lnk" >nul 2>nul
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\VINSOR Island.lnk" >nul 2>nul
timeout /t 2 >nul
rmdir /s /q "%LOCALAPPDATA%\Programs\VinsorIsland"
del "%~f0" >nul 2>nul
exit /b 0
