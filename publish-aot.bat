@echo off
call "C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars64.bat"
set "PATH=%PATH%;C:\Program Files (x86)\Microsoft Visual Studio\Installer"
dotnet publish D:\User\repos\NeoDock\src\NeoDock.App\NeoDock.App.csproj -r win-x64 -c Release
