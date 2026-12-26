using System.Text.Json;
using FluentAssertions;
using OwnPlanner.Application.Chat;

namespace OwnPlanner.Infrastructure.Tests.Adapters;

/// <summary>Scripted dialogs prove routing, arguments and permissions; they do not evaluate live-model choices.</summary>
public sealed partial class ChatSkillOrchestrationTests
{
	private static string Json(object? value) => JsonSerializer.Serialize(value);
	private static string AgentDone() => Final(Json(new { summary = "Done", warnings = Array.Empty<string>(), unresolvedQuestions = Array.Empty<string>(), proposedPlan = Array.Empty<object>() }));

	[Theory] // TASK-COLOR-02
	[InlineData(PlanningMode.WeekPlanning)]
	[InlineData(PlanningMode.DayWork)]
	public async Task ExplicitColorCommand_WritesWithoutRequiringAGoal(PlanningMode mode)
	{
		var id = Guid.NewGuid();
		using var provider = new ScriptedProvider(Calls(Call("taskitem_set_classification", new { id, classification = "Red" })), Final("Marked red"));
		var mcp = new RecordingMcpAdapter();
		await using var adapter = CreateAdapter(provider, mcp, mode);
		await adapter.GetResponse("Make that task red", TestContext.Current.CancellationToken);
		var call = mcp.Arguments.Should().ContainSingle().Subject;
		call.Tool.Should().Be("taskitem_set_classification");
		Json(call.Values!["classification"]).Should().Be("\"Red\"");
	}

	[Theory] // TASK-COLOR-12
	[InlineData(PlanningMode.Reflection)]
	[InlineData(PlanningMode.SystemAnalysis)]
	[InlineData(PlanningMode.GlobalPlanning)]
	public async Task ModesWithoutTaskProgress_CannotRecolorDirectly(PlanningMode mode)
	{
		using var provider = new ScriptedProvider(Calls(Call("taskitem_set_classification", new { id = Guid.NewGuid(), classification = "Red" })), Final("Not available here"));
		var mcp = new RecordingMcpAdapter();
		await using var adapter = CreateAdapter(provider, mcp, mode);
		await adapter.GetResponse("Make that task red", TestContext.Current.CancellationToken);
		mcp.Calls.Should().BeEmpty();
		Names(provider.Requests[0]).Should().NotContain("taskitem_set_classification");
		provider.Requests[1].ToString().Should().Contain("not permitted for this model request");
	}

	[Fact] // TASK-COLOR-01, TASK-COLOR-02
	public async Task QuickCaptureAndDiscussion_CarryTheRuleAndLeaveColorAlone()
	{
		using var provider = new ScriptedProvider(Calls(Call("taskitem_create", new { title = "Protect our savings", taskListId = Guid.NewGuid() })),
			Final("Added"), Final("It may be red if it keeps what you have. Do you want me to mark it?"));
		var mcp = new RecordingMcpAdapter();
		await using var adapter = CreateAdapter(provider, mcp, PlanningMode.DayWork);
		await adapter.GetResponse("Add: protect our savings", TestContext.Current.CancellationToken);
		await adapter.GetResponse("Should this task be red?", TestContext.Current.CancellationToken);
		mcp.Arguments.Should().ContainSingle().Which.Values!.Keys.Should().NotContain("classification");
		foreach (var mode in new[] { PlanningMode.General, PlanningMode.GlobalPlanning, PlanningMode.WeekPlanning, PlanningMode.DayWork, PlanningMode.Reflection })
			ModeConfig.All[mode].SystemPrompt.Should().Contain(TaskClassificationGuidance.Instructions);
		TaskClassificationGuidance.Instructions.Should().Contain("never authorizes a write").And.Contain("Never ask about color during task capture");
	}

	[Theory] // TASK-COLOR-02
	[InlineData("Green")]
	[InlineData(null)]
	public async Task GlobalPlanningDelegation_PassesOnlyTheUsersColor(string? color)
	{
		var list = Guid.NewGuid();
		var objective = color is null ? "Create the launch task" : "Create the launch task; the user chose Green for it";
		object create = color is null ? new { title = "Launch", taskListId = list } : new { title = "Launch", taskListId = list, classification = color };
		using var provider = new ScriptedProvider(Calls(Call("task_planning_agent_call", new { objective, behavior = "execution" })),
			Calls(Call("taskitem_create", create)), AgentDone(), Final("Created"));
		var mcp = new RecordingMcpAdapter();
		await using var adapter = CreateAdapter(provider, mcp, PlanningMode.GlobalPlanning);
		await adapter.GetResponse(objective, TestContext.Current.CancellationToken);
		var values = mcp.Arguments.Should().ContainSingle(c => c.Tool == "taskitem_create").Which.Values!;
		if (color is null) values.Keys.Should().NotContain("classification");
		else Json(values["classification"]).Should().Be("\"Green\"");
		mcp.Calls.Should().NotContain("taskitem_set_classification");
		Names(provider.Requests[1]).Should().Contain("taskitem_set_classification");
		provider.Requests[1].GetProperty("systemInstruction").ToString().Should().Contain("never choose, infer or suggest a color");
	}

	[Fact] // TASK-COLOR-02
	public async Task ProposalDelegation_CannotRecolor()
	{
		using var provider = new ScriptedProvider(Calls(Call("task_planning_agent_call", new { objective = "Discuss colors", behavior = "proposal" })),
			Calls(Call("taskitem_set_classification", new { id = Guid.NewGuid(), classification = "Green" })), AgentDone(), Final("Suggestions only"));
		var mcp = new RecordingMcpAdapter();
		await using var adapter = CreateAdapter(provider, mcp, PlanningMode.GlobalPlanning);
		await adapter.GetResponse("What colors could these tasks have?", TestContext.Current.CancellationToken);
		mcp.Calls.Should().BeEmpty();
		Names(provider.Requests[1]).Should().NotContain("taskitem_set_classification");
	}
}
