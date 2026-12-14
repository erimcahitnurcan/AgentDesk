import { describe, expect, it } from "vitest";
import type { AuditEntry } from "./api";
import { auditSummary, changeText } from "./audit";

const entry = (overrides: Partial<AuditEntry>): AuditEntry => ({
  id: 1,
  taskId: 12,
  taskTitle: "Fix login",
  action: "Updated",
  source: "User",
  proposalId: null,
  changes: [],
  timestampUtc: "2026-12-14T10:00:00Z",
  ...overrides,
});

describe("changeText", () => {
  it("shows before and after with labels", () => {
    expect(changeText({ field: "status", from: "Todo", to: "InProgress" })).toBe("Status: To do → In progress");
  });

  it("shows only the new value when there was none", () => {
    expect(changeText({ field: "dueDate", from: null, to: "2027-01-05" })).toBe("Due date: 5 Jan 2027");
  });

  it("marks cleared values", () => {
    expect(changeText({ field: "description", from: "old", to: null })).toBe("Description: old → —");
  });
});

describe("auditSummary", () => {
  it("says who made the change", () => {
    expect(auditSummary(entry({ action: "Created" }))).toBe("You created AD-12 Fix login");
    expect(auditSummary(entry({ source: "AiProposal", proposalId: 7, action: "Deleted" }))).toBe(
      "You approved AI proposal #7: deleted AD-12 Fix login",
    );
  });
});
