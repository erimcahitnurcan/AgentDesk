import { describe, expect, it } from "vitest";
import type { Proposal, Task } from "./api";
import { formatFieldValue, proposalRows, proposalTitle } from "./proposals";

const task: Task = {
  id: 12,
  title: "Fix login",
  description: null,
  status: "InProgress",
  priority: "High",
  dueDate: "2026-12-20",
  createdAtUtc: "2026-12-01T10:00:00Z",
  updatedAtUtc: "2026-12-01T10:00:00Z",
};

const base: Omit<Proposal, "action" | "proposed" | "current" | "taskId"> = {
  id: 1,
  state: "Pending",
  reason: null,
  source: "Mock",
  createdAtUtc: "2026-12-14T10:00:00Z",
  decidedAtUtc: null,
};

describe("proposalRows", () => {
  it("lists only the fields an update changes, with real before/after values", () => {
    const proposal: Proposal = {
      ...base,
      action: "Update",
      taskId: 12,
      current: task,
      proposed: { title: "Fix login", description: null, status: "Done", priority: "High", dueDate: null },
    };

    expect(proposalRows(proposal)).toEqual([
      { field: "Status", before: "In progress", after: "Done" },
      { field: "Due date", before: "20 Dec 2026", after: "—" },
    ]);
  });

  it("lists the filled-in fields of a new task", () => {
    const proposal: Proposal = {
      ...base,
      action: "Create",
      taskId: null,
      current: null,
      proposed: { title: "Write notes", description: null, status: "Backlog", priority: "Urgent", dueDate: null },
    };

    expect(proposalRows(proposal)).toEqual([
      { field: "Title", before: null, after: "Write notes" },
      { field: "Status", before: null, after: "Backlog" },
      { field: "Priority", before: null, after: "Urgent" },
    ]);
  });

  it("has no rows for a delete", () => {
    const proposal: Proposal = { ...base, action: "Delete", taskId: 12, current: task, proposed: null };

    expect(proposalRows(proposal)).toEqual([]);
  });
});

describe("proposalTitle", () => {
  it("names the action and the task", () => {
    expect(proposalTitle({ ...base, action: "Delete", taskId: 12, current: task, proposed: null })).toBe(
      "Delete AD-12 Fix login",
    );
    expect(proposalTitle({ ...base, action: "Delete", taskId: 12, current: null, proposed: null })).toBe(
      "Delete AD-12 (no longer exists)",
    );
  });
});

describe("formatFieldValue", () => {
  it("uses labels for enums and readable dates", () => {
    expect(formatFieldValue("status", "InProgress")).toBe("In progress");
    expect(formatFieldValue("priority", "None")).toBe("No priority");
    expect(formatFieldValue("dueDate", "2027-03-01")).toBe("1 Mar 2027");
    expect(formatFieldValue("title", null)).toBe("—");
  });
});
