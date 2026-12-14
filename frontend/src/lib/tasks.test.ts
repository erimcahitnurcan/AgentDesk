import { describe, expect, it } from "vitest";
import type { Task } from "@/lib/api";
import {
  hasActiveFilters,
  buildTaskQuery,
  formatDueDate,
  groupByStatus,
  isOverdue,
  taskKey,
} from "@/lib/tasks";

function task(overrides: Partial<Task> = {}): Task {
  return {
    id: 1,
    title: "Task",
    description: null,
    status: "Todo",
    priority: "None",
    dueDate: null,
    createdAtUtc: "2026-12-01T10:00:00Z",
    updatedAtUtc: "2026-12-01T10:00:00Z",
    ...overrides,
  };
}

describe("buildTaskQuery", () => {
  it("returns an empty string when no filters are set", () => {
    expect(buildTaskQuery({})).toBe("");
  });

  it("repeats multi-value filters so the API ORs them", () => {
    const query = buildTaskQuery({ status: ["Todo", "InProgress"], priority: ["High"] });

    expect(new URLSearchParams(query).getAll("status")).toEqual(["Todo", "InProgress"]);
    expect(new URLSearchParams(query).getAll("priority")).toEqual(["High"]);
  });

  it("trims the search term and drops it when blank", () => {
    expect(new URLSearchParams(buildTaskQuery({ search: "  modal " })).get("search")).toBe("modal");
    expect(buildTaskQuery({ search: "   " })).toBe("");
  });

  it("only sends overdue when it is true", () => {
    expect(buildTaskQuery({ overdue: false })).toBe("");
    expect(new URLSearchParams(buildTaskQuery({ overdue: true })).get("overdue")).toBe("true");
  });

  it("includes sorting and page size", () => {
    const params = new URLSearchParams(
      buildTaskQuery({ sortBy: "Priority", sortDir: "Desc", pageSize: 100 }),
    );

    expect(params.get("sortBy")).toBe("Priority");
    expect(params.get("sortDir")).toBe("Desc");
    expect(params.get("pageSize")).toBe("100");
  });

  it("URL-encodes special characters in search", () => {
    expect(buildTaskQuery({ search: "100% & more" })).toBe("search=100%25+%26+more");
  });
});

describe("isOverdue", () => {
  const today = "2026-12-14";

  it("is true for an open task due before today", () => {
    expect(isOverdue(task({ dueDate: "2026-12-13" }), today)).toBe(true);
  });

  it("is false for a task due today or later", () => {
    expect(isOverdue(task({ dueDate: "2026-12-14" }), today)).toBe(false);
    expect(isOverdue(task({ dueDate: "2027-01-01" }), today)).toBe(false);
  });

  it("is false for done or cancelled tasks", () => {
    expect(isOverdue(task({ dueDate: "2026-01-01", status: "Done" }), today)).toBe(false);
    expect(isOverdue(task({ dueDate: "2026-01-01", status: "Cancelled" }), today)).toBe(false);
  });

  it("is false without a due date", () => {
    expect(isOverdue(task(), today)).toBe(false);
  });
});

describe("groupByStatus", () => {
  it("returns every status column, even empty ones, in board order", () => {
    const groups = groupByStatus([
      task({ id: 1, status: "Done" }),
      task({ id: 2, status: "Todo" }),
      task({ id: 3, status: "Todo" }),
    ]);

    expect(Object.keys(groups)).toEqual(["Backlog", "Todo", "InProgress", "Done", "Cancelled"]);
    expect(groups.Todo.map((t) => t.id)).toEqual([2, 3]);
    expect(groups.Done.map((t) => t.id)).toEqual([1]);
    expect(groups.Backlog).toEqual([]);
  });
});

describe("formatDueDate", () => {
  it("formats an ISO date as day and short month, independent of time zone", () => {
    expect(formatDueDate("2026-12-22")).toBe("22 Dec");
    expect(formatDueDate("2027-01-01")).toBe("1 Jan");
  });
});

describe("taskKey", () => {
  it("prefixes the id like a work item key", () => {
    expect(taskKey(42)).toBe("AD-42");
  });
});

describe("hasActiveFilters", () => {
  it("ignores sorting, which only reorders", () => {
    expect(hasActiveFilters({ sortBy: "Priority", sortDir: "Asc" }, "")).toBe(false);
  });

  it("counts search text, priority, status and overdue", () => {
    expect(hasActiveFilters({}, "  login ")).toBe(true);
    expect(hasActiveFilters({}, "   ")).toBe(false);
    expect(hasActiveFilters({ priority: ["High"] }, "")).toBe(true);
    expect(hasActiveFilters({ status: [] }, "")).toBe(false);
    expect(hasActiveFilters({ overdue: true }, "")).toBe(true);
  });
});