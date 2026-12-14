import type {
  SortDirection,
  Task,
  TaskInput,
  TaskPriority,
  TaskSortField,
  TaskStatus,
} from "@/lib/api";

// ---------- Display metadata ----------

/** Board column order. */
export const TASK_STATUSES: readonly TaskStatus[] = [
  "Backlog",
  "Todo",
  "InProgress",
  "Done",
  "Cancelled",
];

/** Highest first, as shown in pickers. */
export const TASK_PRIORITIES: readonly TaskPriority[] = ["Urgent", "High", "Medium", "Low", "None"];

export const STATUS_LABELS: Record<TaskStatus, string> = {
  Backlog: "Backlog",
  Todo: "To do",
  InProgress: "In progress",
  Done: "Done",
  Cancelled: "Cancelled",
};

export const PRIORITY_LABELS: Record<TaskPriority, string> = {
  Urgent: "Urgent",
  High: "High",
  Medium: "Medium",
  Low: "Low",
  None: "No priority",
};

export const SORT_LABELS: Record<TaskSortField, string> = {
  CreatedAt: "Newest",
  UpdatedAt: "Last updated",
  DueDate: "Due date",
  Priority: "Priority",
  Title: "Title",
};

export const EMPTY_TASK_INPUT: TaskInput = {
  title: "",
  description: null,
  status: "Backlog",
  priority: "None",
  dueDate: null,
};

// ---------- Query building ----------

export type TaskFilters = {
  status?: TaskStatus[];
  priority?: TaskPriority[];
  search?: string;
  overdue?: boolean;
  sortBy?: TaskSortField;
  sortDir?: SortDirection;
  pageSize?: number;
};

/** Serializes filters into the query string GET /api/tasks expects. Empty filters are omitted. */
export function buildTaskQuery(filters: TaskFilters): string {
  const params = new URLSearchParams();

  filters.status?.forEach((status) => params.append("status", status));
  filters.priority?.forEach((priority) => params.append("priority", priority));

  const search = filters.search?.trim();
  if (search) params.set("search", search);

  if (filters.overdue) params.set("overdue", "true");
  if (filters.sortBy) params.set("sortBy", filters.sortBy);
  if (filters.sortDir) params.set("sortDir", filters.sortDir);
  if (filters.pageSize) params.set("pageSize", String(filters.pageSize));

  return params.toString();
}

// ---------- Task helpers ----------

/** Today's local date as YYYY-MM-DD. */
export function todayIso(now: Date = new Date()): string {
  const month = String(now.getMonth() + 1).padStart(2, "0");
  const day = String(now.getDate()).padStart(2, "0");
  return `${now.getFullYear()}-${month}-${day}`;
}

/** Same rule as the API's `overdue` filter. ISO dates compare correctly as strings. */
export function isOverdue(task: Task, today: string = todayIso()): boolean {
  return (
    task.dueDate !== null &&
    task.dueDate < today &&
    task.status !== "Done" &&
    task.status !== "Cancelled"
  );
}

export function groupByStatus(tasks: readonly Task[]): Record<TaskStatus, Task[]> {
  const groups = Object.fromEntries(TASK_STATUSES.map((status) => [status, [] as Task[]])) as Record<
    TaskStatus,
    Task[]
  >;
  for (const task of tasks) {
    groups[task.status].push(task);
  }
  return groups;
}

const MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** "2026-12-22" -> "22 Dec". Parsed by hand so the user's time zone can never shift the day. */
export function formatDueDate(isoDate: string): string {
  const [, month, day] = isoDate.split("-").map(Number);
  return `${day} ${MONTHS[month - 1]}`;
}

export function taskKey(id: number): string {
  return `AD-${id}`;
}

export function toTaskInput(task: Task): TaskInput {
  return {
    title: task.title,
    description: task.description,
    status: task.status,
    priority: task.priority,
    dueDate: task.dueDate,
  };
}

/** True when filters narrow the results (sorting doesn't count: it only reorders). */
export function hasActiveFilters(filters: TaskFilters, searchText: string): boolean {
  return (
    (filters.status?.length ?? 0) > 0 ||
    (filters.priority?.length ?? 0) > 0 ||
    filters.overdue === true ||
    searchText.trim().length > 0
  );
}