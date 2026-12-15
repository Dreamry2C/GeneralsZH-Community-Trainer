@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] Compiler not found: %CSC%
    exit /b 1
)

echo Compiling 绝命时刻社区版修改器.exe ...
"%CSC%" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 /utf8output ^
    /win32icon:"app.ico" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /out:"绝命时刻社区版修改器.exe" "Program.cs"

if errorlevel 1 (
    echo [ERROR] Compilation failed!
    exit /b 1
)

echo [OK] Build succeeded: "%~dp0绝命时刻社区版修改器.exe"
exit /b 0
