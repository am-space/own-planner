namespace OwnPlanner.Domain.Tasks;

/// <summary>
/// What finishing a task contributes to the user. The numeric values are persisted and must not be renumbered.
/// Unrelated to <see cref="TaskList.Color"/>, which only styles a list.
/// </summary>
public enum TaskClassification
{
	/// <summary>The user has not decided yet.</summary>
	Undecided = 0,
	/// <summary>Moves the user toward a result.</summary>
	Green = 1,
	/// <summary>Keeps what is already achieved.</summary>
	Red = 2,
	/// <summary>The user explicitly declined to classify the task.</summary>
	Excluded = 3
}

/// <summary>Explicit mapping between classifications and their stable external contract names.</summary>
public static class TaskClassificationNames
{
	/// <summary>Safe validation message listing the accepted names.</summary>
	public const string Expected = "classification must be Undecided, Green, Red or Excluded.";

	public static string ToContractName(this TaskClassification classification) => classification switch
	{
		TaskClassification.Undecided => "Undecided",
		TaskClassification.Green => "Green",
		TaskClassification.Red => "Red",
		TaskClassification.Excluded => "Excluded",
		_ => throw new ArgumentOutOfRangeException(nameof(classification))
	};

	/// <summary>Accepts only the four exact contract names; numeric stand-ins and other text are rejected.</summary>
	public static bool TryParse(string? name, out TaskClassification classification)
	{
		(var known, classification) = name switch
		{
			"Undecided" => (true, TaskClassification.Undecided),
			"Green" => (true, TaskClassification.Green),
			"Red" => (true, TaskClassification.Red),
			"Excluded" => (true, TaskClassification.Excluded),
			_ => (false, default)
		};
		return known;
	}
}
