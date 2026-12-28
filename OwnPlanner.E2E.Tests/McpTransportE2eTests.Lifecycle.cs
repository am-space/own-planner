using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OwnPlanner.Web.Server.Services;

namespace OwnPlanner.E2E.Tests;

public sealed partial class McpTransportE2eTests
{
	/// <summary>Calls a tool as one user and returns the raw answer, including an error the channel reports itself.</summary>
	private delegate Task<(bool Failed, string Text)> ToolCall(string tool, Dictionary<string, object?> args);

	// TASK-LIFE-03, TASK-LIFE-09
	[Fact]
	public async Task Http_RejectsInvalidCreation_AndKeepsTasksPrivate()
	{
		using var timeout = CancelAfter(60);
		using var httpA = CreateHttpClient();
		using var httpB = CreateHttpClient();
		await using var transportA = CreateHttpTransport((await RegisterWithTokenAsync(httpA, timeout.Token)).Token);
		await using var transportB = CreateHttpTransport((await RegisterWithTokenAsync(httpB, timeout.Token)).Token);
		await using var owner = await McpClient.CreateAsync(transportA, cancellationToken: timeout.Token);
		await using var stranger = await McpClient.CreateAsync(transportB, cancellationToken: timeout.Token);

		await AssertCreationAndIsolationAsync(Through(owner, timeout.Token), Through(stranger, timeout.Token));
	}

	// TASK-LIFE-03, TASK-LIFE-09
	[Fact]
	public async Task Stdio_RejectsInvalidCreation_AndKeepsTasksPrivate()
	{
		using var timeout = CancelAfter(90);
		var root = Path.Combine(Path.GetTempPath(), "ownplanner-mcp-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		try
		{
			await using var owner = await McpClient.CreateAsync(CreateStdioTransport(root, "user-a"), cancellationToken: timeout.Token);
			await using var stranger = await McpClient.CreateAsync(CreateStdioTransport(root, "user-b"), cancellationToken: timeout.Token);

			await AssertCreationAndIsolationAsync(Through(owner, timeout.Token), Through(stranger, timeout.Token));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}

	// TASK-LIFE-03, TASK-LIFE-09
	[Fact]
	public async Task InProcess_RejectsInvalidCreation_AndKeepsTasksPrivate()
	{
		using var timeout = CancelAfter(60);
		using var httpA = CreateHttpClient();
		using var httpB = CreateHttpClient();
		await using var owner = CreateDirect((await RegisterWithTokenAsync(httpA, timeout.Token)).UserId);
		await using var stranger = CreateDirect((await RegisterWithTokenAsync(httpB, timeout.Token)).UserId);

		await AssertCreationAndIsolationAsync(Through(owner), Through(stranger));

		DirectToolMcpAdapter CreateDirect(Guid userId) => ActivatorUtilities.CreateInstance<DirectToolMcpAdapter>(
			application.Services, Guid.NewGuid().ToString(), userId.ToString());
		ToolCall Through(DirectToolMcpAdapter adapter) => async (tool, args) =>
		{
			try { return Answer(await adapter.CallToolAsync(tool, args, timeout.Token)); }
			catch (ArgumentException exception) { return (true, exception.Message); }
		};
	}

	private static async Task AssertCreationAndIsolationAsync(ToolCall owner, ToolCall stranger)
	{
		var contextId = await CreatedIdAsync(owner, "context_create", new() { ["name"] = "Private", ["type"] = "Area" });
		var listId = await CreatedIdAsync(owner, "tasklist_create", new() { ["title"] = "Private", ["contextId"] = contextId });
		var taskId = await CreatedIdAsync(owner, "taskitem_create", new()
		{
			["title"] = "Private", ["taskListId"] = listId, ["description"] = "Private details", ["dueAt"] = "2026-10-05",
		});
		(await owner("taskitem_complete", new() { ["id"] = taskId })).Failed.Should().BeFalse();
		var before = await owner("taskitem_get", new() { ["id"] = taskId });
		before.Failed.Should().BeFalse();

		foreach (var title in new[] { "", "   " })
			(await owner("taskitem_create", new() { ["title"] = title, ["taskListId"] = listId })).Failed.Should().BeTrue();
		await AssertSameAsMissingAsync("taskitem_create", "taskListId", listId, new() { ["title"] = "Intruder" });
		(await CountAsync(owner)).Should().Be(1);

		await AssertSameAsMissingAsync("taskitem_get", "id", taskId, []);
		await AssertSameAsMissingAsync("taskitem_update", "id", taskId, new() { ["title"] = "Intruder" });
		await AssertSameAsMissingAsync("taskitem_update", "id", taskId, new() { ["dueAt"] = "2026-11-02" });
		await AssertSameAsMissingAsync("taskitem_set_focus_date", "id", taskId, new() { ["focusDate"] = "2026-11-02" });
		await AssertSameAsMissingAsync("taskitem_set_important", "id", taskId, new() { ["isImportant"] = true });
		await AssertSameAsMissingAsync("taskitem_complete", "id", taskId, []);
		await AssertSameAsMissingAsync("taskitem_reopen", "id", taskId, []);
		(await CountAsync(stranger)).Should().Be(0);
		(await owner("taskitem_get", new() { ["id"] = taskId })).Should().Be(before);

		async Task AssertSameAsMissingAsync(string tool, string idName, Guid foreignId, Dictionary<string, object?> args)
		{
			var foreign = await RejectedAsync(foreignId);
			foreign.Should().Be(await RejectedAsync(Guid.NewGuid()), "{0} must not reveal that the record exists", tool);

			async Task<string> RejectedAsync(Guid id)
			{
				var (failed, text) = await stranger(tool, new(args) { [idName] = id });
				failed.Should().BeTrue("{0} must reject an ID outside the user's data", tool);
				Regex.Matches(text, "[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}").Select(x => Guid.Parse(x.Value))
					.Should().OnlyContain(x => x == id, "{0} may repeat only the requested ID", tool);
				return text.Replace(id.ToString(), "<id>", StringComparison.OrdinalIgnoreCase);
			}
		}
	}

	private static async Task<Guid> CreatedIdAsync(ToolCall call, string tool, Dictionary<string, object?> args)
	{
		var (failed, text) = await call(tool, args);
		failed.Should().BeFalse(text);
		using var document = JsonDocument.Parse(text);
		return document.RootElement.GetProperty("id").GetGuid();
	}

	private static async Task<int> CountAsync(ToolCall call)
	{
		using var document = JsonDocument.Parse((await call("taskitem_list_items", new() { ["includeCompleted"] = true })).Text);
		return document.RootElement.GetProperty("totalCount").GetInt32();
	}

	private static ToolCall Through(McpClient client, CancellationToken ct) => async (tool, args) =>
	{
		var result = await client.CallToolAsync(tool, args, cancellationToken: ct);
		var text = result.Content.OfType<TextContentBlock>().Single().Text;
		return result.IsError == true ? (true, text) : Answer(text);
	};

	private static (bool Failed, string Text) Answer(string json)
	{
		using var document = JsonDocument.Parse(json);
		return (document.RootElement.TryGetProperty("error", out _), json);
	}

	private static CancellationTokenSource CancelAfter(int seconds)
	{
		var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		source.CancelAfter(TimeSpan.FromSeconds(seconds));
		return source;
	}
}
