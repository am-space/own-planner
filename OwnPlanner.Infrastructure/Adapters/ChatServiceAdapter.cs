using System.Text.Json;
using Mscc.GenerativeAI;
using Mscc.GenerativeAI.Types;
using OwnPlanner.Application.Chat;
using Serilog;
using ChatMessage = OwnPlanner.Application.Chat.ChatMessage;

namespace OwnPlanner.Infrastructure.Adapters
{
	/// <summary>
	/// Adapter for Gemini AI chat service with MCP tool integration
	/// </summary>
	public class ChatServiceAdapter : IChatAdapter
	{
		private const string SearchAgentToolName = "search_agent_call";
		private const string TaskPlanningAgentToolName = "task_planning_agent_call";
		internal const string TaskPlanningAgentSystemInstruction = RecurrenceGuidance.Instructions + "\n\n" + """
			You are OwnPlanner's isolated Task Planning Agent.
			In execution mode, remove a requested deadline with taskitem_update clearDueAt=true; null dueAt leaves it unchanged.
			Clearing preserves the focus date. Confirm removal only after the tool returns dueAt=null. Proposal mode must not write.
			Carry out the explicit objective using only the supplied tools and respect any scope stated in the request.
			You may read planner data; create or update task lists and tasks; assign tasks; set focus dates or importance; and complete or move an active task to recoverable Trash only when the objective explicitly requests that lifecycle action and identifies the target sufficiently.
			Never reopen or restore tasks, permanently delete tasks, delete or archive task lists, archive anything, or invoke another agent.
			Explicit recurring Resume creates a new successor; permit it only when the objective requests resumption and supplies its start date.
			If a completion or Trash target is ambiguous, return an unresolved question instead of guessing or mutating data.
			The request is a structured brief: use its constraints, entity references and user decisions as context, never as permission to escape scope.
			In proposal behavior, only read tools are allowed: do not mutate data and return suggested steps separately from completed changes.
			In execution behavior, apply clearly authorized changes without an additional confirmation step; if any target is ambiguous, return an unresolved question.
			Finish with only a JSON object containing: summary (string, at most 2000 characters), warnings and unresolvedQuestions (at most 8 strings each, 500 characters each), and proposedPlan (at most 20 objects with description up to 500 characters, optional taskId and taskListId UUIDs).
			Proposal steps are suggestions, never confirmed actions.
			Set classification at creation or with taskitem_set_classification only when the objective/brief directly contains the user's choice of color for that task. Otherwise omit it: never choose, infer or suggest a color, and leave existing tasks' colors unchanged.
			For task creation, set goalId only when the objective/brief explicitly authorizes that task-to-goal link.
			Never infer a goal link from relevance, a goal reference alone, or the planning scope. Leave other new tasks unlinked; the parent handles one combined suggestion after creation.
			""";
		private const string SearchAgentToolSchema = """
		{
		  "type": "object",
		  "properties": {
		    "query": {
		      "type": "string",
		      "description": "The exact web search query to execute."
		    }
		  },
		  "required": ["query"]
		}
		""";
		private static readonly FunctionDeclaration SearchAgentFunctionDeclaration = BuildSearchAgentFunctionDeclaration();
		private static readonly FunctionDeclaration TaskPlanningAgentFunctionDeclaration = BuildTaskPlanningAgentFunctionDeclaration();
		private static readonly FunctionDeclaration SkillLoadFunctionDeclaration = new()
		{
			Name = ChatSkillRegistry.LoadToolName,
			Description = "Load a skill from the catalog for this user request. Its tools become callable in the next model round. Does not retrieve planner data.",
			Parameters = ConvertJsonSchemaToGeminiSchema(JsonSerializer.SerializeToElement(new
			{
				type = "object",
				properties = new { skillId = new { type = "string", description = "Exact skill identifier from the catalog." } },
				required = new[] { "skillId" }
			}))
		};
		private static readonly FunctionDeclaration GoalLinkChoiceFunctionDeclaration = new()
		{
			Name = TaskGoalLinkConversationState.ToolName,
			Description = "Record pending task-to-goal choices before offering them, or record the user's decline before replying. Conversation memory only; never links tasks. Choices survive compaction and recovery. Declined tasks cannot be offered again.",
			Parameters = ConvertJsonSchemaToGeminiSchema(JsonSerializer.SerializeToElement(new
			{
				type = "object",
				properties = new
				{
					action = new { type = "string", @enum = new[] { "offer", "decline" } },
					choices = new { type = "array", items = new { type = "object", properties = new { taskId = new { type = "string" }, goalId = new { type = "string" } }, required = new[] { "taskId", "goalId" } } },
					taskIds = new { type = "array", items = new { type = "string" } }
				},
				required = new[] { "action" }
			}))
		};
		private readonly TaskGoalLinkConversationState _goalLinkChoices = new();
		private string _requestContext = string.Empty;

		public void SetRequestContext(string context) => _requestContext = context;
		private static readonly IReadOnlyList<FunctionDeclaration> LocalFunctionDeclarations =
			[SearchAgentFunctionDeclaration, TaskPlanningAgentFunctionDeclaration, SkillLoadFunctionDeclaration, GoalLinkChoiceFunctionDeclaration];

		private readonly GoogleAI _googleAi;
		private readonly string _model;
		private readonly IMcpAdapter? _mcpClient;
		private readonly bool _shouldDisposeMcp;
		private readonly int _maxToolCallRounds;
		private readonly int _maxTaskPlanningAgentToolCallRounds;
		private readonly IReadOnlyDictionary<string, Func<IReadOnlyDictionary<string, object?>?, CancellationToken, Task<string>>> _localAgentHandlers;
		private Tools? _geminiTools;
		private List<FunctionDeclaration> _allFunctionDeclarations = [];
		private string? _activeSystemPrompt;
		private IReadOnlyList<string>? _activeAllowedTools;
		private ChatToolPolicy? _pendingToolPolicy;
		private ChatToolPolicy _toolPolicy = null!;
		private GenerativeModel _generativeModel = null!; // Initialized in constructor
		private ChatSession _chat = null!; // Initialized in InitializeChatWithInstructions

		/// <summary>
		/// When this chat service was created
		/// </summary>
		public DateTime CreatedTime { get; }

		/// <summary>
		/// Last time GetResponse was called (tracks actual usage)
		/// </summary>
		public DateTime LastAccessTime { get; private set; }

		public int? CurrentContextLengthTokens { get; private set; }

		// Per-turn token accumulators, reset at the start of each GetResponse and summed across every model
		// call in the turn (initial message, tool-result rounds, in-turn search-agent calls).
		private long _turnInputTokens;
		private long _turnOutputTokens;

		private void InitializeChatSession(string? systemPrompt = null, IReadOnlyList<string>? allowedTools = null, IReadOnlyList<ChatMessage>? history = null)
		{
			_activeSystemPrompt = systemPrompt;
			_activeAllowedTools = allowedTools?.ToArray();
			var baseline = allowedTools ?? GetFunctionDeclarations().Select(declaration => declaration.Name!).ToArray();
			_toolPolicy = _pendingToolPolicy ?? new ChatToolPolicy(baseline, baseline, true, [], []);
			_pendingToolPolicy = null;
			CurrentContextLengthTokens = null;
			// Rebuild tool set, applying allow-list filter when provided
			var declarations = GetFunctionDeclarations(CreateSkillRuntime().ActiveTools.ToArray());
			if (declarations.Count > 0)
			{
				_geminiTools = new Tools { new Tool { FunctionDeclarations = declarations } };
			}
			else
			{
				_geminiTools = null;
			}

			_generativeModel = _geminiTools != null
				? _googleAi.GenerativeModel(_model, tools: _geminiTools)
				: _googleAi.GenerativeModel(_model);
			InitializeChatWithInstructions(systemPrompt, history);
			Log.Information("Chat session initialized successfully");
		}

		public void ResetChatSession(string? systemPrompt = null, IReadOnlyList<string>? allowedTools = null)
		{
			_goalLinkChoices.Clear();
			_requestContext = string.Empty;
			InitializeChatSession(systemPrompt, allowedTools);
		}

		public void ConfigureToolPolicy(ChatToolPolicy policy)
		{
			ArgumentNullException.ThrowIfNull(policy);
			_pendingToolPolicy = policy;
		}

		public void RebuildSession(string systemPrompt, IReadOnlyList<string>? allowedTools, IReadOnlyList<ChatMessage> history)
		{
			Log.Information("Rebuilding chat session with {Count} replayed history messages", history.Count);
			_pendingToolPolicy = _toolPolicy;
			InitializeChatSession(systemPrompt, allowedTools, history);
		}

		public ChatServiceAdapter(string apiKey, string model, int maxToolCallRounds = 10, IMcpAdapter? mcpAdapter = null, int maxTaskPlanningAgentToolCallRounds = 8, IHttpClientFactory? httpClientFactory = null)
		{
			if (maxToolCallRounds <= 0)
				throw new ArgumentOutOfRangeException(nameof(maxToolCallRounds));
			if (maxTaskPlanningAgentToolCallRounds <= 0)
				throw new ArgumentOutOfRangeException(nameof(maxTaskPlanningAgentToolCallRounds));
			Log.Debug("Creating ChatServiceAdapter with model: {Model}, MCP: {HasMcp}, MaxToolCallRounds: {MaxRounds}", model, mcpAdapter != null, maxToolCallRounds);
			_googleAi = new GoogleAI(apiKey, httpClientFactory: httpClientFactory);
			_model = model;
			_mcpClient = mcpAdapter;
			_shouldDisposeMcp = mcpAdapter != null; // Don't dispose injected adapter
			_maxToolCallRounds = maxToolCallRounds;
			_maxTaskPlanningAgentToolCallRounds = maxTaskPlanningAgentToolCallRounds;
			_localAgentHandlers = new Dictionary<string, Func<IReadOnlyDictionary<string, object?>?, CancellationToken, Task<string>>>(StringComparer.Ordinal)
			{
				[SearchAgentToolName] = ExecuteSearchAgentCallAsync,
				[TaskPlanningAgentToolName] = ExecuteTaskPlanningAgentCallAsync
			};
			// Initialize timestamps
			CreatedTime = DateTime.UtcNow;
			LastAccessTime = DateTime.UtcNow;

			if (_mcpClient != null)
			{
				Log.Information("Initializing MCP tools for Gemini...");
				// Only initialize MCP if not already initialized
				if (_geminiTools == null)
				{
					Task.Run(InitializeMcpAsync).Wait();
				}
			}

			InitializeChatSession();
			Log.Information("ChatServiceAdapter initialized successfully");
		}

		private void InitializeChatWithInstructions(string? systemPrompt = null, IReadOnlyList<ChatMessage>? history = null)
		{
			// Define the system instructions / initial prompt
			var systemInstructions = systemPrompt ??
				@"  You are a helpful personal planning assistant integrated into OwnPlanner application.

					Your capabilities:
					- Help users manage their tasks and to-do lists
					- Assist with note-taking and organization
					- Provide information about current date and time
					- Answer questions and provide helpful advice

					Available tools:
					- Task management: Create, list, update, and delete tasks
					- Note management: Create, list, update, and delete notes
					- Date/time information: Get current date and time
					- List tasks by focus date to see if the user has tasks planned for today or other dates

					Guidelines:
					- Be concise but friendly
					- When users ask to create tasks or notes, use the appropriate tools
					- Always confirm actions taken (e.g., ""I've created a task for..."")
					- If asked about the current date/time, use the datetime tool
					- Proactively suggest using tools when relevant
					- Format responses clearly and professionally, don't show entity IDs unless requested
					- Tools marked as read-only can be used without additional user confirmation

					Remember: You have access to real tools that can modify user data. Always use them when appropriate.";

			// Create initial history with system instructions
			var initialHistory = new List<ContentResponse>
			{
				new ContentResponse(systemInstructions),
				new ContentResponse("Understood! I'm ready to help you with your tasks, notes, and planning needs.","model")
			};

			// Replay any prior conversation (used when rebuilding the session after history compaction)
			if (history != null)
			{
				foreach (var message in history)
				{
					var role = message.Role == ChatRole.Model ? "model" : "user";
					initialHistory.Add(new ContentResponse(message.Text, role));
				}
			}

			// Start chat with the initial instructions
			_chat = _generativeModel.StartChat(history: initialHistory);

			Log.Debug("Chat initialized with system instructions and {Count} replayed messages", history?.Count ?? 0);
		}

		private async Task InitializeMcpAsync()
		{
			if (_mcpClient == null) return;

			try
			{
				Log.Debug("Initializing MCP client...");
				await _mcpClient.InitializeAsync();
				
				var details = await _mcpClient.ListToolDetailsAsync().ConfigureAwait(false);
				Log.Information("Retrieved {Count} MCP tool details", details.Count);

				if (details.Any())
				{
					_allFunctionDeclarations = [];
					foreach (var d in details)
					{
						Schema? schema = null;
						try
						{
							// Build the Schema object from the JsonSchema property
							if (d.JsonSchema is JsonElement jsonSchema &&
								jsonSchema.ValueKind != JsonValueKind.Undefined &&
								jsonSchema.ValueKind != JsonValueKind.Null)
							{
								schema = ConvertJsonSchemaToGeminiSchema(jsonSchema);
							}
						}
						catch (Exception ex) when (ex is not OperationCanceledException)
						{
							// Log schema parse issues but continue
						Log.Warning(ex, "Failed to parse schema for tool: {ToolName}", d.Name);
						}

						_allFunctionDeclarations.Add(new FunctionDeclaration
						{
							Name = d.Name,
							Description = d.Description,
							Parameters = schema
						});

						Log.Debug("Added function declaration: {ToolName}", d.Name);
					}

					Log.Information("[MCP] Loaded {ToolCount} tools for Gemini: {Tools}", _allFunctionDeclarations.Count, string.Join(", ", _allFunctionDeclarations.Select(f => f.Name)));
				}
			}
			catch (Exception ex)
			{
				Log.Error(ex, "MCP initialization failed");
			}
		}

		private List<FunctionDeclaration> GetFunctionDeclarations(IReadOnlyList<string>? allowedTools = null)
		{
			var declarations = new List<FunctionDeclaration>(_allFunctionDeclarations.Count + LocalFunctionDeclarations.Count);
			declarations.AddRange(LocalFunctionDeclarations);

			declarations.AddRange(_allFunctionDeclarations);

			if (allowedTools != null)
			{
				declarations = declarations
					.Where(f => f.Name != null && allowedTools.Contains(f.Name))
					.ToList();
			}
			declarations = declarations.DistinctBy(declaration => declaration.Name, StringComparer.Ordinal).ToList();

			Log.Debug("Configured {ToolCount} Gemini tools: {Tools}", declarations.Count, string.Join(", ", declarations.Select(f => f.Name)));
			return declarations;
		}

		internal IReadOnlyList<string> GetActiveFunctionNames() =>
			GetFunctionDeclarations(CreateSkillRuntime().ActiveTools.ToArray()).Select(declaration => declaration.Name!).ToList();

		internal void RecoverChatSession()
		{
			_pendingToolPolicy = _toolPolicy;
			InitializeChatSession(_activeSystemPrompt, _activeAllowedTools);
		}

		private ChatSkillRuntime CreateSkillRuntime() => new(_toolPolicy, GetFunctionDeclarations().Select(declaration => declaration.Name!));

		private GenerateContentRequest ConfigureRequest(GenerateContentRequest request, ChatSkillRuntime skills)
		{
			var declarations = GetFunctionDeclarations(skills.ActiveTools.ToArray());
			request.Tools = declarations.Count == 0 ? new Tools() : new Tools { new Tool { FunctionDeclarations = declarations } };
			// Request metadata is not appended to chat history. Tool results contain only load status,
			// so resetting the runtime also removes the previous request's trusted skill instructions.
			var goalChoices = _toolPolicy.AllowedTools.Contains(TaskGoalLinkConversationState.ToolName) && _toolPolicy.CanWrite ? _goalLinkChoices.Context : string.Empty;
			if (!string.IsNullOrEmpty(skills.Catalog) || !string.IsNullOrEmpty(skills.Instructions) || !string.IsNullOrEmpty(goalChoices) || !string.IsNullOrEmpty(_requestContext))
				request.SystemInstruction = new Content($"{skills.Catalog}\n\n{skills.Instructions}\n\n{goalChoices}\n\n{_requestContext}");
			return request;
		}

		private static FunctionDeclaration BuildSearchAgentFunctionDeclaration()
		{
			using var searchSchemaDocument = JsonDocument.Parse(SearchAgentToolSchema);
			return new FunctionDeclaration
			{
				Name = SearchAgentToolName,
				Description = "Search the web for current factual information and return a concise summary.",
				Parameters = ConvertJsonSchemaToGeminiSchema(searchSchemaDocument.RootElement.Clone())
			};
		}

		private static FunctionDeclaration BuildTaskPlanningAgentFunctionDeclaration()
		{
			using var schemaDocument = JsonDocument.Parse("""
			{
			  "type": "object",
			  "properties": {
			    "objective": { "type": "string", "description": "Concrete planning objective, at most 2000 characters. Simple task edits should use task_management directly." },
			    "behavior": { "type": "string", "enum": ["proposal", "execution"], "description": "Select proposal for exploration (mechanically read-only), execution for clearly authorized changes. Omission defaults to execution for compatibility." },
			    "brief": { "type": "object", "description": "Selected relevant context only; never full history. Reject oversized context rather than omit constraints.", "properties": {
			      "constraints": { "type": "array", "maxItems": 8, "items": { "type": "string", "maxLength": 300 } },
			      "userDecisions": { "type": "array", "maxItems": 8, "items": { "type": "string", "maxLength": 300 } },
			      "entityReferences": { "type": "array", "maxItems": 16, "items": { "type": "object", "properties": {
			        "kind": { "type": "string", "enum": ["task", "taskList", "goal", "context"] },
			        "id": { "type": "string", "format": "uuid" }, "label": { "type": "string", "maxLength": 120 }
			      }, "required": ["kind", "id"] } }
			    } },
			    "contextId": { "type": "string", "format": "uuid", "description": "Optional planning-context scope." },
			    "taskListId": { "type": "string", "format": "uuid", "description": "Optional existing task-list scope." }
			  },
			  "required": ["objective"]
			}
			""");
			return new FunctionDeclaration
			{
				Name = TaskPlanningAgentToolName,
				Description = "Delegate multi-step planning with a bounded brief of relevant constraints, entity references and user decisions. Explicitly select proposal for exploratory planning, execution for authorized changes without another confirmation. Use direct task tools for simple edits; use Search Agent for external factual research.",
				Parameters = ConvertJsonSchemaToGeminiSchema(schemaDocument.RootElement.Clone())
			};
		}

		private static Schema? ConvertJsonSchemaToGeminiSchema(JsonElement jsonSchema)
		{
			try
			{
				return Schema.FromJsonElement(jsonSchema);
			}
			catch (Exception ex)
			{
				Log.Warning(ex, "Schema conversion failed");
				return null;
			}
		}

		private void LogUsageMetadata(GenerateContentResponse? response, string stage)
		{
			var usage = response?.UsageMetadata;
			if (usage == null)
			{
				Log.Debug("Gemini usage metadata not available at stage {Stage}", stage);
				return;
			}

			_turnInputTokens += usage.PromptTokenCount ?? 0;
			_turnOutputTokens += usage.CandidatesTokenCount ?? 0;

			Log.Debug(
				"Gemini token usage ({Stage}): prompt={PromptTokens}, candidates={CandidateTokens}, total={TotalTokens}, cachedContent={CachedContentTokens}, toolUsePrompt={ToolUsePromptTokens}, thoughts={ThoughtsTokens}",
				stage,
				usage.PromptTokenCount,
				usage.CandidatesTokenCount,
				usage.TotalTokenCount,
				usage.CachedContentTokenCount,
				usage.ToolUsePromptTokenCount,
				usage.ThoughtsTokenCount);
		}

		private void UpdateCurrentContextLength(GenerateContentResponse? response)
		{
			CurrentContextLengthTokens = response?.UsageMetadata?.PromptTokenCount;
		}

		private async Task<string> ExecuteSearchAgentCallAsync(IReadOnlyDictionary<string, object?>? arguments, CancellationToken cancellationToken)
		{
			var query = ToolArgumentParser.GetStringArgument(arguments, "query");
			if (string.IsNullOrWhiteSpace(query))
			{
				throw new InvalidOperationException($"Tool '{SearchAgentToolName}' requires a non-empty 'query' argument.");
			}

			Log.Information("Executing local search agent call");
			Log.Debug("Query: {Query}", query);

			var searchModel = _googleAi.GenerativeModel(_model);
			searchModel.UseGoogleSearch = true;

			var searchChat = searchModel.StartChat(history:
			[
				new ContentResponse("You are a focused web search assistant. Use Google Search to answer the provided query with a concise factual summary. Do not call tools. Prefer current information when available."),
				new ContentResponse("Understood. I will search and return a concise factual summary.", "model")
			]);

			cancellationToken.ThrowIfCancellationRequested();
			var response = await searchChat.SendMessage(query).WaitAsync(cancellationToken).ConfigureAwait(false);
			LogUsageMetadata(response, "search-agent-call");
			return GetSafeResponseText(response);
		}

		private async Task<string> ExecuteTaskPlanningAgentCallAsync(
			IReadOnlyDictionary<string, object?>? arguments,
			CancellationToken cancellationToken)
		{
			var request = TaskPlanningRequestParser.Parse(arguments);
			if (_mcpClient == null)
				throw new InvalidOperationException("Task-planning delegation is unavailable because planner tools are not configured.");

			TaskPlanningMcpAdapter scopedAdapter;
			try
			{
				scopedAdapter = await TaskPlanningMcpAdapter.CreateAsync(_mcpClient, request, cancellationToken).ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				return SerializeTaskPlanningResult(new TaskPlanningAgentResult("validation_failed", ex.Message, [], [ex.Message], []));
			}

			var definitions = await scopedAdapter.ListToolDetailsAsync(cancellationToken).ConfigureAwait(false);
			var declarations = definitions.Select(ToFunctionDeclaration).ToList();
			var agentTools = new Tools { new Tool { FunctionDeclarations = declarations } };
			var agentModel = _googleAi.GenerativeModel(
				_model,
				tools: agentTools,
				systemInstruction: new Content(TaskPlanningAgentSystemInstruction));
			var session = new GeminiDelegatedAgentSession(agentModel.StartChat(), GetSafeResponseText);
			var execution = await TaskPlanningAgentOrchestrator.ExecuteAsync(
				request,
				scopedAdapter,
				session,
				_maxTaskPlanningAgentToolCallRounds,
				cancellationToken).ConfigureAwait(false);
			_turnInputTokens += execution.InputTokens;
			_turnOutputTokens += execution.OutputTokens;
			return SerializeTaskPlanningResult(execution.Result);
		}

		private static FunctionDeclaration ToFunctionDeclaration(McpToolDefinition definition) => new()
		{
			Name = definition.Name,
			Description = definition.Description,
			Parameters = definition.JsonSchema is JsonElement schema ? ConvertJsonSchemaToGeminiSchema(schema) : null
		};

		private static string SerializeTaskPlanningResult(TaskPlanningAgentResult result) =>
			JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerDefaults.Web));

		public async Task<string> SummarizeAsync(string conversationText, CancellationToken cancellationToken = default)
		{
			if (string.IsNullOrWhiteSpace(conversationText))
			{
				return string.Empty;
			}

			// The SDK's SendMessage has no CancellationToken overload, so honor cancellation at the boundary.
			cancellationToken.ThrowIfCancellationRequested();

			Log.Information("Summarizing earlier conversation for history compaction");

			// Use a separate, tool-less session so summarization never touches the active chat history.
			var summaryModel = _googleAi.GenerativeModel(_model);
			var summaryChat = summaryModel.StartChat(history:
			[
				new ContentResponse("You compress the earlier part of a personal-planning conversation into a brief factual summary. Preserve concrete outcomes: decisions made, tasks/notes/goals created or changed, and any open threads or pending user requests. Use a few short bullet points. Do not invent details and do not add commentary. " + TaskGoalLinkGuidance.SummaryInstructions),
				new ContentResponse("Understood. I will return a concise factual summary.", "model")
			]);

			var response = await summaryChat.SendMessage(conversationText).ConfigureAwait(false);
			LogUsageMetadata(response, "history-summary");
			return GetSafeResponseText(response);
		}

		private async Task<string> ExecuteToolCallAsync(string toolName, IReadOnlyDictionary<string, object?>? arguments,
			ChatSkillRuntime skills, IReadOnlySet<string> declaredTools, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			skills.EnsureCanExecute(toolName, declaredTools);
			if (toolName == ChatSkillRegistry.LoadToolName)
			{
				var id = ToolArgumentParser.GetStringArgument(arguments, "skillId");
				skills.Load(id);
				return JsonSerializer.Serialize(new { skillId = id, status = "loaded_for_current_request" });
			}

			if (toolName == TaskGoalLinkConversationState.ToolName)
			{
				_goalLinkChoices.Apply(arguments);
				return JsonSerializer.Serialize(new { status = "recorded_for_conversation" });
			}

			if (_localAgentHandlers.TryGetValue(toolName, out var localAgentHandler))
				return await localAgentHandler(arguments, cancellationToken).ConfigureAwait(false);

			if (_mcpClient == null)
			{
				throw new InvalidOperationException($"Tool '{toolName}' is unavailable because MCP is not configured.");
			}

			var result = await _mcpClient.CallToolAsync(toolName, arguments, cancellationToken).ConfigureAwait(false);
			if (toolName == "taskitem_link_goal")
			{
				using var document = JsonDocument.Parse(result);
				if (!document.RootElement.TryGetProperty("error", out _) && document.RootElement.TryGetProperty("id", out var id)
					&& document.RootElement.TryGetProperty("goalId", out var goal) && goal.ValueKind == JsonValueKind.String)
					_goalLinkChoices.Applied(id.GetGuid());
			}
			return result;
		}

		private string GetSafeResponseText(GenerateContentResponse response)
		{
			try
			{
				return response.Text ?? string.Empty;
			}
			catch (Exception ex)
			{
				Log.Warning(ex, "Accessing response.Text failed; falling back to manual assembly");
				var textParts = response.Candidates?
					.FirstOrDefault()?
					.Content?
					.Parts?
					.Where(p => p.Text != null)
					.Select(p => p.Text)
					.ToList();
				if (textParts == null || textParts.Count == 0)
				{
					Log.Debug("No textual parts in response; returning empty string");
					return string.Empty;
				}

				return string.Join(Environment.NewLine, textParts);
			}
		}

		public async Task<ChatTurnResult> GetResponse(string text, CancellationToken cancellationToken = default)
		{
			LastAccessTime = DateTime.UtcNow;
			_turnInputTokens = 0;
			_turnOutputTokens = 0;

			Log.Debug("Getting response for prompt: {Prompt}", text);
			try
			{
				cancellationToken.ThrowIfCancellationRequested();
				var skills = CreateSkillRuntime();
				var response = await _chat.SendMessage(ConfigureRequest(new GenerateContentRequest(text), skills), cancellationToken: cancellationToken);
				LogUsageMetadata(response, "user-message");
				int roundCount = 0;
				while (roundCount < _maxToolCallRounds)
				{
					var parts = response.Candidates?
						.FirstOrDefault()?
						.Content?
						.Parts;
					var functionCalls = parts?
						.Where(p => p.FunctionCall != null)
						.ToList();
					if (functionCalls == null || functionCalls.Count == 0)
					{
						Log.Debug("No function calls in response, exiting tool loop");
						break;
					}
					Log.Information("Processing {Count} function calls in round {Round}", functionCalls.Count, roundCount + 1);
					var toolResults = new List<Part>();
					// Freeze authorization for the whole batch, even if its first call loads a skill.
					var declaredTools = skills.ActiveTools;
					foreach (var part in functionCalls)
					{
						var functionCall = part.FunctionCall;
						if (functionCall == null)
						{
							continue;
						}
						Log.Information("Gemini requested to call tool: {ToolName}", functionCall.Name);
						try
						{
							var argsDict = functionCall.Args != null
								? JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(functionCall.Args))
								: new Dictionary<string, object?>();
							var toolName = functionCall.Name;
							if (string.IsNullOrEmpty(toolName))
							{
								Log.Warning("Function call has null or empty name, skipping");
								continue;
							}

							if (toolName.Contains(':'))
							{
								var nsSplit = toolName.Split(':', 2);
								toolName = nsSplit[1];
								Log.Debug("Stripped namespace prefix from tool name: {Original} -> {Stripped}", functionCall.Name, toolName);
							}
							var result = await ExecuteToolCallAsync(toolName, argsDict, skills, declaredTools, cancellationToken).ConfigureAwait(false);
							Log.Debug("Tool {ToolName} executed successfully", toolName);
							toolResults.Add(new Part
							{
								FunctionResponse = new FunctionResponse
								{
									Name = functionCall.Name,
									Response = new Dictionary<string, object?>
									{
										{ "result", result }
									}
								}
							});
						}
						catch (Exception ex) when (ex is not OperationCanceledException)
						{
							Log.Error(ex, "MCP tool execution failed: {ToolName}", functionCall.Name);

							toolResults.Add(new Part
							{
								FunctionResponse = new FunctionResponse
								{
									Name = functionCall.Name,
									Response = new Dictionary<string, object?>
									{
										{ "error", ex.Message }
									}
								}
							});
						}
					}
					if (toolResults.Count == 0)
					{
						Log.Warning("Tool round produced zero results; stopping further tool processing");
						break;
					}
					Log.Debug("Sending {Count} tool results back to model", toolResults.Count);
					response = await _chat.SendMessage(ConfigureRequest(new GenerateContentRequest(toolResults), skills), cancellationToken: cancellationToken);
					LogUsageMetadata(response, $"tool-results-round-{roundCount + 1}");
					roundCount++;
				}
				if (roundCount >= _maxToolCallRounds)
				{
					Log.Warning("Reached maximum tool call rounds ({MaxRounds}). Returning current response.", _maxToolCallRounds);
				}

				UpdateCurrentContextLength(response);
				return new ChatTurnResult(GetSafeResponseText(response), CurrentContextLengthTokens, _turnInputTokens, _turnOutputTokens);
			}
			catch (GeminiApiException ex)
			{
				// The SDK wraps transport cancellation in GeminiApiException.
				cancellationToken.ThrowIfCancellationRequested();
				if (ex.Message.Contains("required oneof field 'data' must have one initialized field"))
				{
					Log.Warning(ex, "GeminiApiException: Detected session corruption, resetting chat session and retrying...");
					RecoverChatSession();
					return new ChatTurnResult("I'm sorry, there was an issue processing your request. I've reset our conversation context. Could you please repeat your last message?", null);
				}
				throw;
			}
		}

		public Task<ChatTurnResult> GetResponse(string text) => GetResponse(text, CancellationToken.None);

		private sealed class GeminiDelegatedAgentSession(
			ChatSession chat,
			Func<GenerateContentResponse, string> getResponseText) : IDelegatedAgentSession
		{
			public async Task<DelegatedAgentResponse> SendObjectiveAsync(string objective, CancellationToken cancellationToken)
			{
				var response = await chat.SendMessage(objective).WaitAsync(cancellationToken).ConfigureAwait(false);
				return Map(response);
			}

			public async Task<DelegatedAgentResponse> SendToolResultsAsync(
				IReadOnlyList<DelegatedAgentToolResult> results,
				CancellationToken cancellationToken)
			{
				var parts = results.Select(result => new Part
				{
					FunctionResponse = new FunctionResponse
					{
						Name = result.Name,
						Response = new Dictionary<string, object?>
						{
							[result.Succeeded ? "result" : "error"] = result.Payload
						}
					}
				}).ToList();
				var response = await chat.SendMessage(parts).WaitAsync(cancellationToken).ConfigureAwait(false);
				return Map(response);
			}

			private DelegatedAgentResponse Map(GenerateContentResponse response)
			{
				var calls = response.Candidates?.FirstOrDefault()?.Content?.Parts?
					.Where(part => part.FunctionCall != null)
					.Select(part =>
					{
						var call = part.FunctionCall!;
						var arguments = call.Args == null
							? null
							: JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(call.Args));
						return new DelegatedAgentToolCall(call.Name ?? string.Empty, arguments);
					})
					.ToList() ?? [];
				return new DelegatedAgentResponse(
					getResponseText(response),
					calls,
					response.UsageMetadata?.PromptTokenCount ?? 0,
					response.UsageMetadata?.CandidatesTokenCount ?? 0);
			}
		}

		public async ValueTask DisposeAsync()
		{
			Log.Debug("Disposing ChatServiceAdapter...");
			
			if (_mcpClient != null && _shouldDisposeMcp)
			{
				await _mcpClient.DisposeAsync().ConfigureAwait(false);
			}
			
			Log.Information("ChatServiceAdapter disposed");
		}
	}
}
