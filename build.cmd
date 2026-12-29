@echo off
rem Builds with the C# compiler that ships with Windows. Close SampCheck first.
rem package.ps1 passes one more source file, holding the full version.
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize+ /platform:x64 /target:winexe "/win32icon:%~dp0src\SampCheck.ico" "/win32manifest:%~dp0src\app.manifest" "/out:%~dp0SampCheck.exe" "%~dp0src\*.cs" %*
if errorlevel 1 (echo Build failed & exit /b 1)
echo Built %~dp0SampCheck.exe
