import type { Proposal, ProposedTask, TaskPriority, TaskStatus } from "./api";
import { PRIORITY_LABELS, STATUS_LABELS, taskKey } from "./tasks";

export type ProposalRow = { field: string; before: string | null; after: string };

const FIELD_LABELS: Record<keyof ProposedTask, string> = {
  title: "Title",
  description: "Description",
  status: "Status",
  priority: "Priority",
  dueDate: "Due date",
};

const FIELDS = Object.keys(FIELD_LABELS) as (keyof ProposedTask)[];

const MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** Human-readable value for a task field ("InProgress" → "In progress", dates → "1 Mar 2027"). */
export function formatFieldValue(field: string, value: string | null): string {
  if (value === null || value === "") return "—";
  if (field === "status") return STATUS_LABELS[value as TaskStatus] ?? value;
  if (field === "priority") return PRIORITY_LABELS[value as TaskPriority] ?? value;
  if (field === "dueDate") {
    const [year, month, day] = value.split("-").map(Number);
    return `${day} ${MONTHS[month - 1]} ${year}`;
  }
  return value;
}

/**
 * The rows the approval card shows. Values come from the database (current task) and the stored
 * proposal, never from the assistant's text, so the user approves exactly what will happen.
 */
export function proposalRows(proposal: Proposal): ProposalRow[] {
  const { proposed, current } = proposal;
  if (!proposed) return [];

  if (proposal.action === "Create") {
    return FIELDS.filter((f) => {
      const value = proposed[f];
      return f === "title" || f === "status" || (value !== null && !(f === "priority" && value === "None"));
    }).map((f) => ({ field: FIELD_LABELS[f], before: null, after: formatFieldValue(f, proposed[f]) }));
  }

  return FIELDS.filter((f) => current === null || current[f] !== proposed[f]).map((f) => ({
    field: FIELD_LABELS[f],
    before: current ? formatFieldValue(f, current[f]) : null,
    after: formatFieldValue(f, proposed[f]),
  }));
}

export function proposalTitle(proposal: Proposal): string {
  if (proposal.action === "Create") return `Create "${proposal.proposed?.title ?? ""}"`;
  const target = proposal.taskId === null ? "" : taskKey(proposal.taskId);
  const name = proposal.current ? proposal.current.title : "(no longer exists)";
  return `${proposal.action} ${target} ${name}`;
}
