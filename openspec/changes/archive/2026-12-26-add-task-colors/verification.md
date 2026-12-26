# Свидетельства проверки

Каждое требование [спецификации](specs/task-colors/spec.md) связано с автоматическими тестами. Полный прогон — `./scripts/verify.sh --all`.

| ID | Тесты |
|---|---|
| TASK-COLOR-01 | `TaskItemTests`, `TaskColorPersistenceTests` (обновление базы со старыми данными), `TaskClassificationConversationTests` (быстрая запись) |
| TASK-COLOR-02 | `TaskItemServiceTests`, `TaskClassificationToolsTests`, `TaskClassificationConversationTests`, `TaskPlanningMcpAdapterTests`, `McpTransportE2eTests`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-03 | `TaskItemTests`, `TaskColorOperationTests` (порядок, архивный список, корзина, гонки), `WeeklyReviewTests.Classification`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-04 | `PlannerReadServiceTests`, `PlannerReadStoreTests.Classification`, `TaskClassificationHttpTests`, `PlannerWorkspaceE2eTests` (прямая ссылка, 26 совпадений, последняя страница, два состояния без цвета) |
| TASK-COLOR-07 | `TaskClassificationHttpTests`, `PlannerWorkspaceE2eTests` (мышь, касание на экране 360 px, клавиатура, отмена, ошибка, повторная отправка, устаревший ответ) |
| TASK-COLOR-08 | `RecurringTaskItemTests`, `RecurringTaskManagementTests`, `TaskColorOperationTests`, `PlannerReadStoreTests.Classification`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-09 | `TaskItemTests`, `TaskColorOperationTests`, `TaskClassificationHttpTests`, `TaskClassificationToolsTests`, `McpTransportE2eTests`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-10 | `RecurrenceContractTests`, `RecurringTaskLifecycleTests`, `TaskColorOperationTests`, `WeeklyReviewTests.Classification`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-11 | `RecurrenceContractTests`, `TaskColorPersistenceTests`, `TaskClassificationToolsTests` |
| TASK-COLOR-12 | `TaskItemTests`, `TaskColorOperationTests`, `TaskColorPersistenceTests` (экспорт), `TaskClassificationHttpTests`, `TaskClassificationToolsTests`, `PlannerWorkspaceE2eTests` |

Сквозной тест `ColorsAndSnapshots_AgreeAcrossMcpTasksPageAndChat_AndStayPrivateToTheOwner` создаёт задачу и серию через HTTP MCP, меняет цвет в Tasks, меняет цель, читает снимки через чат, HTTP и MCP и проверяет отказ второму пользователю.

## Ограничения

- Правило «цвет только по явной команде» проверено на заданных диалогах. Поведение живой модели не измерялось.
- В интерфейсе проверен только Chromium.
