using System.Text.Json;
using FluentAssertions;
using Microsoft.Playwright;

namespace OwnPlanner.E2E.Tests;

public sealed partial class PlannerWorkspaceE2eTests
{
	// TASK-LIFE-01, TASK-LIFE-02
	[Fact]
	public async Task TaskCreatedThroughMcp_AppearsInTasks_AndItsCardFollowsTheCompletion()
	{
		var ct = TestContext.Current.CancellationToken;
		await RegisterAsync(Page, CreateUser());
		await using var mcp = await ConnectMcpAsync(Page, ct);
		var suffix = Guid.NewGuid().ToString("N");
		var title = $"Renew the domain {suffix}";
		const string description = "Ask for an invoice";
		var goalId = (await CallHttpMcpAsync(mcp, "goal_create", Goal("Keep the site"), ct)).GetProperty("id").GetGuid();

		var minimal = await CreateAndReadAsync(NewTask($"Minimal {suffix}", null, null));
		minimal.GetProperty("isCompleted").GetBoolean().Should().BeFalse();
		minimal.GetProperty("isImportant").GetBoolean().Should().BeFalse();
		foreach (var name in new[] { "description", "dueAt", "focusAt", "goalId", "completedAt" })
			(minimal.TryGetProperty(name, out var value) ? value.ValueKind : JsonValueKind.Null).Should().Be(JsonValueKind.Null, name);

		var full = await CreateAndReadAsync(new(NewTask($"  {title}  ", null, goalId))
		{
			["description"] = $"  {description}  ", ["dueAt"] = "2026-10-05",
		});
		full.GetProperty("title").GetString().Should().Be(title);
		full.GetProperty("description").GetString().Should().Be(description);
		full.GetProperty("dueAt").GetDateTime().Should().Be(new DateTime(2026, 10, 5));
		full.GetProperty("goalId").GetGuid().Should().Be(goalId);

		await OpenCardAsync("Open");
		await Expect(Inspector.GetByText(description, new() { Exact = true })).ToBeVisibleAsync();
		await Expect(Detail(Inspector, "Task list")).ToHaveTextAsync("Inbox");

		await CallHttpMcpAsync(mcp, "taskitem_complete", new() { ["id"] = full.GetProperty("id").GetGuid() }, ct);
		await OpenCardAsync("Completed");

		async Task<JsonElement> CreateAndReadAsync(Dictionary<string, object?> args)
		{
			var id = (await CallHttpMcpAsync(mcp, "taskitem_create", args, ct)).GetProperty("id").GetGuid();
			return await CallHttpMcpAsync(mcp, "taskitem_get", new() { ["id"] = id }, ct);
		}

		async Task OpenCardAsync(string status)
		{
			await Page.GotoAsync($"/planner/tasks?status={status}&search={Uri.EscapeDataString(title)}");
			await Expect(Rows).ToHaveCountAsync(1);
			await Expect(Rows).ToContainTextAsync(title);
			await Expect(Rows).ToContainTextAsync("Inbox");
			await Rows.ClickAsync();
			await Expect(Inspector.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true })).ToBeVisibleAsync();
			await Expect(Detail(Inspector, "Status")).ToHaveTextAsync(status);
		}
	}

	// TASK-LIFE-07
	[Fact]
	public async Task FocusDate_StaysTheSameDayOnTheCard_InEveryTimeZone()
	{
		var ct = TestContext.Current.CancellationToken;
		await RegisterAsync(Page, CreateUser());
		await using var mcp = await ConnectMcpAsync(Page, ct);
		var id = (await CallHttpMcpAsync(mcp, "taskitem_create", new(NewTask("Planned", null, null)) { ["dueAt"] = "2026-09-30" }, ct))
			.GetProperty("id").GetGuid();
		await CallHttpMcpAsync(mcp, "taskitem_set_focus_date", new() { ["id"] = id, ["focusDate"] = "2026-10-05" }, ct);
		var session = await Context.StorageStateAsync();

		foreach (var zone in new[] { "UTC", "Europe/Warsaw", "America/Los_Angeles" })
		{
			var options = CreateContextOptions();
			options.StorageState = session;
			options.TimezoneId = zone;
			options.Locale = "en-US";
			await using var context = await Browser.NewContextAsync(options);
			var page = await context.NewPageAsync();
			await page.GotoAsync($"/planner/tasks?selected={id}");
			await Expect(Detail(page.GetByLabel("Tasks details inspector", new() { Exact = true }), "Focus date")).ToHaveTextAsync("10/5/2026");
		}
	}

	/// <summary>The value shown under one label of an open card.</summary>
	private static ILocator Detail(ILocator card, string label)
		=> card.GetByText(label, new() { Exact = true }).Locator("xpath=following-sibling::*[1]");
}
