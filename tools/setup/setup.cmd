@echo off
rem SpiderHead Addon setup: unpacks the package and runs its installer. @ZIP@ is the package zip, set by make-setup.ps1 from Plugin.Version.
set "D=%TEMP%\SpiderHeadAddon-setup"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item -Recurse -Force $env:D -ErrorAction SilentlyContinue; Expand-Archive -Force -Path %~dp0@ZIP@ -DestinationPath $env:D"
call "%D%\@NAME@\Install SpiderHead Addon.bat"
