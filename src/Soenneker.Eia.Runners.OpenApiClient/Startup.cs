using Soenneker.Utils.File.Registrars;
using Soenneker.Utils.Directory.Registrars;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Kiota.Util.Registrars;
using Soenneker.Utils.Yaml.Registrars;
using Soenneker.Managers.Runners.Registrars;
using Soenneker.OpenApi.Fixer.Registrars;
using Soenneker.Eia.Runners.OpenApiClient.Utils;
using Soenneker.Eia.Runners.OpenApiClient.Utils.Abstract;

namespace Soenneker.Eia.Runners.OpenApiClient;

/// <summary>
/// Console type startup
/// </summary>
public static class Startup
{
    // This method gets called by the runtime. Use this method to add services to the container.
    public static void ConfigureServices(IServiceCollection services)
    {
        services.SetupIoC();
    }

    public static IServiceCollection SetupIoC(this IServiceCollection services)
    {
        services.AddHostedService<ConsoleHostedService>()
                .AddSingleton<ReferenceSource>()
                .AddFileUtilAsSingleton()
                .AddDirectoryUtilAsSingleton()
                .AddSingleton<IFileOperationsUtil, FileOperationsUtil>()
                .AddRunnersManagerAsSingleton()
                .AddOpenApiFixerAsSingleton()
                .AddYamlUtilAsSingleton()
                .AddKiotaUtilAsSingleton();

        return services;
    }
}
