import type { ChatMessage } from "./api";

/** The API accepts at most 20 messages per request. */
export const MAX_HISTORY = 20;
/** The API accepts at most 2000 characters per message. */
export const MAX_MESSAGE_LENGTH = 2000;

/** One entry in the chat panel. "error" entries are shown to the user but never sent to the API. */
export type ChatEntry =
  | { role: "user"; content: string }
  | { role: "assistant"; content: string; taskIds: number[] }
  | { role: "error"; content: string };

/** Builds the request history: newest turns that fit the limit, starting with a user turn. */
export function toRequestHistory(entries: ChatEntry[]): ChatMessage[] {
  const messages: ChatMessage[] = entries
    .filter((e) => e.role !== "error")
    .map((e) => ({ role: e.role as ChatMessage["role"], content: e.content }));

  let recent = messages.slice(-MAX_HISTORY);
  while (recent.length > 0 && recent[0].role !== "user") {
    recent = recent.slice(1);
  }
  return recent;
}

export type ReplyPart = { kind: "text"; text: string } | { kind: "task"; id: number; text: string };

const TASK_KEY = /\bAD-(\d{1,9})\b/g;

/**
 * Splits a reply into plain text and task references. Only ids the server returned
 * become links, so a reply can't point the user at arbitrary tasks.
 */
export function splitTaskRefs(text: string, taskIds: number[]): ReplyPart[] {
  const known = new Set(taskIds);
  const parts: ReplyPart[] = [];
  let buffer = "";
  let last = 0;

  for (const match of text.matchAll(TASK_KEY)) {
    const id = Number(match[1]);
    if (!known.has(id)) continue;
    buffer += text.slice(last, match.index);
    if (buffer) parts.push({ kind: "text", text: buffer });
    buffer = "";
    parts.push({ kind: "task", id, text: match[0] });
    last = match.index + match[0].length;
  }

  buffer += text.slice(last);
  if (buffer) parts.push({ kind: "text", text: buffer });
  return parts;
}
