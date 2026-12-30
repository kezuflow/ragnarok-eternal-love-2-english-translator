@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo .NET Framework 4.x compiler not found.
  exit /b 1
)
if not exist dist mkdir dist
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /win32manifest:src\app.manifest /out:dist\RagnarokEnglishPatcher.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /resource:data\english.tsv,english.tsv src\RagnarokEnglishPatcher.cs src\GameText.cs
if errorlevel 1 exit /b 1
echo Built dist\RagnarokEnglishPatcher.exe