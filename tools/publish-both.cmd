@echo off
rem ASCII ONLY in this file: cmd.exe reads .cmd in the OEM codepage, so UTF-8 comments
rem get mangled and swallow the lines after them (verified the hard way).
rem Chinese explanation lives in the two .pubxml files next to the Cli project.
rem
rem Builds the set you copy to a site machine:
rem   publish\WinShutter.exe        bitness launcher (net48, no runtime install needed)
rem   publish\x86\WinShutter.exe    self-contained x86   (reads 32-bit targets)
rem   publish\x64\WinShutter.exe    self-contained x64   (reads 64-bit targets)
rem Usage on site stays the same:  WinShutter.exe --name <proc> --values --ui
setlocal
set ROOT=%~dp0..

dotnet publish "%ROOT%\src\WinShutter.Cli\WinShutter.Cli.csproj" -c Release -f net10.0-windows -p:PublishProfile=win-x86 || exit /b 1
dotnet publish "%ROOT%\src\WinShutter.Cli\WinShutter.Cli.csproj" -c Release -f net10.0-windows -p:PublishProfile=win-x64 || exit /b 1
dotnet build   "%ROOT%\src\WinShutter.Launcher\WinShutter.Launcher.csproj" -c Release || exit /b 1

copy /Y "%ROOT%\src\WinShutter.Launcher\bin\Release\net48\WinShutter.exe" "%ROOT%\publish\WinShutter.exe" >nul || exit /b 1
echo ready: %ROOT%\publish\  (launcher + x86\ + x64\; launcher looks for those two subdirs next to itself)
endlocal
