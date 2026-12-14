import { describe, expect, it } from "vitest";
import { problemToMessage } from "@/lib/api";

describe("problemToMessage", () => {
  it("joins validation errors from a 400 Problem Details body", () => {
    const message = problemToMessage({
      title: "One or more validation errors occurred.",
      status: 400,
      errors: {
        Title: ["The Title field is required."],
        DueTo: ["dueFrom must be on or before dueTo."],
      },
    });

    expect(message).toBe("The Title field is required. dueFrom must be on or before dueTo.");
  });

  it("falls back to the title when there are no field errors", () => {
    expect(problemToMessage({ title: "Not Found", status: 404 })).toBe("Not Found");
  });

  it("returns a generic message for anything that is not Problem Details", () => {
    expect(problemToMessage(null)).toBe("Something went wrong. Please try again.");
    expect(problemToMessage("oops")).toBe("Something went wrong. Please try again.");
  });
});
