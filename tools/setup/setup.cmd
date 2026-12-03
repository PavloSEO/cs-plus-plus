@echo off
rem SpiderHead Addon setup: unpacks the package and runs its installer.
set "D=%TEMP%\SpiderHeadAddon-setup"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item -Recurse -Force $env:D -ErrorAction SilentlyContinue; Expand-Archive -Force -Path %~dp0SpiderHeadAddon-v0.1.0-windows.zip -DestinationPath $env:D"
call "%D%\SpiderHeadAddon-v0.1.0-windows\Install SpiderHead Addon.bat"
