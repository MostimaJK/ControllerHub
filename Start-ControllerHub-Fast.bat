@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "app=src\ControllerFusion.App\bin\x64\Release\net10.0-windows10.0.19041.0\ControllerHub.dll"
set "runtime=artifacts\toolchains\dotnet10\dotnet.exe"
if not exist "%app%" goto build
if not exist "%runtime%" goto build
"%runtime%" "%app%" --webview %*
set "result=%errorlevel%"
popd
exit /b %result%
:build
popd
call "%~dp0Start-ControllerHub-WebView2.bat" %*
exit /b %errorlevel%
