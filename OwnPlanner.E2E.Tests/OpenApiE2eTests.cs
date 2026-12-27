using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using OwnPlanner.E2E.Tests.Infrastructure;

namespace OwnPlanner.E2E.Tests;

[Collection(E2eCollection.Name)]
[Trait("Category", "E2E")]
public sealed class OpenApiE2eTests
{
	[Fact]
	public async Task DevelopmentEndpoint_ExportsOpenApiDocumentWithExistingRoutes()
	{
		var ct = TestContext.Current.CancellationToken;
		await using var application = new E2eWebApplicationFactory("Development");
		await application.InitializeAsync();
		using var client = application.CreateClient();
		using var response = await client.GetAsync("/openapi/v1.json", ct);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
		var document = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!.AsObject();
		document["openapi"]!.GetValue<string>().Should().StartWith("3.");
		document["info"]!["title"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
		var paths = document["paths"]!;
		paths["/api/Auth/register"]!["post"]!["responses"]!["200"].Should().NotBeNull();
		paths["/api/planner/tasks"]!["get"]!["description"]!.GetValue<string>().Should().Contain("[TASK-COLOR-04]");
		paths["/api/planner/tasks/{id}/classification"]!["put"]!["description"]!.GetValue<string>().Should().Contain("[TASK-COLOR-03]");

		// The test server listens on a different loopback port on every run.
		document["servers"] = new JsonArray(new JsonObject { ["url"] = "/" });
		await ContractArtifacts.WriteAsync("openapi.json", document, ct);
	}
}
