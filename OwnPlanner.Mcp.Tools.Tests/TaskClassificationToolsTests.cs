using System.Text.Json;
using FluentAssertions;
using ModelContextProtocol.Server;
using NSubstitute;
using OwnPlanner.Application.Calendar;
using OwnPlanner.Application.Common;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Application.Tasks.Recurrence;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Mcp.Tools.Tests;

public sealed class TaskClassificationToolsTests
{
	private readonly ITaskItemService _tasks = Substitute.For<ITaskItemService>();
	private readonly IRecurringTaskManagement _management = Substitute.For<IRecurringTaskManagement>();
	private readonly ITaskOccurrenceHistory _history = Substitute.For<ITaskOccurrenceHistory>();
	private TaskItemTools Tools => new(_tasks, Substitute.For<IPlanningCalendar>());
	private RecurringTaskTools Recurring => new(_management, Substitute.For<IPlanningWorkReader>(), _history, Substitute.For<IRecurringTaskLifecycle>());
	private static CancellationToken Ct => TestContext.Current.CancellationToken;
	private static TaskItemDto Dto() => new(Guid.NewGuid(), "Title", null, true, false, default, default, null, default(DateTime), Guid.NewGuid(), null, null);
	private static JsonElement Wire(object value) => JsonSerializer.SerializeToElement(value, TaskToolSerialization.Options);

	[Fact] // TASK-COLOR-02
	public void SchemasExposeAnOptionalStringOnCreationAndARequiredOneOnTheCommand()
	{
		JsonElement Schema(Type type, object tools, string method) => McpServerTool.Create(type.GetMethod(method)!, tools).ProtocolTool.InputSchema;
		foreach (var schema in new[] { Schema(typeof(TaskItemTools), Tools, nameof(TaskItemTools.CreateTask)), Schema(typeof(RecurringTaskTools), Recurring, nameof(RecurringTaskTools.Create)) })
		{
			schema.GetProperty("properties").GetProperty("classification").GetProperty("type").ToString().Should().Contain("string");
			schema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).Should().NotContain("classification");
		}
		var command = McpServerTool.Create(typeof(TaskItemTools).GetMethod(nameof(TaskItemTools.SetTaskClassification))!, Tools).ProtocolTool;
		command.Name.Should().Be("taskitem_set_classification");
		command.InputSchema.GetProperty("required").EnumerateArray().Select(x => x.GetString()).Should().Equal("id", "classification");
		command.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Should().Equal("id", "classification");
	}

	[Theory] // TASK-COLOR-02, TASK-COLOR-12
	[InlineData("Blue")]
	[InlineData("1")]
	[InlineData("green")]
	[InlineData("Green,Red")]
	[InlineData("")]
	public async Task InvalidColorIsRejectedBeforeAnyWrite(string value)
	{
		var results = new[]
		{
			await Tools.CreateTask("Title", Guid.NewGuid(), classification: value),
			await Tools.SetTaskClassification(Guid.NewGuid(), value, Ct),
			await Recurring.Create("Title", Guid.NewGuid(), "2026-11-13", "Weekly", "RetainEachObligation", weekdays: ["Friday"], ct: Ct, classification: value)
		};
		results.Should().OnlyContain(r => Wire(r).GetProperty("error").GetString()!.Length > 0);
		_tasks.ReceivedCalls().Should().BeEmpty(); _management.ReceivedCalls().Should().BeEmpty();
	}

	[Fact] // TASK-COLOR-02, TASK-COLOR-08
	public async Task ExplicitColorIsForwardedAndMissingTaskReturnsASafeError()
	{
		var list = Guid.NewGuid(); var dto = Dto() with { Classification = TaskClassification.Excluded };
		await Tools.CreateTask("Title", list, classification: "Green");
		await _tasks.Received(1).CreateAsync("Title", list, classification: TaskClassification.Green, ct: Arg.Any<CancellationToken>());
		await Recurring.Create("Series", list, "2026-11-13", "Weekly", "RetainEachObligation", weekdays: ["Friday"], ct: Ct, classification: "Red");
		await _management.Received(1).CreateAsync("Series", list, new(2026, 11, 13), Arg.Any<RecurringRuleInput>(),
			MissedOccurrencePolicy.RetainEachObligation, ct: Ct, classification: TaskClassification.Red);
		_tasks.SetClassificationAsync(dto.Id, TaskClassification.Excluded, Ct).Returns(dto);
		Wire(await Tools.SetTaskClassification(dto.Id, "Excluded", Ct)).GetProperty("classification").GetString().Should().Be("Excluded");
		var missing = Guid.NewGuid();
		_tasks.SetClassificationAsync(missing, TaskClassification.Red, Ct).Returns<TaskItemDto>(_ => throw new KeyNotFoundException($"Task {missing} not found"));
		Wire(await Tools.SetTaskClassification(missing, "Red", Ct)).GetProperty("error").GetString().Should().Be($"Task {missing} not found");
	}

	[Fact] // TASK-COLOR-09, TASK-COLOR-11
	public async Task ReadsDistinguishKnownNoGoalFromAMissingSnapshot()
	{
		var known = Dto() with { Classification = TaskClassification.Red, ClassificationAtCompletion = TaskClassification.Green };
		var old = Dto() with { Classification = TaskClassification.Red };
		_tasks.GetAsync(known.Id, Arg.Any<CancellationToken>()).Returns(known); _tasks.GetAsync(old.Id, Arg.Any<CancellationToken>()).Returns(old);
		var json = Wire((await Tools.GetTask(known.Id))!);
		json.GetProperty("classification").GetString().Should().Be("Red");
		json.GetProperty("classificationAtCompletion").GetString().Should().Be("Green");
		json.TryGetProperty("goalIdAtCompletion", out _).Should().BeFalse();
		Wire((await Tools.GetTask(old.Id))!).TryGetProperty("classificationAtCompletion", out _).Should().BeFalse();

		_tasks.ListPagedAsync(Arg.Any<bool>(), Arg.Any<bool>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
			.Returns(new PagedResult<TaskItemDto>([known], 1, 0, 25));
		Wire(await Tools.ListTasks()).GetProperty("items")[0].GetProperty("classification").GetString().Should().Be("Red");
	}

	[Fact] // TASK-COLOR-10, TASK-COLOR-11
	public async Task OccurrenceFactsUseNamesAndOmitAMissingSnapshot()
	{
		var id = new TaskOccurrenceId(Guid.NewGuid(), new(2026, 11, 13)); var goal = Guid.NewGuid(); var at = new DateTime(2026, 11, 14, 9, 0, 0, DateTimeKind.Utc);
		_history.GetAsync(id, Ct).Returns(new TaskOccurrenceFact(id, TaskOccurrenceStatus.Completed, at, TaskClassification.Green, goal),
			new TaskOccurrenceFact(id, TaskOccurrenceStatus.Completed, at));
		var known = Wire(await Recurring.Fact(id.TaskId, "2026-11-13", Ct));
		known.GetProperty("classificationAtCompletion").GetString().Should().Be("Green");
		known.GetProperty("goalIdAtCompletion").GetGuid().Should().Be(goal);
		Wire(await Recurring.Fact(id.TaskId, "2026-11-13", Ct)).EnumerateObject().Select(p => p.Name).Should().NotContain(["classificationAtCompletion", "goalIdAtCompletion"]);
	}
}
