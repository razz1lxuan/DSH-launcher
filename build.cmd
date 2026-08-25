@echo off
rem Rebuild dsh-launcher.exe from dsh-launcher.cs
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] csc.exe not found
    exit /b 1
)
"%CSC%" /nologo /target:winexe /win32icon:deepseek-icon-light.ico ^
  /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\System.Windows.Forms.dll" ^
  /r:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\System.Drawing.dll" ^
  /out:dsh-launcher.exe dsh-launcher.cs
echo Build exit code: %ERRORLEVEL%
endlocal
