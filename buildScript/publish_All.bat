@echo off
setlocal
chcp 65001 >nul

pushd "%~dp0.."

set "FINAL_RESULT=0"

call "%~dp0publish_AvaloniaUI.bat" %*
if errorlevel 1 if "%FINAL_RESULT%"=="0" set "FINAL_RESULT=%ERRORLEVEL%"

call "%~dp0publish_MewUI.bat" %*
if errorlevel 1 if "%FINAL_RESULT%"=="0" set "FINAL_RESULT=%ERRORLEVEL%"

call "%~dp0publish_WinForms.bat" %*
if errorlevel 1 if "%FINAL_RESULT%"=="0" set "FINAL_RESULT=%ERRORLEVEL%"

call "%~dp0publish_WinUI3.bat" %*
if errorlevel 1 if "%FINAL_RESULT%"=="0" set "FINAL_RESULT=%ERRORLEVEL%"

popd
exit /b %FINAL_RESULT%
