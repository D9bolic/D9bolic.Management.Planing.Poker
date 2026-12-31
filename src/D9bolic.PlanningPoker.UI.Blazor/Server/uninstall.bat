sc stop D9bolic.PlanningPoker.UI.Blazor.Server

REM Wait up to 30 seconds for the service to reach STOPPED state
set /a attempts=0
:wait_stop
set /a attempts+=1
if %attempts% gtr 30 goto do_delete
sc query D9bolic.PlanningPoker.UI.Blazor.Server | findstr /I "STOPPED" >NUL 2>&1
if %errorlevel% equ 0 goto do_delete
timeout /t 1 /nobreak > NUL
goto wait_stop

:do_delete
sc delete D9bolic.PlanningPoker.UI.Blazor.Server

REM Wait for the process to fully release file handles (up to 15 s)
set /a attempts=0
:wait_exit
set /a attempts+=1
if %attempts% gtr 15 goto done
tasklist /FI "IMAGENAME eq D9bolic.PlanningPoker.UI.Blazor.Server.exe" 2>NUL | findstr /I "D9bolic.PlanningPoker.UI.Blazor.Server.exe" >NUL 2>&1
if %errorlevel% neq 0 goto done
timeout /t 1 /nobreak > NUL
goto wait_exit

:done