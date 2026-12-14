const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5080";

// ---------- Types (mirror the backend contracts) ----------

export type TaskStatus = "Backlog" | "Todo" | "InProgress" | "Done" | "Cancelled";
export type TaskPriority = "None" | "Low" | "Medium" | "High" | "Urgent";
export type TaskSortField = "CreatedAt" | "UpdatedAt" | "DueDate" | "Priority" | "Title";
export type SortDirection = "Asc" | "Desc";

export type Task = {
  id: number;
  title: string;
  description: string | null;
  status: TaskStatus;
  priority: TaskPriority;
  dueDate: string | null; // YYYY-MM-DD
  createdAtUtc: string;
  updatedAtUtc: string;
};

/** Editable fields, sent on create and (as a full replacement) on update. */
export type TaskInput = {
  title: string;
  description: string | null;
  status: TaskStatus;
  priority: TaskPriority;
  dueDate: string | null;
};

export type Paged<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type HealthResponse = {
  status: string;
  service: string;
  environment: string;
  aiMode: string;
  timestampUtc: string;
};

export type ChatMessage = { role: "user" | "assistant"; content: string };

export type ChatResponse = {
  reply: string;
  mode: string;
  referencedTaskIds: number[];
  proposals: Proposal[];
};

export type ProposalAction = "Create" | "Update" | "Delete";
export type ProposalState = "Pending" | "Approved" | "Rejected" | "Stale";

/** The task as it will look if the proposal is approved. */
export type ProposedTask = {
  title: string;
  description: string | null;
  status: TaskStatus;
  priority: TaskPriority;
  dueDate: string | null;
};

export type Proposal = {
  id: number;
  action: ProposalAction;
  state: ProposalState;
  taskId: number | null;
  /** Null for Delete. */
  proposed: ProposedTask | null;
  /** The task's live state from the database (null for Create, or if it was deleted). */
  current: Task | null;
  reason: string | null;
  source: string;
  createdAtUtc: string;
  decidedAtUtc: string | null;
};

export type FieldChange = { field: string; from: string | null; to: string | null };

export type AuditEntry = {
  id: number;
  taskId: number;
  taskTitle: string;
  action: "Created" | "Updated" | "Deleted";
  source: "User" | "AiProposal";
  proposalId: number | null;
  changes: FieldChange[];
  timestampUtc: string;
};

// ---------- Errors ----------

const GENERIC_ERROR = "Something went wrong. Please try again.";

export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

/** Turns an RFC 7807 Problem Details body into a short, user-facing message. */
export function problemToMessage(problem: unknown): string {
  if (typeof problem !== "object" || problem === null) {
    return GENERIC_ERROR;
  }

  const { errors, title } = problem as { errors?: unknown; title?: unknown };

  if (typeof errors === "object" && errors !== null) {
    const messages = Object.values(errors as Record<string, unknown>)
      .flatMap((value) => (Array.isArray(value) ? value : []))
      .filter((value): value is string => typeof value === "string");
    if (messages.length > 0) {
      return messages.join(" ");
    }
  }

  return typeof title === "string" && title.length > 0 ? title : GENERIC_ERROR;
}

// ---------- Requests ----------

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      ...init,
      cache: "no-store",
      headers: {
        Accept: "application/json",
        ...(init.body ? { "Content-Type": "application/json" } : {}),
        ...init.headers,
      },
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === "AbortError") throw error;
    throw new ApiError("Cannot reach the AgentDesk API. Is it running?", 0);
  }

  if (!response.ok) {
    const problem: unknown = await response.json().catch(() => null);
    throw new ApiError(problemToMessage(problem), response.status);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function getHealth(signal?: AbortSignal): Promise<HealthResponse> {
  return request<HealthResponse>("/api/health", { signal });
}

export function listTasks(query: string, signal?: AbortSignal): Promise<Paged<Task>> {
  return request<Paged<Task>>(`/api/tasks${query ? `?${query}` : ""}`, { signal });
}

export function getTask(id: number): Promise<Task> {
  return request<Task>(`/api/tasks/${id}`);
}

export function sendChat(messages: ChatMessage[], signal?: AbortSignal): Promise<ChatResponse> {
  return request<ChatResponse>("/api/assistant/chat", {
    method: "POST",
    body: JSON.stringify({ messages }),
    signal,
  });
}

export function listPendingProposals(signal?: AbortSignal): Promise<Proposal[]> {
  return request<Proposal[]>("/api/proposals?state=Pending", { signal });
}

/** Sends an (empty) JSON body: the API requires JSON so a plain cross-site form can't approve. */
export function decideProposal(id: number, decision: "approve" | "reject"): Promise<Proposal> {
  return request<Proposal>(`/api/proposals/${id}/${decision}`, { method: "POST", body: "{}" });
}

export function listAudit(page: number, pageSize = 50, signal?: AbortSignal): Promise<Paged<AuditEntry>> {
  return request<Paged<AuditEntry>>(`/api/audit?page=${page}&pageSize=${pageSize}`, { signal });
}

export function createTask(input: TaskInput): Promise<Task> {
  return request<Task>("/api/tasks", { method: "POST", body: JSON.stringify(input) });
}

export function updateTask(id: number, input: TaskInput): Promise<Task> {
  return request<Task>(`/api/tasks/${id}`, { method: "PUT", body: JSON.stringify(input) });
}

export function deleteTask(id: number): Promise<void> {
  return request<void>(`/api/tasks/${id}`, { method: "DELETE" });
}
