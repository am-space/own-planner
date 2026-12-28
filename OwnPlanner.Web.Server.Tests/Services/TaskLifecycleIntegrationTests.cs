using FluentAssertions;

namespace OwnPlanner.Web.Server.Tests.Services;

public sealed partial class DirectToolMcpAdapterTests
{
	[Fact] // TASK-LIFE-05, TASK-LIFE-06
	public async Task TaskUpdate_InvalidInputSavesNothing_AndAnEmptyDeadlineCountsAsOmitted()
	{
		var ct = TestContext.Current.CancellationToken;
		await using var services = BuildTenantServiceProvider();
		var id = await SeedUserTaskIdAsync("user-a", "Original", ct);
		await using var adapter = CreateAdapter(services, "user-a");
		Task<string> Update(params (string Name, object? Value)[] changes) => adapter.CallToolAsync("taskitem_update",
			changes.Append(("id", id)).ToDictionary(x => x.Item1, x => x.Item2), ct);
		async Task<string> Read()
		{
			await using var fresh = CreateAdapter(services, "user-a");
			return await fresh.CallToolAsync("taskitem_get", new Dictionary<string, object?> { ["id"] = id }, ct);
		}
		await Update(("description", "Details"), ("dueAt", "2026-10-05"));
		var before = await Read();

		var blankTitle = () => Update(("title", "   "), ("description", "Must not change"), ("clearDueAt", true));
		await blankTitle.Should().ThrowAsync<ArgumentException>();
		(await Read()).Should().Be(before);
		foreach (var deadline in new[] { "invalid", "2026-02-30", "   " })
		{
			ParseJsonElement(await Update(("title", "Must not change"), ("dueAt", deadline)))
				.GetProperty("error").GetString().Should().Be("Invalid date format for dueAt");
			(await Read()).Should().Be(before);
		}

		await Update(("title", "Renamed"), ("dueAt", ""));

		(await Read()).Should().Be(before.Replace("\"Original\"", "\"Renamed\""));
	}
}
