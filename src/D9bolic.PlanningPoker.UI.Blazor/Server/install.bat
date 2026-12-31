sc create D9bolic.PlanningPoker.UI.Blazor.Server binPath= %~dp0D9bolic.PlanningPoker.UI.Blazor.Server.exe
sc failure D9bolic.PlanningPoker.UI.Blazor.Server actions= restart/60000/restart/60000/""/60000 reset= 86400
sc start D9bolic.PlanningPoker.UI.Blazor.Server
sc config D9bolic.PlanningPoker.UI.Blazor.Server start=auto