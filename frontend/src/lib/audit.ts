import type { AuditEntry, FieldChange } from "./api";
import { formatFieldValue } from "./proposals";
import { taskKey } from "./tasks";

const FIELD_LABELS: Record<string, string> = {
  title: "Title",
  description: "Description",
  status: "Status",
  priority: "Priority",
  dueDate: "Due date",
};

/** "Status: To do → In progress", or just the value when there was none before. */
export function changeText(change: FieldChange): string {
  const label = FIELD_LABELS[change.field] ?? change.field;
  const to = formatFieldValue(change.field, change.to);
  return change.from === null
    ? `${label}: ${to}`
    : `${label}: ${formatFieldValue(change.field, change.from)} → ${to}`;
}

export function auditSummary(entry: AuditEntry): string {
  const what = `${entry.action.toLowerCase()} ${taskKey(entry.taskId)} ${entry.taskTitle}`;
  return entry.source === "AiProposal"
    ? `You approved AI proposal #${entry.proposalId}: ${what}`
    : `You ${what}`;
}
