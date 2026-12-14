"use client";

import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from "react";
import { ArrowUp, LoaderCircle, RotateCcw, Sparkles, X } from "lucide-react";
import { listPendingProposals, sendChat, type Proposal } from "@/lib/api";
import { MAX_MESSAGE_LENGTH, splitTaskRefs, toRequestHistory, type ChatEntry } from "@/lib/assistant";
import { ProposalCard } from "@/components/ProposalCard";

const SUGGESTIONS = [
  "Which tasks are overdue?",
  "What is urgent right now?",
  "Create a task called Prepare the demo",
  "Summarize my board",
];

type Props = {
  onClose: () => void;
  onOpenTask: (id: number) => void;
  /** An approved proposal changed the board; reload it. */
  onBoardChanged: () => void;
};

/**
 * Right-side chat panel. Replies are rendered as plain text (React escapes it), never as
 * HTML or markdown, so model output can't inject markup, images or links.
 */
export function AssistantPanel({ onClose, onOpenTask, onBoardChanged }: Props) {
  const [entries, setEntries] = useState<ChatEntry[]>([]);
  const [input, setInput] = useState("");
  const [mode, setMode] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const [pending, setPending] = useState<Proposal[]>([]);
  const [notice, setNotice] = useState<{ tone: "ok" | "error"; text: string } | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  const endRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLTextAreaElement>(null);

  async function reloadPending() {
    try {
      setPending(await listPendingProposals());
    } catch {
      // The chat itself reports connectivity problems; a missing list is not worth a second error.
    }
  }

  useEffect(() => {
    inputRef.current?.focus();
    const controller = new AbortController();
    listPendingProposals(controller.signal)
      .then(setPending)
      .catch(() => {
        // The chat itself reports connectivity problems.
      });
    return () => {
      controller.abort();
      abortRef.current?.abort();
    };
  }, []);

  function onDecided(proposal: Proposal, applied: boolean) {
    setPending((list) => list.filter((p) => p.id !== proposal.id));
    setNotice(
      applied
        ? { tone: "ok", text: `Approved: ${proposal.action.toLowerCase()} applied and recorded in the activity log.` }
        : { tone: "ok", text: "Rejected. Nothing was changed." },
    );
    if (applied) onBoardChanged();
  }

  function onFailed(message: string) {
    setNotice({ tone: "error", text: message });
    void reloadPending();
  }

  useEffect(() => {
    endRef.current?.scrollIntoView({ block: "end" });
  }, [entries, sending]);

  async function ask(question: string) {
    const text = question.trim();
    if (!text || sending) return;

    const next: ChatEntry[] = [...entries, { role: "user", content: text }];
    setEntries(next);
    setInput("");
    setSending(true);

    const controller = new AbortController();
    abortRef.current = controller;
    try {
      const response = await sendChat(toRequestHistory(next), controller.signal);
      setMode(response.mode);
      if (response.proposals.length > 0) {
        setNotice(null);
        void reloadPending();
      }
      setEntries((current) => [
        ...current,
        { role: "assistant", content: response.reply, taskIds: response.referencedTaskIds },
      ]);
    } catch (err) {
      if (controller.signal.aborted) return;
      const message = err instanceof Error ? err.message : "The assistant could not answer.";
      setEntries((current) => [...current, { role: "error", content: message }]);
    } finally {
      if (!controller.signal.aborted) {
        setSending(false);
        inputRef.current?.focus();
      }
    }
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    void ask(input);
  }

  function onKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault();
      void ask(input);
    }
  }

  function reset() {
    abortRef.current?.abort();
    setEntries([]);
    setSending(false);
    inputRef.current?.focus();
  }

  return (
    <aside
      aria-label="AI assistant"
      // Overlays the board on narrow screens, sits beside it from the lg breakpoint up.
      className="fixed inset-y-0 right-0 z-30 flex w-full max-w-sm shrink-0 flex-col border-l border-zinc-200 bg-white shadow-xl lg:static lg:z-auto lg:w-96 lg:shadow-none"
    >
      <header className="flex h-14 items-center gap-2 border-b border-zinc-200 px-4">
        <Sparkles size={17} className="text-violet-600" />
        <h2 className="text-base font-semibold">AI assistant</h2>
        {mode && (
          <span
            className="rounded bg-zinc-100 px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wide text-zinc-500"
            title={mode === "Mock" ? "Rule-based answers, no API key needed" : "Answers from Claude"}
          >
            {mode === "Mock" ? "Mock" : "Claude"}
          </span>
        )}
        <div className="ml-auto flex items-center gap-1">
          <button
            type="button"
            onClick={reset}
            disabled={entries.length === 0}
            title="New conversation"
            aria-label="New conversation"
            className="rounded-md p-2 text-zinc-500 hover:bg-zinc-100 disabled:opacity-40"
          >
            <RotateCcw size={16} />
          </button>
          <button
            type="button"
            onClick={onClose}
            title="Close assistant"
            aria-label="Close assistant"
            className="rounded-md p-2 text-zinc-500 hover:bg-zinc-100"
          >
            <X size={17} />
          </button>
        </div>
      </header>

      <div className="min-h-0 flex-1 overflow-y-auto px-4 py-4" aria-live="polite">
        {entries.length === 0 ? (
          <div className="text-sm text-zinc-600">
            <p>
              Ask about your work items, or ask me to create, change or delete one. I only propose changes:
              nothing happens until you approve it.
            </p>
            <div className="mt-4 flex flex-col gap-2">
              {SUGGESTIONS.map((s) => (
                <button
                  key={s}
                  type="button"
                  onClick={() => void ask(s)}
                  className="rounded-md border border-zinc-200 px-3.5 py-2.5 text-left text-sm text-zinc-700 hover:border-violet-300 hover:bg-violet-50"
                >
                  {s}
                </button>
              ))}
            </div>
          </div>
        ) : (
          <ol className="flex flex-col gap-3">
            {entries.map((entry, i) => (
              <li key={i} className={entry.role === "user" ? "flex justify-end" : "flex"}>
                {entry.role === "user" ? (
                  <p className="max-w-[85%] whitespace-pre-wrap rounded-lg bg-blue-600 px-3 py-2 text-sm text-white">
                    {entry.content}
                  </p>
                ) : entry.role === "error" ? (
                  <p role="alert" className="max-w-[85%] rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700">
                    {entry.content}
                  </p>
                ) : (
                  <p className="max-w-[90%] whitespace-pre-wrap rounded-lg bg-zinc-100 px-3 py-2 text-sm text-zinc-800">
                    {splitTaskRefs(entry.content, entry.taskIds).map((part, j) =>
                      part.kind === "text" ? (
                        <span key={j}>{part.text}</span>
                      ) : (
                        <button
                          key={j}
                          type="button"
                          onClick={() => onOpenTask(part.id)}
                          className="rounded bg-white px-1 font-mono text-xs text-blue-700 ring-1 ring-zinc-200 hover:bg-blue-50"
                        >
                          {part.text}
                        </button>
                      ),
                    )}
                  </p>
                )}
              </li>
            ))}
            {sending && (
              <li className="flex items-center gap-2 text-xs text-zinc-500">
                <LoaderCircle size={13} className="animate-spin" />
                Thinking…
              </li>
            )}
          </ol>
        )}
        <div ref={endRef} />
      </div>

      {(pending.length > 0 || notice) && (
        <section
          aria-label="Proposals waiting for approval"
          className="max-h-[50%] shrink-0 overflow-y-auto border-t border-zinc-200 bg-zinc-50 px-3 py-3"
        >
          {notice && (
            <p
              role={notice.tone === "error" ? "alert" : "status"}
              className={`mb-2 rounded-md border px-2.5 py-1.5 text-xs ${
                notice.tone === "error"
                  ? "border-red-200 bg-red-50 text-red-700"
                  : "border-emerald-200 bg-emerald-50 text-emerald-800"
              }`}
            >
              {notice.text}
            </p>
          )}
          {pending.length > 0 && (
            <>
              <h3 className="mb-2 text-xs font-semibold uppercase tracking-wide text-zinc-500">
                Waiting for your approval ({pending.length})
              </h3>
              <div className="flex flex-col gap-2">
                {pending.map((p) => (
                  <ProposalCard key={p.id} proposal={p} onDecided={onDecided} onFailed={onFailed} />
                ))}
              </div>
            </>
          )}
        </section>
      )}

      <form onSubmit={onSubmit} className="border-t border-zinc-200 p-3">
        <div className="flex items-end gap-2 rounded-lg border border-zinc-200 px-2 py-1.5 focus-within:border-violet-400">
          <label htmlFor="assistant-input" className="sr-only">
            Message the assistant
          </label>
          <textarea
            id="assistant-input"
            ref={inputRef}
            value={input}
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={onKeyDown}
            maxLength={MAX_MESSAGE_LENGTH}
            rows={2}
            placeholder="Ask about your tasks…"
            className="min-h-0 flex-1 resize-none bg-transparent text-sm outline-none placeholder:text-zinc-400"
          />
          <button
            type="submit"
            disabled={sending || input.trim().length === 0}
            aria-label="Send"
            className="rounded-md bg-violet-600 p-2 text-white hover:bg-violet-700 disabled:opacity-40"
          >
            <ArrowUp size={16} />
          </button>
        </div>
        <p className="mt-1.5 flex justify-between text-xs text-zinc-400">
          <span>Enter to send · Shift+Enter for a new line</span>
          {input.length > MAX_MESSAGE_LENGTH * 0.8 && (
            <span>
              {input.length}/{MAX_MESSAGE_LENGTH}
            </span>
          )}
        </p>
      </form>
    </aside>
  );
}
