@echo off
REM Builds the sci-fi barrier in Can_Em_All.unity using the Unity CLI (batch mode).
REM Close the Unity Editor for this project before running.
setlocal
set "VER=6000.3.18f1"
set "PROJ=%~dp0.."
set "LOG=%PROJ%\Logs\SciFiBarrier_build.log"

set "UNITY=%ProgramFiles%\Unity\Hub\Editor\%VER%\Editor\Unity.exe"
if not exist "%UNITY%" set "UNITY=C:\Program Files\Unity\Hub\Editor\%VER%\Editor\Unity.exe"
if not exist "%UNITY%" set "UNITY=D:\Program Files\Unity\Hub\Editor\%VER%\Editor\Unity.exe"
if not exist "%UNITY%" set "UNITY=D:\Unity\Hub\Editor\%VER%\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo Unity %VER% not found. Edit the UNITY path at the top of this file.
  pause
  exit /b 1
)

echo Using: "%UNITY%"
echo Building barrier... (this can take a few minutes)
"%UNITY%" -batchmode -quit -projectPath "%PROJ%" -executeMethod CanEmAll.Editor.SciFiBarrierSetup.BuildFromCLI -logFile "%LOG%"
set "CODE=%ERRORLEVEL%"

echo.
findstr /C:"[SciFiBarrier]" "%LOG%"
findstr /C:"error CS" "%LOG%"
if "%CODE%"=="0" (echo DONE - exit code 0) else (echo FAILED - exit code %CODE%. See Logs\SciFiBarrier_build.log)
pause
exit /b %CODE%
