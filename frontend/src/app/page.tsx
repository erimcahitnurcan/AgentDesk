"use client";

import { useEffect, useState } from "react";
import { getHealth, type HealthResponse } from "@/lib/api";

type State =
  | { kind: "loading" }
  | { kind: "ok"; data: HealthResponse }
  | { kind: "error"; message: string };

export default function Home() {
  const [state, setState] = useState<State>({ kind: "loading" });

  useEffect(() => {
    const controller = new AbortController();

    getHealth(controller.signal)
      .then((data) => setState({ kind: "ok", data }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setState({
          kind: "error",
          message: error instanceof Error ? error.message : "Unknown error",
        });
      });

    return () => controller.abort();
  }, []);

  return (
    <main className="flex flex-1 items-center justify-center p-6">
      <section className="w-full max-w-md rounded-xl border border-zinc-200 bg-white p-6 shadow-sm">
        <div className="mb-4 flex items-center gap-2">
          <div className="flex h-8 w-8 items-center justify-center rounded-md bg-zinc-900 text-sm font-semibold text-white">
            A
          </div>
          <h1 className="text-lg font-semibold">AgentDesk</h1>
        </div>

        <p className="mb-4 text-sm text-zinc-500">Phase 1 · System status</p>

        {state.kind === "loading" && (
          <p className="text-sm text-zinc-500">Checking API…</p>
        )}

        {state.kind === "error" && (
          <div role="alert" className="rounded-md bg-red-50 p-3 text-sm text-red-700">
            API unreachable: {state.message}
          </div>
        )}

        {state.kind === "ok" && (
          <dl className="grid grid-cols-2 gap-y-2 text-sm">
            <dt className="text-zinc-500">API</dt>
            <dd className="flex items-center gap-2 font-medium text-emerald-700">
              <span className="h-2 w-2 rounded-full bg-emerald-500" />
              {state.data.status}
            </dd>
            <dt className="text-zinc-500">Environment</dt>
            <dd className="font-medium">{state.data.environment}</dd>
            <dt className="text-zinc-500">AI mode</dt>
            <dd className="font-medium">{state.data.aiMode}</dd>
            <dt className="text-zinc-500">Checked at</dt>
            <dd className="font-mono text-xs">
              {new Date(state.data.timestampUtc).toLocaleTimeString()}
            </dd>
          </dl>
        )}
      </section>
    </main>
  );
}
