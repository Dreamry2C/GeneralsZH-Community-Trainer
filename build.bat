@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] Compiler not found: %CSC%
    exit /b 1
)

set "SOURCES=Program.cs TrainerView.cs TrainerGlyph.cs Banner.cs HelpDialog.cs AobDetails.cs"
set "TARGET=%~1"
if "%TARGET%"=="" set "TARGET=all"

if not exist "release" mkdir "release"

if /i "%TARGET%"=="zh" goto :build_zh
if /i "%TARGET%"=="en" goto :build_en
if /i "%TARGET%"=="all" goto :build_all

echo Usage: build.bat [all^|zh^|en]
exit /b 1

:build_all
call :compile_zh || exit /b 1
call :compile_en || exit /b 1
echo.
echo [OK] Both release binaries are ready in "%~dp0release\"
exit /b 0

:build_zh
call :compile_zh || exit /b 1
exit /b 0

:build_en
call :compile_en || exit /b 1
exit /b 0

:compile_zh
echo Compiling release\绝命时刻社区版修改器.exe ...
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /utf8output ^
    /win32icon:"app.ico" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /out:"release\绝命时刻社区版修改器.exe" %SOURCES%
if errorlevel 1 (
    echo [ERROR] Chinese build failed!
    exit /b 1
)
echo [OK] Built "%~dp0release\绝命时刻社区版修改器.exe"
exit /b 0

:compile_en
echo Compiling release\GeneralsZH-Community-Trainer.exe ...
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /utf8output ^
    /define:LANG_EN ^
    /win32icon:"app.ico" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /out:"release\GeneralsZH-Community-Trainer.exe" %SOURCES%
if errorlevel 1 (
    echo [ERROR] English build failed!
    exit /b 1
)
echo [OK] Built "%~dp0release\GeneralsZH-Community-Trainer.exe"
exit /b 0
