@echo off
rem Castle Story++ setup: unpacks the package and runs its installer. @ZIP@ is the package zip, set by make-setup.ps1 from Plugin.Version.
set "D=%TEMP%\CastleStoryPlusPlus-setup"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item -Recurse -Force $env:D -ErrorAction SilentlyContinue; Expand-Archive -Force -Path %~dp0@ZIP@ -DestinationPath $env:D"
call "%D%\@NAME@\Install CastleStoryPlusPlus.bat"
