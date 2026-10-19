@echo off
rem Finds the MSVC environment with vswhere so any Visual Studio edition/version works.
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -find VC\Auxiliary\Build\vcvars64.bat`) do set "VCVARS=%%i"
if not defined VCVARS (
    echo MSVC C++ build tools not found.
    exit /b 1
)
call "%VCVARS%"
set "PATH=%PATH%;%ProgramFiles(x86)%\Microsoft Visual Studio\Installer"
dotnet publish "%~dp0src\NeoDock.App\NeoDock.App.csproj" -r win-x64 -c Release
