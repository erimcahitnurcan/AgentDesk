"use client";

import { useEffect, useState } from "react";
import { LoaderCircle, Pencil, Plus, RefreshCw, Sparkles, Trash } from "lucide-react";
import { listAudit, type AuditEntry } from "@/lib/api";
import { auditSummary, changeText } from "@/lib/audit";
import { MobileNav, Sidebar } from "@/components/Sidebar";

const PAGE_SIZE = 50;

const ACTION_ICON = { Created: Plus, Updated: Pencil, Deleted: Trash } as const;
const ACTION_COLOR = {
  Created: "bg-emerald-50 text-emerald-700",
  Updated: "bg-blue-50 text-blue-700",
  Deleted: "bg-red-50 text-red-700",
} as const;

const TIME = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

/** Read-only audit log: every change to a work item, by you or by an approved AI proposal. */
export default function ActivityPage() {
  const [entries, setEntries] = useState<AuditEntry[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    listAudit(page, PAGE_SIZE, controller.signal)
      .then((result) => {
        setEntries((current) => (page === 1 ? result.items : [...current, ...result.items]));
        setTotal(result.totalCount);
      })
      .catch((err: unknown) => {
        if (controller.signal.aborted) return;
        setError(err instanceof Error ? err.message : "Could not load the activity log.");
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [page, version]);

  // Loading state is set by the user action that triggers a fetch, not inside the effect.
  function startLoading() {
    setLoading(true);
    setError(null);
  }

  function refresh() {
    startLoading();
    setPage(1);
    setVersion((v) => v + 1);
  }

  function loadMore() {
    startLoading();
    setPage((p) => p + 1);
  }

  return (
    <div className="flex h-screen bg-white text-zinc-900">
      <Sidebar />

      <main className="flex min-w-0 flex-1 flex-col">
        <MobileNav />
        <header className="flex h-14 items-center gap-3 border-b border-zinc-200 px-4">
          <h1 className="text-sm font-semibold">Activity</h1>
          <span className="rounded-full bg-zinc-100 px-2 py-0.5 text-xs text-zinc-600">{total}</span>
          <p className="hidden text-sm text-zinc-500 sm:block">Every change to a work item, newest first.</p>
          <button
            type="button"
            onClick={refresh}
            className="ml-auto inline-flex items-center gap-2 rounded-md border border-zinc-200 px-3 py-2 text-sm text-zinc-700 hover:bg-zinc-50"
          >
            <RefreshCw size={15} />
            Refresh
          </button>
        </header>

        <div className="min-h-0 flex-1 overflow-y-auto bg-zinc-50/60 p-4">
          {error ? (
            <div role="alert" className="rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-700">
              <p className="font-medium">Could not load the activity log.</p>
              <p className="mt-1">{error}</p>
            </div>
          ) : entries.length === 0 && !loading ? (
            <p className="text-sm text-zinc-500">No activity yet. Create or change a work item and it shows up here.</p>
          ) : (
            <ol className="mx-auto flex max-w-3xl flex-col gap-2">
              {entries.map((entry) => {
                const Icon = ACTION_ICON[entry.action];
                return (
                  <li key={entry.id} className="rounded-lg border border-zinc-200 bg-white p-3">
                    <div className="flex items-start gap-3">
                      <span className={`mt-0.5 rounded-md p-1.5 ${ACTION_COLOR[entry.action]}`}>
                        <Icon size={14} />
                      </span>
                      <div className="min-w-0 flex-1">
                        <p className="text-sm text-zinc-900">{auditSummary(entry)}</p>
                        <p className="mt-0.5 flex items-center gap-2 text-xs text-zinc-500">
                          <time dateTime={entry.timestampUtc}>{TIME.format(new Date(entry.timestampUtc))}</time>
                          {entry.source === "AiProposal" && (
                            <span className="inline-flex items-center gap-1 rounded bg-violet-50 px-1.5 py-0.5 text-violet-700">
                              <Sparkles size={11} />
                              AI proposal
                            </span>
                          )}
                        </p>
                        {entry.action !== "Deleted" && entry.changes.length > 0 && (
                          <ul className="mt-2 space-y-0.5 text-xs text-zinc-600">
                            {entry.changes.map((change) => (
                              <li key={change.field} className="whitespace-pre-wrap break-words">
                                {changeText(change)}
                              </li>
                            ))}
                          </ul>
                        )}
                      </div>
                    </div>
                  </li>
                );
              })}
            </ol>
          )}

          {loading && (
            <p className="mt-4 flex items-center justify-center gap-2 text-sm text-zinc-500">
              <LoaderCircle size={16} className="animate-spin" />
              Loading activity…
            </p>
          )}

          {!loading && !error && entries.length < total && (
            <div className="mt-4 flex justify-center">
              <button
                type="button"
                onClick={loadMore}
                className="rounded-md border border-zinc-200 bg-white px-4 py-2 text-sm text-zinc-700 hover:bg-zinc-50"
              >
                Load more
              </button>
            </div>
          )}
        </div>
      </main>
    </div>
  );
}
