@echo off
setlocal
chcp 65001 >nul

pushd "%~dp0.."

call "%~dp0publish_AvaloniaUI.bat" %*
if errorlevel 1 goto :fail

call "%~dp0publish_MewUI.bat" %*
if errorlevel 1 goto :fail

call "%~dp0publish_WinForms.bat" %*
if errorlevel 1 goto :fail

call "%~dp0publish_WinUI3.bat" %*
if errorlevel 1 goto :fail

popd
exit /b 0

:fail
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%
