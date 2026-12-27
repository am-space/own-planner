using System.Text.Json;
using System.Text.Json.Nodes;

namespace OwnPlanner.E2E.Tests.Infrastructure;

internal static class ContractArtifacts
{
	private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

	internal static Task WriteAsync(string fileName, JsonNode document, CancellationToken ct)
	{
		var directory = Directory.CreateDirectory(Path.Combine(
			E2eWebApplicationFactory.FindRepositoryRoot(), "TestResults", "Contracts"));
		return File.WriteAllTextAsync(Path.Combine(directory.FullName, fileName), document.ToJsonString(Options) + "\n", ct);
	}
}
