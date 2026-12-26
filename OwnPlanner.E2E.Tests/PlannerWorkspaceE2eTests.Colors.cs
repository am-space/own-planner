using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Playwright;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OwnPlanner.Application.Chat;
using OwnPlanner.Domain;

namespace OwnPlanner.E2E.Tests;

public sealed partial class PlannerWorkspaceE2eTests
{
	private const string ClassificationRoute = "**/api/planner/tasks/*/classification";

	// TASK-COLOR-04
	[Fact]
	public async Task ColorFilter_RestoresDeepLinks_SeparatesColorlessStates_AndCombinesWithOtherFilters()
	{
		await RegisterAsync(Page, CreateUser());
		var prefix = $"Filter {Guid.NewGuid():N}";
		await SeedAsync(async mcp =>
		{
			await CreateTaskAsync(mcp, $"{prefix} later");
			await CreateTaskAsync(mcp, $"{prefix} refused", "Excluded");
		});

		await Page.GotoAsync($"/planner/tasks?search={Uri.EscapeDataString(prefix)}&classification=undecided");
		await Expect(ColorFilter).ToHaveTextAsync("Undecided");
		await ExpectOnlyRowsAsync($"{prefix} later");

		await ChooseFilterAsync("Not classified");
		await Expect(Page).ToHaveURLAsync(new Regex("classification=Excluded"));
		await ExpectOnlyRowsAsync($"{prefix} refused");
		await Page.ReloadAsync();
		await Expect(ColorFilter).ToHaveTextAsync("Not classified");
		await ExpectOnlyRowsAsync($"{prefix} refused");

		await ChooseFilterAsync("Red");
		await Expect(Page.GetByText("No tasks match these filters.", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(Page.GetByText("0–0 of 0", new() { Exact = true })).ToBeVisibleAsync();

		await ChooseFilterAsync("All");
		await Expect(Page).Not.ToHaveURLAsync(new Regex("classification="));
		await ExpectOnlyRowsAsync($"{prefix} later", $"{prefix} refused");

		await Page.GotoAsync("/planner/tasks?classification=Blue");
		await Expect(Page.GetByText(new Regex("Classification must be", RegexOptions.IgnoreCase))).ToBeVisibleAsync();
	}

	// TASK-COLOR-04, TASK-COLOR-07
	[Fact]
	public async Task ColorFilter_PagesOverAllMatches_AndLeavesTheLastPageWhenItBecomesEmpty()
	{
		await RegisterAsync(Page, CreateUser());
		var prefix = $"Pages {Guid.NewGuid():N}";
		Guid goalId = default;
		await SeedAsync(async mcp =>
		{
			goalId = await CreateGoalAsync(mcp, "Paged goal");
			for (var index = 0; index < 26; index++) await CreateTaskAsync(mcp, $"{prefix} {index:D2}", "Green", goalId);
			await CreateTaskAsync(mcp, $"{prefix} red", "Red", goalId);
			var done = await CreateTaskAsync(mcp, $"{prefix} done", "Green", goalId);
			await CallAsync(mcp, "taskitem_complete", new() { ["id"] = done });
		});

		await Page.GotoAsync($"/planner/tasks?goalId={goalId}&taskListId={WellKnownIds.InboxTaskList}&classification=Green");
		await Expect(Page.GetByText("1–25 of 26", new() { Exact = true })).ToBeVisibleAsync();
		await Page.GetByRole(AriaRole.Button, new() { Name = "Next", Exact = true }).ClickAsync();
		await Expect(Page.GetByText("26–26 of 26", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(Rows).ToHaveCountAsync(1);

		await Results.GetByRole(AriaRole.Button, new() { NameRegex = new("^Color: Green") }).ClickAsync();
		await ChooseColorAsync("Red");
		await Expect(Page.GetByText("1–25 of 25", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(Page).Not.ToHaveURLAsync(new Regex("offset="));

		// Changing the filter on a later page starts again from the first one.
		await ChooseFilterAsync("All");
		await Page.GetByRole(AriaRole.Button, new() { Name = "Next", Exact = true }).ClickAsync();
		await Expect(Page).ToHaveURLAsync(new Regex("offset=25"));
		await ChooseFilterAsync("Red");
		await Expect(Page).Not.ToHaveURLAsync(new Regex("offset="));
		await Expect(Page.GetByText("1–2 of 2", new() { Exact = true })).ToBeVisibleAsync();
	}

	// TASK-COLOR-03, TASK-COLOR-07
	[Fact]
	public async Task ColorMenu_SavesFromRowAndCard_WithMouseAndKeyboard_WithoutChangingOtherFields()
	{
		await Page.SetViewportSizeAsync(1440, 900);
		await RegisterAsync(Page, CreateUser());
		var title = $"Colored {Guid.NewGuid():N}";
		Guid id = default;
		await SeedAsync(async mcp =>
		{
			id = await CreateTaskAsync(mcp, title, goalId: await CreateGoalAsync(mcp, "Kept goal"));
			await CallAsync(mcp, "taskitem_set_important", new() { ["id"] = id, ["isImportant"] = true });
		});
		await Page.GotoAsync($"/planner/tasks?search={title}");
		var before = await FetchAsync(Page, $"/api/planner/tasks/{id}");

		await ColorButton(Results, "Undecided", title).ClickAsync();
		await Expect(Page.GetByRole(AriaRole.Menuitemradio)).ToHaveTextAsync(["Undecided", "Green", "Red", "Not classified"]);
		await ChooseColorAsync("Green");
		await Expect(ColorButton(Results, "Green", title)).ToBeVisibleAsync();
		await Expect(Page).Not.ToHaveURLAsync(new Regex("selected="));

		await Page.Locator($"#planner-row-{id}").ClickAsync();
		var card = ColorButton(Inspector, "Green", title);
		await card.FocusAsync();
		await Page.Keyboard.PressAsync("Enter");
		await Expect(Page.GetByRole(AriaRole.Menuitemradio, new() { Name = "Green", Exact = true })).ToBeFocusedAsync();
		await Page.Keyboard.PressAsync("ArrowDown");
		await Page.Keyboard.PressAsync("Enter");
		await Expect(ColorButton(Inspector, "Red", title)).ToBeFocusedAsync();
		await Expect(ColorButton(Results, "Red", title)).ToBeVisibleAsync();

		await Page.ReloadAsync();
		await Expect(ColorButton(Inspector, "Red", title)).ToBeVisibleAsync();
		await Expect(ColorButton(Results, "Red", title)).ToBeVisibleAsync();
		foreach (var label in new[] { "Not classified", "Undecided", "Red" })
		{
			await ColorButton(Inspector, null, title).ClickAsync();
			await ChooseColorAsync(label);
			await Expect(ColorButton(Results, label, title)).ToBeVisibleAsync();
		}

		var after = await FetchAsync(Page, $"/api/planner/tasks/{id}");
		foreach (var property in before.Body.EnumerateObject().Where(x => x.Name != "classification"))
			after.Body.GetProperty(property.Name).GetRawText().Should().Be(property.Value.GetRawText(), property.Name);
		after.Body.GetProperty("classification").GetString().Should().Be("Red");
	}

	// TASK-COLOR-07
	[Fact]
	public async Task ColorMenu_WorksByTouchOnANarrowScreen_AndMovesTheTaskOutOfTheFilter()
	{
		await using var context = await Browser.NewContextAsync(new()
		{
			BaseURL = Application.BaseAddress.ToString(),
			ViewportSize = new() { Width = 360, Height = 780 },
			HasTouch = true,
			IsMobile = true,
		});
		var phone = await context.NewPageAsync();
		await RegisterAsync(phone, CreateUser());
		var title = $"Narrow screen task with a long title {Guid.NewGuid():N}";
		await SeedAsync(mcp => CreateTaskAsync(mcp, title), phone);

		await phone.GotoAsync("/planner/tasks?classification=Undecided");
		var results = phone.GetByRole(AriaRole.List, new() { Name = "Tasks results" });
		var indicator = ColorButton(results, "Undecided", title);
		await Expect(indicator).ToBeVisibleAsync();
		var bounds = (await indicator.BoundingBoxAsync())!;
		(bounds.X >= 0 && bounds.X + bounds.Width <= 360).Should().BeTrue("the indicator must fit on a narrow screen");
		(await phone.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth")).Should().BeTrue();

		await indicator.TapAsync();
		await phone.GetByRole(AriaRole.Menuitemradio, new() { Name = "Green", Exact = true }).TapAsync();
		await Expect(phone.GetByText("No tasks match these filters.", new() { Exact = true })).ToBeVisibleAsync();
		await Expect(phone.GetByText("0–0 of 0", new() { Exact = true })).ToBeVisibleAsync();

		await phone.GotoAsync("/planner/tasks?classification=Green");
		await Expect(ColorButton(results, "Green", title)).ToBeVisibleAsync();
		await results.GetByText(title).TapAsync();
		await ColorButton(phone.GetByLabel("Tasks details inspector", new() { Exact = true }), "Green", title).TapAsync();
		await phone.GetByRole(AriaRole.Menuitemradio, new() { Name = "Not classified", Exact = true }).TapAsync();
		await Expect(ColorButton(phone.GetByLabel("Tasks details inspector", new() { Exact = true }), "Not classified", title)).ToBeVisibleAsync();
	}

	// TASK-COLOR-07
	[Fact]
	public async Task ColorMenu_CancelSendsNothing_FailureKeepsSavedColor_AndAPendingSaveIsNotRepeated()
	{
		await RegisterAsync(Page, CreateUser());
		var title = $"Guarded {Guid.NewGuid():N}";
		Guid id = default;
		await SeedAsync(async mcp => id = await CreateTaskAsync(mcp, title, "Green"));
		await Page.GotoAsync($"/planner/tasks?search={title}");
		var writes = 0;
		Page.Request += (_, request) => { if (request.Method == "PUT") Interlocked.Increment(ref writes); };

		await ColorButton(Results, "Green", title).ClickAsync();
		await Page.Keyboard.PressAsync("Escape");
		await Expect(Page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
		await Expect(ColorButton(Results, "Green", title)).ToBeFocusedAsync();
		writes.Should().Be(0);

		await Page.RouteAsync(ClassificationRoute, route => route.FulfillAsync(new()
		{
			Status = (int)HttpStatusCode.InternalServerError,
			ContentType = "application/problem+json",
			Body = """{"title":"Storage is unavailable"}""",
		}));
		await ColorButton(Results, "Green", title).ClickAsync();
		await ChooseColorAsync("Red");
		await Expect(Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("The color was not changed. Storage is unavailable");
		await Expect(ColorButton(Results, "Green", title)).ToBeVisibleAsync();
		(await FetchAsync(Page, $"/api/planner/tasks/{id}")).Body.GetProperty("classification").GetString().Should().Be("Green");
		await Page.UnrouteAsync(ClassificationRoute);

		// While the save is held, the indicator still shows the confirmed color and ignores another attempt.
		var release = new TaskCompletionSource();
		await Page.RouteAsync(ClassificationRoute, async route => { await release.Task; await route.ContinueAsync(); });
		writes = 0;
		await ColorButton(Results, "Green", title).ClickAsync();
		await ChooseColorAsync("Red");
		await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
		await Expect(ColorButton(Results, "Green", title)).ToHaveAttributeAsync("aria-disabled", "true");
		await Expect(Page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
		await ColorButton(Results, "Green", title).ClickAsync(new() { Force = true });
		await Expect(Page.GetByRole(AriaRole.Menu)).ToHaveCountAsync(0);
		release.SetResult();
		await Expect(ColorButton(Results, "Red", title)).ToHaveAttributeAsync("aria-disabled", "false");
		writes.Should().Be(1);
	}

	// TASK-COLOR-07: a list requested before the change must not bring the old color back.
	[Fact]
	public async Task ColorMenu_IgnoresAListResponseThatIsOlderThanTheSavedColor()
	{
		await RegisterAsync(Page, CreateUser());
		var title = $"Racing {Guid.NewGuid():N}";
		await SeedAsync(mcp => CreateTaskAsync(mcp, title));
		await Page.GotoAsync("/planner/tasks");
		await Expect(ColorButton(Results, "Undecided", title)).ToBeVisibleAsync();

		var captured = new TaskCompletionSource();
		var release = new TaskCompletionSource();
		var delivered = new TaskCompletionSource();
		await Page.RouteAsync("**/api/planner/tasks?*search=Racing*", async route =>
		{
			if (captured.Task.IsCompleted) { await route.ContinueAsync(); return; }
			var stale = await route.FetchAsync();
			captured.SetResult();
			await release.Task;
			await route.FulfillAsync(new() { Response = stale });
			delivered.SetResult();
		});
		await Page.GetByLabel("Search tasks").FillAsync("Racing");
		await captured.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
		await ColorButton(Results, "Undecided", title).ClickAsync();
		await ChooseColorAsync("Green");
		await Expect(ColorButton(Results, "Green", title)).ToHaveAttributeAsync("aria-disabled", "false");
		release.SetResult();
		await delivered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
		await Page.EvaluateAsync("() => new Promise(resolve => setTimeout(resolve, 250))");
		await Expect(ColorButton(Results, "Green", title)).ToBeVisibleAsync();
	}

	// TASK-COLOR-02, TASK-COLOR-03, TASK-COLOR-08, TASK-COLOR-09, TASK-COLOR-10, TASK-COLOR-12
	[Fact]
	public async Task ColorsAndSnapshots_AgreeAcrossMcpTasksPageAndChat_AndStayPrivateToTheOwner()
	{
		var ct = TestContext.Current.CancellationToken;
		await RegisterAsync(Page, CreateUser());
		await using var owner = await ConnectMcpAsync(Page, ct);
		var suffix = Guid.NewGuid().ToString("N");
		var title = $"Interview {suffix}";
		var seriesTitle = $"Weekly {suffix}";
		var today = DateOnly.FromDateTime(DateTime.UtcNow);
		var next = today.AddDays(7);

		// The owner creates an ordinary task and a series through HTTP MCP.
		async Task<JsonElement> Owner(string tool, Dictionary<string, object?> args) => await CallHttpMcpAsync(owner, tool, args, ct);
		var goalA = (await Owner("goal_create", Goal("Goal A"))).GetProperty("id").GetGuid();
		var goalB = (await Owner("goal_create", Goal("Goal B"))).GetProperty("id").GetGuid();
		var id = (await Owner("taskitem_create", NewTask(title, "Green", goalA))).GetProperty("id").GetGuid();
		var series = new Dictionary<string, object?>(NewTask(seriesTitle, "Green", goalA))
		{
			["startDate"] = $"{today:yyyy-MM-dd}", ["frequency"] = "Weekly", ["weekdays"] = new[] { today.DayOfWeek.ToString() },
			["missedPolicy"] = "RetainEachObligation",
		};
		var seriesId = (await Owner("recurring_task_create", series)).GetProperty("task").GetProperty("id").GetGuid();
		await Owner("taskitem_complete", new() { ["id"] = id });
		await Owner("task_occurrence_complete", new() { ["taskId"] = seriesId, ["occurrenceDate"] = $"{today:yyyy-MM-dd}" });

		// The owner recolors both in Tasks, then moves them to another goal through MCP.
		await Page.GotoAsync($"/planner/tasks?status=All&classification=Green&search={suffix}");
		await Expect(Rows).ToHaveCountAsync(2);
		foreach (var name in new[] { title, seriesTitle })
		{
			await ColorButton(Results, "Green", name).ClickAsync();
			await ChooseColorAsync("Red");
			await Expect(ColorButton(Results, "Green", name)).ToHaveCountAsync(0);
		}
		await ChooseFilterAsync("Red");
		await ExpectOnlyRowsAsync(title, seriesTitle);
		foreach (var task in new[] { id, seriesId })
			await Owner("taskitem_update", new() { ["id"] = task, ["goalId"] = goalB });

		// Chat, a different transport, reads the first snapshots and completes the second occurrence.
		JsonElement chatTask = default, firstDate = default;
		await SeedAsync(async mcp =>
		{
			await CallAsync(mcp, "taskitem_complete", new() { ["id"] = id });
			chatTask = await CallAsync(mcp, "taskitem_get", new() { ["id"] = id });
			await CallAsync(mcp, "task_occurrence_complete", new() { ["taskId"] = seriesId, ["occurrenceDate"] = $"{next:yyyy-MM-dd}" });
			firstDate = await CallAsync(mcp, "task_occurrence_get", new() { ["taskId"] = seriesId, ["occurrenceDate"] = $"{today:yyyy-MM-dd}" });
		});
		AssertColors(chatTask, "Red", goalB, "Green", goalA);
		AssertSnapshot(firstDate, "Green", goalA);
		AssertSnapshot(await Owner("task_occurrence_get", new() { ["taskId"] = seriesId, ["occurrenceDate"] = $"{next:yyyy-MM-dd}" }), "Red", goalB);
		var http = await FetchAsync(Page, $"/api/planner/tasks/{id}");
		AssertColors(http.Body, "Red", goalB, "Green", goalA);

		// Another user gets the answer for a missing record on every surface and changes nothing.
		await using var strangerContext = await Browser.NewContextAsync(CreateContextOptions());
		var strangerPage = await strangerContext.NewPageAsync();
		await RegisterAsync(strangerPage, CreateUser());
		await using var stranger = await ConnectMcpAsync(strangerPage, ct);
		foreach (var task in new[] { id, seriesId })
		{
			(await FetchAsync(strangerPage, $"/api/planner/tasks/{task}")).Status.Should().Be(404);
			(await FetchAsync(strangerPage, $"/api/planner/tasks/{task}/classification", "PUT", new { classification = "Excluded" })).Status.Should().Be(404);
			(await CallHttpMcpAsync(stranger, "taskitem_set_classification", new() { ["id"] = task, ["classification"] = "Excluded" }, ct))
				.GetProperty("error").GetString().Should().Be($"Task {task} not found");
		}
		var missing = Guid.NewGuid();
		string ErrorFor(JsonElement answer, Guid task) => answer.GetProperty("error").GetString()!.Replace(task.ToString(), "<id>");
		var foreignFact = await CallHttpMcpAsync(stranger, "task_occurrence_get", new() { ["taskId"] = seriesId, ["occurrenceDate"] = $"{today:yyyy-MM-dd}" }, ct);
		var missingFact = await CallHttpMcpAsync(stranger, "task_occurrence_get", new() { ["taskId"] = missing, ["occurrenceDate"] = $"{today:yyyy-MM-dd}" }, ct);
		ErrorFor(foreignFact, seriesId).Should().Be(ErrorFor(missingFact, missing));
		AssertColors((await FetchAsync(Page, $"/api/planner/tasks/{id}")).Body, "Red", goalB, "Green", goalA);
	}

	private ILocator Results => Page.GetByRole(AriaRole.List, new() { Name = "Tasks results" });
	private ILocator Inspector => Page.GetByLabel("Tasks details inspector", new() { Exact = true });
	private ILocator Rows => Page.Locator("[id^='planner-row-']");
	private ILocator ColorFilter => Page.GetByRole(AriaRole.Combobox, new() { Name = "Color", Exact = true });

	/// <summary>The color button of one task; a null label matches any color.</summary>
	private static ILocator ColorButton(ILocator scope, string? label, string title) => scope.GetByRole(AriaRole.Button, new()
	{
		NameRegex = new($"^Color: {(label is null ? ".*" : Regex.Escape(label))}\\. Change color of {Regex.Escape(title)}$"),
	});

	private Task ChooseColorAsync(string label)
		=> Page.GetByRole(AriaRole.Menuitemradio, new() { Name = label, Exact = true }).ClickAsync();

	private async Task ChooseFilterAsync(string label)
	{
		await ColorFilter.ClickAsync();
		await Page.GetByRole(AriaRole.Option, new() { Name = label, Exact = true }).ClickAsync();
	}

	private async Task ExpectOnlyRowsAsync(params string[] titles)
	{
		await Expect(Rows).ToHaveCountAsync(titles.Length);
		foreach (var title in titles) await Expect(Results.GetByText(title, new() { Exact = true })).ToBeVisibleAsync();
	}

	/// <summary>Runs tool calls through the real in-process chat adapter of the page's user.</summary>
	private async Task SeedAsync(Func<IMcpAdapter, Task> seed, IPage? page = null)
	{
		page ??= Page;
		var reply = $"Done {Guid.NewGuid():N}";
		var prompt = Application.Scenarios.Register(async adapter =>
		{
			await seed(adapter ?? throw new InvalidOperationException("MCP adapter is required."));
			return new ChatTurnResult(reply, 100);
		});
		await page.GotoAsync("/chat");
		await SendPromptAsync(page, prompt);
		await Expect(page.GetByText(reply, new() { Exact = true })).ToBeVisibleAsync(new() { Timeout = 30_000 });
	}

	private static Dictionary<string, object?> Goal(string title)
		=> new() { ["title"] = title, ["horizon"] = "Yearly", ["targetPeriod"] = "2026" };

	private static Dictionary<string, object?> NewTask(string title, string? color, Guid? goalId)
	{
		var args = new Dictionary<string, object?> { ["title"] = title, ["taskListId"] = WellKnownIds.InboxTaskList };
		if (color is not null) args["classification"] = color;
		if (goalId is not null) args["goalId"] = goalId;
		return args;
	}

	private static async Task<Guid> CreateGoalAsync(IMcpAdapter mcp, string title)
		=> (await CallAsync(mcp, "goal_create", Goal(title))).GetProperty("id").GetGuid();

	private static async Task<Guid> CreateTaskAsync(IMcpAdapter mcp, string title, string? color = null, Guid? goalId = null)
		=> (await CallAsync(mcp, "taskitem_create", NewTask(title, color, goalId))).GetProperty("id").GetGuid();

	private static async Task<JsonElement> CallAsync(IMcpAdapter mcp, string tool, Dictionary<string, object?> args)
	{
		using var document = JsonDocument.Parse(await mcp.CallToolAsync(tool, args));
		var root = document.RootElement.Clone();
		if (root.TryGetProperty("error", out var error)) throw new InvalidOperationException($"{tool}: {error}");
		return root;
	}

	private async Task<McpClient> ConnectMcpAsync(IPage page, CancellationToken ct)
	{
		var created = await FetchAsync(page, "/api/auth/tokens", "POST", new { name = "Task colors" });
		return await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
		{
			Endpoint = new Uri(Application.BaseAddress, "/mcp"),
			TransportMode = HttpTransportMode.StreamableHttp,
			AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {created.Body.GetProperty("plaintextToken").GetString()}" },
		}), cancellationToken: ct);
	}

	private static async Task<JsonElement> CallHttpMcpAsync(McpClient client, string tool, Dictionary<string, object?> args, CancellationToken ct)
	{
		var result = await client.CallToolAsync(tool, args, cancellationToken: ct);
		using var document = JsonDocument.Parse(result.Content.OfType<TextContentBlock>().Single().Text);
		return document.RootElement.Clone();
	}

	private static async Task<(int Status, JsonElement Body)> FetchAsync(IPage page, string path, string method = "GET", object? body = null)
	{
		var serialized = await page.EvaluateAsync<string>(
			"""async ([url, method, body]) => { const response = await fetch(url, { method, credentials: 'include', headers: body ? { 'Content-Type': 'application/json' } : {}, body: body || undefined }); return JSON.stringify({ status: response.status, body: JSON.parse(await response.text() || '{}') }); }""",
			new[] { path, method, body is null ? "" : JsonSerializer.Serialize(body) });
		using var document = JsonDocument.Parse(serialized);
		var root = document.RootElement.Clone();
		return (root.GetProperty("status").GetInt32(), root.GetProperty("body"));
	}

	private static void AssertColors(JsonElement task, string color, Guid goal, string snapshotColor, Guid snapshotGoal)
	{
		task.GetProperty("classification").GetString().Should().Be(color);
		task.GetProperty("goalId").GetGuid().Should().Be(goal);
		AssertSnapshot(task, snapshotColor, snapshotGoal);
	}

	private static void AssertSnapshot(JsonElement completion, string color, Guid goal)
	{
		completion.GetProperty("classificationAtCompletion").GetString().Should().Be(color);
		completion.GetProperty("goalIdAtCompletion").GetGuid().Should().Be(goal);
	}
}
