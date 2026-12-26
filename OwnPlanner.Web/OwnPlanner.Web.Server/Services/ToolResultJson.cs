using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Mcp.Tools;

namespace OwnPlanner.Web.Server.Services;

/// <summary>
/// Serializer options for tool results sent back to the model. Trims context-only noise so large
/// list results don't dominate the chat context:
/// <list type="bullet">
/// <item>null fields are omitted except <c>TaskItemDto.DueAt</c>, which explicitly confirms a cleared deadline — note
/// this drops nulls only, not empty strings;</item>
/// <item>the audit timestamps <c>CreatedAt</c>/<c>UpdatedAt</c> are dropped — they are never used by the
/// model (ordering happens server-side). Functional dates such as <c>dueAt</c>/<c>focusAt</c> are kept,
/// in ISO 8601.</item>
/// <item>non-ASCII is emitted as UTF-8 rather than <c>\uXXXX</c> escapes, so Cyrillic and other
/// scripts cost ~2 bytes per character instead of 6. Output is JSON over MCP, not HTML, so relaxed
/// escaping is safe (control characters are still escaped).</item>
/// </list>
/// This only affects what the model sees; the web/UI path serializes DTOs through its own pipeline.
/// </summary>
internal static class ToolResultJson
{
	public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
	{
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		// Domain occurrence facts are returned directly by some tools; keep the contract names there too.
		Converters = { new JsonStringEnumConverter<TaskClassification>() },
		TypeInfoResolver = new DefaultJsonTypeInfoResolver
		{
			Modifiers = { DropAuditTimestamps, TaskToolSerialization.KeepTaskDeadline }
		}
	};

	private static void DropAuditTimestamps(JsonTypeInfo typeInfo)
	{
		if (typeInfo.Kind != JsonTypeInfoKind.Object)
			return;

		for (var i = typeInfo.Properties.Count - 1; i >= 0; i--)
		{
			var name = typeInfo.Properties[i].Name;
			if (string.Equals(name, "createdAt", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(name, "updatedAt", StringComparison.OrdinalIgnoreCase))
			{
				typeInfo.Properties.RemoveAt(i);
			}
		}
	}
}
