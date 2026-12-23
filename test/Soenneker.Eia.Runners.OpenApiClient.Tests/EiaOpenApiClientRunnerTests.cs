using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Utils.Yaml.Registrars;
using Soenneker.Eia.Runners.OpenApiClient.Utils;

namespace Soenneker.Eia.Runners.OpenApiClient.Tests;

public sealed class EiaOpenApiClientRunnerTests
{
    [Test]
    public async Task ParsesReferenceAndBlocksContractLoss()
    {
        await using ServiceProvider services = new ServiceCollection().AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddYamlUtilAsSingleton().AddSingleton<ReferenceSource>().BuildServiceProvider();
        var source = services.GetRequiredService<ReferenceSource>();
        JsonObject spec = source.Parse("""
            openapi: 3.1.1
            servers: [{url: 'https://api.eia.gov'}]
            paths:
              /items:
                get:
                  responses:
                    '200': {description: Success}
            components:
              schemas:
                Item: {type: string}
            """);
        await Assert.That(JsonNode.DeepEquals(spec, source.Parse(spec.ToJsonString()))).IsTrue();
        ContractGuard.Validate(spec, null);
        JsonObject next = spec.DeepClone().AsObject();
        ContractGuard.Validate(next, spec);
        next["paths"] = new JsonObject { ["/other"] = JsonNode.Parse("""{"get":{"responses":{"200":{"description":"OK"}}}}""") };
        await Assert.That(() => ContractGuard.Validate(next, spec)).Throws<InvalidDataException>();
    }
}


