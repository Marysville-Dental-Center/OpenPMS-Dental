@echo off
rem Connects this computer with the practice's OpenPMS API server. Right-click, "Run as administrator".
rem connect.cmd /silent does not wait for a key at its end (a start-up script). Its exit codes are in Connect-Workstation.ps1.
rem connect.cmd /other   also when this computer is connected with another practice's server.
rem connect.cmd /look    changes nothing and says what would stand in the way here. It needs no administrator.
rem connect.cmd /back    puts back the version before 1.0 that was replaced here, and its connection to the old database. Run it in a command window of an administrator.
rem Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
setlocal
set other=
set look=
set back=
set silent=
for %%a in (%*) do (
	if /i "%%~a"=="/other" set other=-Other
	if /i "%%~a"=="/look" set look=-Look
	if /i "%%~a"=="/back" set back=-Back
	if /i "%%~a"=="/silent" set silent=1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%~dp0Connect-Workstation.ps1" %other% %look% %back%
set code=%errorlevel%
if not defined silent pause
exit /b %code%
