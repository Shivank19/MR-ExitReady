@echo off
setlocal
set "ADB=C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
set "APK=%~dp0Builds\Quest\ExitReady-Compare.apk"
if not exist "%ADB%" goto missing
if not exist "%APK%" goto missing
"%ADB%" devices
echo Confirm your Quest is the only USB debugging device listed.
choice /C YN /M "Update ExitReady on that Quest"
if errorlevel 2 exit /b 1
"%ADB%" -d install -r "%APK%"
if errorlevel 1 goto failed
echo Open ExitReady from Unknown Sources on your Quest.
pause
exit /b 0
:missing
echo Could not find Unity's adb.exe or the Compare APK. Keep this file in the project folder.
pause
exit /b 1
:failed
echo Check the error above. Unlock the Quest and allow USB debugging before retrying.
pause
exit /b 1
