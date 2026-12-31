using D9bolic.Generator.Configuration.Sources.AppSettings;

namespace D9bolic.PlanningPoker.API.Configuration;

public interface IConfigProvider
{
    [AppSetting("ConnectionStrings.DefaultConnection")]
    string ConnectionString { get; }
}
