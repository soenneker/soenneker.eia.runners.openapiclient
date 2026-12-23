using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Eia.Runners.OpenApiClient.Utils.Abstract;

/// <summary>Regenerates the Eia client from the official reference.</summary>
public interface IFileOperationsUtil
{
    /// <summary>Validates the reference and builds changed contracts before publishing.</summary>
    ValueTask Process(CancellationToken cancellationToken = default);
}
