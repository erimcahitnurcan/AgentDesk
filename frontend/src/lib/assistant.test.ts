import { describe, expect, it } from "vitest";
import { MAX_HISTORY, splitTaskRefs, toRequestHistory, type ChatEntry } from "./assistant";

const user = (content: string): ChatEntry => ({ role: "user", content });
const assistant = (content: string, taskIds: number[] = []): ChatEntry => ({ role: "assistant", content, taskIds });

describe("toRequestHistory", () => {
  it("keeps only role and content", () => {
    const history = toRequestHistory([user("hi"), assistant("hello", [3]), user("overdue?")]);

    expect(history).toEqual([
      { role: "user", content: "hi" },
      { role: "assistant", content: "hello" },
      { role: "user", content: "overdue?" },
    ]);
  });

  it("drops the oldest turns to stay within the API limit and starts with a user turn", () => {
    const entries: ChatEntry[] = [];
    for (let i = 0; i < 15; i++) entries.push(user(`q${i}`), assistant(`a${i}`));
    entries.push(user("latest"));

    const history = toRequestHistory(entries);

    expect(history.length).toBeLessThanOrEqual(MAX_HISTORY);
    expect(history[0].role).toBe("user");
    expect(history.at(-1)).toEqual({ role: "user", content: "latest" });
  });

  it("skips failed assistant entries", () => {
    const history = toRequestHistory([user("a"), { role: "error", content: "boom" }, user("b")]);

    expect(history).toEqual([
      { role: "user", content: "a" },
      { role: "user", content: "b" },
    ]);
  });
});

describe("splitTaskRefs", () => {
  it("turns known task keys into references and leaves the rest as text", () => {
    expect(splitTaskRefs("See AD-12 and AD-7.", [12, 7])).toEqual([
      { kind: "text", text: "See " },
      { kind: "task", id: 12, text: "AD-12" },
      { kind: "text", text: " and " },
      { kind: "task", id: 7, text: "AD-7" },
      { kind: "text", text: "." },
    ]);
  });

  it("does not link keys the server did not return", () => {
    expect(splitTaskRefs("AD-99 is mentioned", [1])).toEqual([{ kind: "text", text: "AD-99 is mentioned" }]);
  });

  it("ignores keys glued to other words", () => {
    expect(splitTaskRefs("XAD-12 AD-12x", [12])).toEqual([{ kind: "text", text: "XAD-12 AD-12x" }]);
  });
});
