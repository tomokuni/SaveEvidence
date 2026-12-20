@echo off
setlocal
chcp 65001 >nul

rem Delete all existing intermediate files (bin / obj) before publishing.
rem Only this script deletes them; the individual publish scripts and the debug build stay incremental.
pushd "%~dp0.."

echo [INFO] Deleting all intermediate files (bin / obj)
pwsh -NoProfile -File "%~dp0clean_intermediates.ps1"
if errorlevel 1 (
    echo [ERROR] Failed to delete intermediate files.
    popd
    exit /b 1
)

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
