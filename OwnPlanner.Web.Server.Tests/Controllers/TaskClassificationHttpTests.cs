using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using OwnPlanner.Application.Calendar;
using OwnPlanner.Application.Inbox;
using OwnPlanner.Application.Planner;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Application.Tasks.Recurrence;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Infrastructure.Persistence;
using OwnPlanner.Infrastructure.Planner;
using OwnPlanner.Infrastructure.Repositories;
using OwnPlanner.Web.Server.Controllers;
using OwnPlanner.Web.Server.Services;

namespace OwnPlanner.Web.Server.Tests.Controllers;

/// <summary>Real routing, model binding, cookie sessions and per-user SQLite files behind PlannerController.</summary>
public sealed class TaskClassificationHttpTests : IAsyncLifetime
{
	private readonly string _directory = Directory.CreateTempSubdirectory("ownplanner-color-http-").FullName;
	private readonly WebApplication _app;
	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	public TaskClassificationHttpTests()
	{
		var builder = WebApplication.CreateBuilder();
		builder.WebHost.UseTestServer();
		builder.Services.AddControllers().AddApplicationPart(typeof(PlannerController).Assembly);
		builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
			options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; });
		builder.Services.AddAuthorization();
		builder.Services.AddHttpContextAccessor();
		builder.Services.AddSingleton<IPlannerSessionContextAccessor, PlannerSessionContextAccessor>();
		builder.Services.AddSingleton<IPerUserAppInitializationService, PerUserAppInitializationService>();
		builder.Services.AddScoped<IPlannerDbContextFactory>(sp => new PlannerAppDbContextFactory(_directory, sp.GetRequiredService<IPlannerSessionContextAccessor>(),
			sp.GetRequiredService<IHttpContextAccessor>(), sp.GetRequiredService<ILogger<PlannerAppDbContextFactory>>()));
		builder.Services.AddScoped(_ => Substitute.For<IInboxSeeder>());
		builder.Services.AddScoped(_ => Substitute.For<IPlanningCalendar>());
		builder.Services.AddScoped<IRecurrenceCalculator, RecurrenceCalculator>();
		builder.Services.AddScoped<ITaskItemRepository, TaskItemRepository>();
		builder.Services.AddScoped<ITaskListRepository, TaskListRepository>();
		builder.Services.AddScoped<ITaskItemService>(sp => new TaskItemService(sp.GetRequiredService<ITaskItemRepository>(), sp.GetRequiredService<ITaskListRepository>()));
		builder.Services.AddScoped<IPlannerReadStore, PlannerReadStore>();
		builder.Services.AddScoped<IPlannerReadService, PlannerReadService>();
		_app = builder.Build();
		_app.UseAuthentication(); _app.UseAuthorization();
		_app.MapControllers();
		_app.MapPost("/signin/{userId:guid}", (Guid userId, HttpContext context) => context.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim("session_id", Guid.NewGuid().ToString())], CookieAuthenticationDefaults.AuthenticationScheme))));
	}

	public async ValueTask InitializeAsync() => await _app.StartAsync(Ct);

	public async ValueTask DisposeAsync()
	{
		await _app.DisposeAsync();
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
		Directory.Delete(_directory, true);
	}

	private async Task<HttpClient> SignIn(Guid user)
	{
		var client = _app.GetTestClient();
		using var response = await client.PostAsync($"/signin/{user}", null, Ct);
		client.DefaultRequestHeaders.Add("Cookie", response.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
		(await client.GetAsync("/api/planner/tasks", Ct)).EnsureSuccessStatusCode(); // Creates the user's database.
		return client;
	}
	private async Task<TaskItem> Seed(Guid user, Action<TaskItem>? configure = null)
	{
		await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
			.UseSqlite($"Data Source={Path.Combine(_directory, $"ownplanner-user-{user}.db")}").Options);
		var list = new TaskList("List"); var task = new TaskItem("Task", list.Id, goalId: Guid.NewGuid());
		configure?.Invoke(task);
		db.AddRange(list, task); await db.SaveChangesAsync(Ct); return task;
	}
	private static Task<HttpResponseMessage> Put(HttpClient client, Guid id, string body) =>
		client.PutAsync($"/api/planner/tasks/{id}/classification", new StringContent(body, Encoding.UTF8, "application/json"), Ct);
	private static Task<JsonElement> Get(HttpClient client, string path) => client.GetFromJsonAsync<JsonElement>($"/api/planner/{path}", Ct);

	[Fact] // TASK-COLOR-04, TASK-COLOR-07, TASK-COLOR-09
	public async Task TwoSessionsShareTheSavedChoiceAndSnapshotStays()
	{
		var user = Guid.NewGuid();
		using var first = await SignIn(user); using var second = await SignIn(user);
		var task = await Seed(user, t => { t.SetClassification(TaskClassification.Green); t.Complete(); });

		for (var repeat = 0; repeat < 2; repeat++)
		{
			using var response = await Put(first, task.Id, """{"classification":"Red"}""");
			response.StatusCode.Should().Be(HttpStatusCode.OK);
			var saved = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
			saved.GetProperty("id").GetGuid().Should().Be(task.Id); saved.GetProperty("classification").GetString().Should().Be("Red");
		}

		var detail = await Get(second, $"tasks/{task.Id}");
		detail.GetProperty("classification").GetString().Should().Be("Red");
		detail.GetProperty("classificationAtCompletion").GetString().Should().Be("Green");
		detail.GetProperty("goalIdAtCompletion").GetGuid().Should().Be(task.GoalId!.Value);
		(await Get(second, "tasks?status=All&classification=Red")).GetProperty("items")[0].GetProperty("classification").GetString().Should().Be("Red");
		(await Get(second, "tasks?status=All&classification=Green")).GetProperty("totalCount").GetInt32().Should().Be(0);
		// Requests without the new parameter keep their meaning and previous fields.
		var all = await Get(second, "tasks?status=All");
		all.GetProperty("totalCount").GetInt32().Should().Be(1);
		all.GetProperty("items")[0].GetProperty("title").GetString().Should().Be("Task");
	}

	[Theory] // TASK-COLOR-12
	[InlineData("""{"classification":"Blue"}""")]
	[InlineData("""{"classification":"green"}""")]
	[InlineData("""{"classification":"2"}""")]
	[InlineData("""{"classification":2}""")]
	[InlineData("""{"classification":""}""")]
	[InlineData("""{"classification":null}""")]
	[InlineData("{}")]
	[InlineData("")]
	public async Task InvalidBodyIsRejectedWithoutChangingTheTask(string body)
	{
		var user = Guid.NewGuid(); using var client = await SignIn(user);
		var task = await Seed(user, t => t.SetClassification(TaskClassification.Green));
		using var response = await Put(client, task.Id, body);
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		(await Get(client, $"tasks/{task.Id}")).GetProperty("classification").GetString().Should().Be("Green");
	}

	[Theory] // TASK-COLOR-04, TASK-COLOR-12
	[InlineData("Blue")]
	[InlineData("1")]
	[InlineData("red")]
	public async Task InvalidFilterIsRejected(string value)
	{
		using var client = await SignIn(Guid.NewGuid());
		(await client.GetAsync($"/api/planner/tasks?classification={value}", Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact] // TASK-COLOR-12
	public async Task AnonymousForeignMissingAndTrashedRequestsAreRefusedWithoutLeakingExistence()
	{
		var owner = Guid.NewGuid(); var other = Guid.NewGuid(); const string body = """{"classification":"Red"}""";
		using var client = await SignIn(owner); using var foreign = await SignIn(other); using var anonymous = _app.GetTestClient();
		var task = await Seed(owner); var trashed = await Seed(owner, t => t.Trash());

		(await Put(anonymous, task.Id, body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		(await Put(client, trashed.Id, body)).StatusCode.Should().Be(HttpStatusCode.NotFound);
		using var denied = await Put(foreign, task.Id, body); using var missing = await Put(foreign, Guid.NewGuid(), body);
		denied.StatusCode.Should().Be(HttpStatusCode.NotFound); missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
		static async Task<string[]> Shape(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<JsonElement>(Ct)).EnumerateObject()
			.Where(p => p.Name != "traceId").Select(p => p.ToString()).ToArray();
		(await Shape(denied)).Should().Equal(await Shape(missing));
		(await Get(client, $"tasks/{task.Id}")).GetProperty("classification").GetString().Should().Be("Undecided");
	}
}
