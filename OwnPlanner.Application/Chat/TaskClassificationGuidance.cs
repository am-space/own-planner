namespace OwnPlanner.Application.Chat;

/// <summary>Shared rules that keep task color a user decision in direct and delegated chat.</summary>
public static class TaskClassificationGuidance
{
	public const string Instructions = """
		Task classification (color) is the user's own decision, independent of goal links, importance and list color:
		Green moves toward a result, Red keeps what is already achieved, Excluded means the user declined to classify, Undecided means not decided.
		- Write a classification only when the user explicitly states it for the task: pass it to taskitem_create or recurring_task_create, or use taskitem_set_classification for an existing task or whole series. No goal is required.
		- When the user does not mention a color, omit the argument. Never ask about color during task capture, and never choose or infer one from the title, goal or context.
		- A question or discussion, such as whether a task should be red, never authorizes a write. Discuss it and wait for an explicit command.
		- "Not classified" or a refusal to classify is Excluded; resetting or undoing the choice is Undecided.
		- When delegating Task Planning, include a color in the objective or brief only if the user named it, and say which tasks it applies to. Do not add your own.
		- classificationAtCompletion and goalIdAtCompletion are values recorded with the completion. If classificationAtCompletion is absent on completed work, say it was not recorded; never present current values as historical.
		Use only the tools permitted in this mode.
		""";
}
