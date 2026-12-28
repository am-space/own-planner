using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using OwnPlanner.Domain;
using OwnPlanner.Infrastructure.Persistence;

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
			await using var context = await NewContextAsync(session, zone);
			var page = await context.NewPageAsync();
			await page.GotoAsync($"/planner/tasks?selected={id}");
			await Expect(Detail(page.GetByLabel("Tasks details inspector", new() { Exact = true }), "Focus date")).ToHaveTextAsync("10/5/2026");
		}
	}

	// TASK-LIFE-07, TASK-LIFE-13, TASK-LIFE-14
	[Fact]
	public async Task Cards_ShowDatesAndTimes_InTheUsersTimeZone()
	{
		var ct = TestContext.Current.CancellationToken;
		var user = CreateUser();
		await RegisterAsync(Page, user);
		await using var mcp = await ConnectMcpAsync(Page, ct);
		var timed = await CreateDueAsync("2026-10-01T00:30:00+02:00");
		var dateOnly = await CreateDueAsync("2026-10-05");
		var midnight = await CreateDueAsync("2026-10-05T00:00:00Z");
		var unmarkedMidnight = await CreateDueAsync("2026-10-05T00:00");
		await CallHttpMcpAsync(mcp, "taskitem_set_focus_date", new() { ["id"] = timed, ["focusDate"] = "2026-10-05" }, ct);
		var goal = (await CallHttpMcpAsync(mcp, "goal_create", new() { ["title"] = "Dated", ["horizon"] = "TargetDate", ["targetDate"] = "2026-10-05" }, ct))
			.GetProperty("id").GetGuid();
		var note = (await CallHttpMcpAsync(mcp, "noteitem_create", new() { ["title"] = "Note", ["noteListId"] = WellKnownIds.InboxNoteList, ["content"] = "Text" }, ct))
			.GetProperty("id").GetGuid();
		await CallHttpMcpAsync(mcp, "taskitem_update", new() { ["id"] = timed, ["title"] = "Edited" }, ct);

		// The saved moments of the creation and the later edit are replaced, so the test does not depend on the clock.
		await using (var auth = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseSqlite($"Data Source={Application.AuthDatabasePath}").Options))
		{
			var userId = await auth.Users.Where(u => u.Email == user.Email).Select(u => u.Id).SingleAsync(ct);
			var path = Path.Combine(Application.UserDatabaseDirectory, $"ownplanner-user-{userId}.db");
			await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path}").Options);
			DateTime created = new(2026, 9, 30, 21, 45, 0), edited = new(2026, 9, 30, 22, 30, 0);
			(await db.TaskItems.Where(t => t.Id == timed).ExecuteUpdateAsync(s => s.SetProperty(t => t.CreatedAt, created).SetProperty(t => t.UpdatedAt, edited), ct)).Should().Be(1);
			(await db.Goals.Where(g => g.Id == goal).ExecuteUpdateAsync(s => s.SetProperty(g => g.CreatedAt, created).SetProperty(g => g.UpdatedAt, edited), ct)).Should().Be(1);
			(await db.NoteItems.Where(n => n.Id == note).ExecuteUpdateAsync(s => s.SetProperty(n => n.CreatedAt, created).SetProperty(n => n.UpdatedAt, edited), ct)).Should().Be(1);
		}
		var session = await Context.StorageStateAsync();

		var utc = new Shown("9/30/2026, 10:30:00 PM", "10/5/2026, 12:00:00 AM", "9/30/2026, 9:45:00 PM", "9/30/2026, 10:30:00 PM");
		var warsaw = new Shown("10/1/2026, 12:30:00 AM", "10/5/2026, 2:00:00 AM", "9/30/2026, 11:45:00 PM", "10/1/2026, 12:30:00 AM");
		var losAngeles = new Shown("9/30/2026, 3:30:00 PM", "10/4/2026, 5:00:00 PM", "9/30/2026, 2:45:00 PM", "9/30/2026, 3:30:00 PM");

		// No selected time zone: the browser's applies.
		await AssertCardsAsync("UTC", utc);
		await AssertCardsAsync("Europe/Warsaw", warsaw);
		await AssertCardsAsync("America/Los_Angeles", losAngeles);

		// The selected time zone wins over the browser's, also when it was saved under its Windows name.
		foreach (var selected in new[] { "Europe/Warsaw", "Central European Standard Time" })
		{
			(await FetchAsync(Page, "/api/weekly-review/settings", "PUT", new { enabled = false, timeZoneId = selected })).Status.Should().Be(200);
			await AssertCardsAsync("America/Los_Angeles", warsaw);
			(await FetchAsync(Page, "/api/weekly-review/settings")).Body.GetProperty("timeZoneId").GetString().Should().Be(selected);
		}

		// Unusable settings: the card still opens, with the browser's time zone.
		await AssertCardsAsync("America/Los_Angeles", losAngeles, new() { Status = 500, Body = "{}" });
		await AssertCardsAsync("America/Los_Angeles", losAngeles, new() { ContentType = "application/json", Body = """{"timeZoneId":"Not/AZone","ianaTimeZoneId":"Not/AZone"}""" });

		async Task<Guid> CreateDueAsync(string dueAt)
			=> (await CallHttpMcpAsync(mcp, "taskitem_create", new(NewTask(dueAt, null, null)) { ["dueAt"] = dueAt }, ct)).GetProperty("id").GetGuid();

		async Task AssertCardsAsync(string browserZone, Shown shown, RouteFulfillOptions? settings = null)
		{
			await using var context = await NewContextAsync(session, browserZone);
			if (settings is not null) await context.RouteAsync("**/api/weekly-review/settings", route => route.FulfillAsync(settings));
			var page = await context.NewPageAsync();
			await AssertCardAsync("tasks", timed, ("Due date", shown.Timed), ("Focus date", "10/5/2026"), ("Created", shown.Created), ("Updated", shown.Updated));
			await AssertCardAsync("tasks", dateOnly, ("Due date", "10/5/2026"));
			await AssertCardAsync("tasks", midnight, ("Due date", shown.Midnight));
			await AssertCardAsync("tasks", unmarkedMidnight, ("Due date", shown.Midnight));
			await AssertCardAsync("goals", goal, ("Target date", "10/5/2026"), ("Created", shown.Created), ("Updated", shown.Updated));
			await AssertCardAsync("notes", note, ("Created", shown.Created), ("Updated", shown.Updated));

			async Task AssertCardAsync(string section, Guid id, params (string Label, string Value)[] details)
			{
				await page.GotoAsync($"/planner/{section}?selected={id}");
				var card = page.GetByLabel($"{char.ToUpperInvariant(section[0])}{section[1..]} details inspector", new() { Exact = true });
				foreach (var (label, value) in details) await Expect(Detail(card, label)).ToHaveTextAsync(value);
			}
		}
	}

	// TASK-LIFE-13, TASK-LIFE-14
	[Fact]
	public async Task Cards_Open_WhileTheTimeZoneSettingsAreStillLoading()
	{
		var ct = TestContext.Current.CancellationToken;
		await RegisterAsync(Page, CreateUser());
		await using var mcp = await ConnectMcpAsync(Page, ct);
		var id = (await CallHttpMcpAsync(mcp, "taskitem_create", new(NewTask("Slow", null, null)) { ["dueAt"] = "2026-10-01T00:30:00+02:00" }, ct))
			.GetProperty("id").GetGuid();
		(await FetchAsync(Page, "/api/weekly-review/settings", "PUT", new { enabled = false, timeZoneId = "Europe/Warsaw" })).Status.Should().Be(200);
		await using var context = await NewContextAsync(await Context.StorageStateAsync(), "America/Los_Angeles");
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		await context.RouteAsync("**/api/weekly-review/settings", async route =>
		{
			await release.Task;
			await route.ContinueAsync();
		});
		var page = await context.NewPageAsync();
		var card = page.GetByLabel("Tasks details inspector", new() { Exact = true });
		try
		{
			// A failed detail request is reported at once, without waiting for the settings.
			await page.GotoAsync($"/planner/tasks?selected={Guid.NewGuid()}");
			await Expect(card.GetByRole(AriaRole.Alert)).ToBeVisibleAsync(new() { Timeout = 2_000 });

			await page.GotoAsync($"/planner/tasks?selected={id}");
			await Expect(Detail(card, "Due date")).ToHaveTextAsync("9/30/2026, 3:30:00 PM", new() { Timeout = 10_000 });
		}
		finally
		{
			release.TrySetResult();
		}

		// Settings that arrive late still apply.
		await Expect(Detail(card, "Due date")).ToHaveTextAsync("10/1/2026, 12:30:00 AM");
	}

	private sealed record Shown(string Timed, string Midnight, string Created, string Updated);

	private Task<IBrowserContext> NewContextAsync(string session, string timeZone)
	{
		var options = CreateContextOptions();
		options.StorageState = session;
		options.TimezoneId = timeZone;
		options.Locale = "en-US";
		return Browser.NewContextAsync(options);
	}

	/// <summary>The value shown under one label of an open card.</summary>
	private static ILocator Detail(ILocator card, string label)
		=> card.GetByText(label, new() { Exact = true }).Locator("xpath=following-sibling::*[1]");
}
