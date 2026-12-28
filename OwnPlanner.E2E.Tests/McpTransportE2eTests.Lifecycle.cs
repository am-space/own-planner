using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OwnPlanner.Domain;
using OwnPlanner.Web.Server.Services;

namespace OwnPlanner.E2E.Tests;

public sealed partial class McpTransportE2eTests
{
	/// <summary>Calls a tool as one user and returns the raw answer, including an error the channel reports itself.</summary>
	private delegate Task<(bool Failed, string Text)> ToolCall(string tool, Dictionary<string, object?> args);

	// TASK-LIFE-03, TASK-LIFE-09, TASK-LIFE-10, TASK-LIFE-11, TASK-LIFE-12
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

	// TASK-LIFE-03, TASK-LIFE-09, TASK-LIFE-10, TASK-LIFE-11, TASK-LIFE-12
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

	// TASK-LIFE-03, TASK-LIFE-09, TASK-LIFE-10, TASK-LIFE-11, TASK-LIFE-12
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

		await AssertCreationDeadlinesAsync(owner, listId);
		await AssertDeadlineKindsAsync(owner, listId);
		var archivedListId = await AssertArchivedListAsync(owner, contextId, listId);
		var ownerCount = await CountAsync(owner);
		await AssertSameAsMissingAsync("taskitem_create", "taskListId", archivedListId, new() { ["title"] = "Intruder" });
		(await CountAsync(owner)).Should().Be(ownerCount);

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

	private static async Task AssertCreationDeadlinesAsync(ToolCall call, Guid listId)
	{
		var initial = await CountAsync(call);
		var request = new Dictionary<string, object?> { ["title"] = "Deadline", ["taskListId"] = listId };
		foreach (var invalid in new[] { "invalid", "2026-02-30", "   " })
		{
			var (failed, text) = await call("taskitem_create", new(request) { ["dueAt"] = invalid });
			failed.Should().BeTrue("{0} is not a deadline", invalid);
			using var error = JsonDocument.Parse(text);
			error.RootElement.GetProperty("error").GetString().Should().Be("Invalid date format for dueAt");
		}
		(await CountAsync(call)).Should().Be(initial, "a rejected request creates nothing");

		// The first valid request also corrects the rejected ones: it must add exactly one task.
		var expected = initial;
		foreach (var (dueAt, saved) in new (object? DueAt, string? Saved)[]
		{
			("2026-10-01T00:30:00+02:00", "2026-09-30T22:30:00"), ("2026-11-02", "2026-11-02T00:00:00"), ("", null), (null, null),
		})
			await CreateAsync(new(request) { ["dueAt"] = dueAt }, saved);
		await CreateAsync(request, null);

		async Task CreateAsync(Dictionary<string, object?> args, string? saved)
		{
			var id = await CreatedIdAsync(call, "taskitem_create", args);
			(await CountAsync(call)).Should().Be(++expected);
			using var task = JsonDocument.Parse((await call("taskitem_get", new() { ["id"] = id })).Text);
			task.RootElement.GetProperty("dueAt").GetString().Should().Be(saved);
		}
	}

	private static async Task AssertDeadlineKindsAsync(ToolCall call, Guid listId)
	{
		foreach (var (input, dateOnly) in new[] { ("2026-10-05", true), ("2026-10-05T00:00:00Z", false), ("2026-10-05T00:00", false),
			("2026-10-05T 00:00", false), ("2026/10/05T00:00", false) })
		{
			var created = await CreatedIdAsync(call, "taskitem_create", new() { ["title"] = "Kind", ["taskListId"] = listId, ["dueAt"] = input });
			await AssertDeadlineAsync(created, "2026-10-05T00:00:00", dateOnly);
		}

		var id = await CreatedIdAsync(call, "taskitem_create", new() { ["title"] = "Kind", ["taskListId"] = listId, ["dueAt"] = "2026-10-05" });
		foreach (var (change, saved, dateOnly) in new (Dictionary<string, object?> Change, string? Saved, bool DateOnly)[]
		{
			(new() { ["title"] = "Renamed" }, "2026-10-05T00:00:00", true),
			(new() { ["dueAt"] = "2026-10-05T00:00:00Z" }, "2026-10-05T00:00:00", false),
			(new() { ["dueAt"] = "2026-10-06" }, "2026-10-06T00:00:00", true),
			(new() { ["dueAt"] = "2026-10-05T08:30:00" }, "2026-10-05T08:30:00", false),
			(new() { ["dueAt"] = "2026-10-06" }, "2026-10-06T00:00:00", true),
			(new() { ["dueAt"] = "2026-10-05T 00:00" }, "2026-10-05T00:00:00", false),
			(new() { ["dueAt"] = "2026-10-06" }, "2026-10-06T00:00:00", true),
			(new() { ["clearDueAt"] = true }, null, false),
		})
		{
			var (failed, text) = await call("taskitem_update", new(change) { ["id"] = id });
			failed.Should().BeFalse(text);
			await AssertDeadlineAsync(id, saved, dateOnly);
		}

		async Task AssertDeadlineAsync(Guid taskId, string? saved, bool dateOnly)
		{
			using var task = JsonDocument.Parse((await call("taskitem_get", new() { ["id"] = taskId })).Text);
			task.RootElement.GetProperty("dueAt").GetString().Should().Be(saved);
			task.RootElement.GetProperty("dueAtIsDateOnly").GetBoolean().Should().Be(dateOnly);
		}
	}

	/// <summary>Returns the ID of a list that is archived again at the end.</summary>
	private static async Task<Guid> AssertArchivedListAsync(ToolCall call, Guid contextId, Guid activeListId)
	{
		var listId = await CreatedIdAsync(call, "tasklist_create", new() { ["title"] = "Archived", ["contextId"] = contextId });
		var taskId = await CreatedIdAsync(call, "taskitem_create", new()
		{
			["title"] = "Existing", ["taskListId"] = listId, ["description"] = "Details", ["dueAt"] = "2026-10-05",
		});
		var before = await call("taskitem_get", new() { ["id"] = taskId });
		await SucceedsAsync("tasklist_archive", new() { ["id"] = listId });
		(await call("taskitem_get", new() { ["id"] = taskId })).Should().Be(before);

		var initial = await CountAsync(call);
		var request = new Dictionary<string, object?> { ["title"] = "New task", ["taskListId"] = listId };
		var (failed, text) = await call("taskitem_create", request);
		failed.Should().BeTrue("an archived list accepts no new tasks");
		using (var error = JsonDocument.Parse(text))
			error.RootElement.GetProperty("error").GetString().Should().Be($"TaskList {listId} is archived");
		(await CountAsync(call)).Should().Be(initial);
		(await ReadAsync("tasklist_get", listId)).GetProperty("isArchived").GetBoolean().Should().BeTrue();

		foreach (var available in new[] { WellKnownIds.InboxTaskList, activeListId })
		{
			var id = await CreatedIdAsync(call, "taskitem_create", new(request) { ["taskListId"] = available });
			(await ReadAsync("taskitem_get", id)).GetProperty("taskListId").GetGuid().Should().Be(available);
		}

		await SucceedsAsync("taskitem_update", new() { ["id"] = taskId, ["title"] = "Renamed" });
		await SucceedsAsync("taskitem_complete", new() { ["id"] = taskId });
		var changed = await ReadAsync("taskitem_get", taskId);
		changed.GetProperty("title").GetString().Should().Be("Renamed");
		changed.GetProperty("isCompleted").GetBoolean().Should().BeTrue();
		changed.GetProperty("taskListId").GetGuid().Should().Be(listId);

		await SucceedsAsync("tasklist_unarchive", new() { ["id"] = listId });
		var createdId = await CreatedIdAsync(call, "taskitem_create", request);
		(await ReadAsync("taskitem_get", createdId)).GetProperty("taskListId").GetGuid().Should().Be(listId);
		(await CountAsync(call, listId)).Should().Be(2, "the list holds its earlier task and exactly one new task");
		await SucceedsAsync("tasklist_archive", new() { ["id"] = listId });
		return listId;

		async Task SucceedsAsync(string tool, Dictionary<string, object?> args)
		{
			var result = await call(tool, args);
			result.Failed.Should().BeFalse(result.Text);
		}

		async Task<JsonElement> ReadAsync(string tool, Guid id)
		{
			using var document = JsonDocument.Parse((await call(tool, new() { ["id"] = id })).Text);
			return document.RootElement.Clone();
		}
	}

	private static async Task<Guid> CreatedIdAsync(ToolCall call, string tool, Dictionary<string, object?> args)
	{
		var (failed, text) = await call(tool, args);
		failed.Should().BeFalse(text);
		using var document = JsonDocument.Parse(text);
		return document.RootElement.GetProperty("id").GetGuid();
	}

	private static async Task<int> CountAsync(ToolCall call, Guid? listId = null)
	{
		using var document = JsonDocument.Parse((await call("taskitem_list_items", new() { ["includeCompleted"] = true, ["taskListId"] = listId })).Text);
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
