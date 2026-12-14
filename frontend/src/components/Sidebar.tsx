"use client";

import { useEffect, useState } from "react";
import { FolderKanban, House, Inbox, Layers, Plus, Settings, UserRound } from "lucide-react";
import { getHealth, type HealthResponse } from "@/lib/api";

type Props = {
  onNewTask: () => void;
};

const navItems = [
  { label: "Home", icon: House },
  { label: "Your work", icon: UserRound },
  { label: "Inbox", icon: Inbox },
  { label: "Views", icon: Layers },
];

export function Sidebar({ onNewTask }: Props) {
  return (
    <aside className="hidden w-60 shrink-0 flex-col border-r border-zinc-200 bg-zinc-50 md:flex">
      <div className="flex h-12 items-center gap-2 px-4">
        <div className="flex h-6 w-6 items-center justify-center rounded-md bg-zinc-900 text-xs font-semibold text-white">
          A
        </div>
        <span className="text-sm font-semibold">AgentDesk</span>
      </div>

      <div className="px-3">
        <button
          type="button"
          onClick={onNewTask}
          className="flex w-full items-center gap-2 rounded-md border border-zinc-200 bg-white px-3 py-1.5 text-sm text-zinc-700 shadow-sm hover:bg-zinc-100"
        >
          <Plus size={14} />
          New work item
        </button>
      </div>

      <nav className="mt-4 space-y-0.5 px-3 text-sm" aria-label="Main">
        {navItems.map(({ label, icon: Icon }) => (
          <span
            key={label}
            title="Coming later"
            className="flex cursor-default items-center gap-2 rounded-md px-2 py-1.5 text-zinc-500"
          >
            <Icon size={15} />
            {label}
          </span>
        ))}
      </nav>

      <div className="mt-6 px-5 text-xs font-medium text-zinc-400">Projects</div>
      <div className="mt-1 px-3 text-sm">
        <span
          aria-current="page"
          className="flex items-center gap-2 rounded-md bg-zinc-200/70 px-2 py-1.5 font-medium text-zinc-900"
        >
          <FolderKanban size={15} className="text-blue-600" />
          AgentDesk
        </span>
      </div>

      <div className="mt-auto space-y-2 border-t border-zinc-200 p-3">
        <ApiStatus />
        <span className="flex items-center gap-2 px-2 text-xs text-zinc-400">
          <Settings size={13} />
          Settings
        </span>
      </div>
    </aside>
  );
}

function ApiStatus() {
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    getHealth(controller.signal)
      .then(setHealth)
      .catch(() => {
        if (!controller.signal.aborted) setFailed(true);
      });
    return () => controller.abort();
  }, []);

  const dot = failed ? "bg-red-500" : health ? "bg-emerald-500" : "bg-zinc-300";
  const text = failed ? "API offline" : health ? `API ${health.status} · AI ${health.aiMode}` : "Checking API…";

  return (
    <div className="flex items-center gap-2 px-2 text-xs text-zinc-500" role="status">
      <span className={`h-2 w-2 rounded-full ${dot}`} />
      {text}
    </div>
  );
}
