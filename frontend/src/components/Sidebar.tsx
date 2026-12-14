"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { FolderKanban, History, House, Inbox, Layers, Plus, Settings, UserRound } from "lucide-react";
import { getHealth, type HealthResponse } from "@/lib/api";

type Props = {
  /** Opens the new-work-item dialog. Pages without the board link back to it instead. */
  onNewTask?: () => void;
};

const comingLater = [
  { label: "Home", icon: House },
  { label: "Your work", icon: UserRound },
  { label: "Inbox", icon: Inbox },
  { label: "Views", icon: Layers },
];

const links = [
  { href: "/", label: "Work items", icon: FolderKanban },
  { href: "/activity", label: "Activity", icon: History },
];

export function Sidebar({ onNewTask }: Props) {
  const pathname = usePathname();
  const newButtonClass =
    "flex w-full items-center gap-2 rounded-md border border-zinc-200 bg-white px-3 py-2 text-sm text-zinc-700 shadow-sm hover:bg-zinc-100";

  return (
    <aside className="hidden w-60 shrink-0 flex-col border-r border-zinc-200 bg-zinc-50 md:flex">
      <div className="flex h-12 items-center gap-2 px-4">
        <div className="flex h-6 w-6 items-center justify-center rounded-md bg-zinc-900 text-xs font-semibold text-white">
          A
        </div>
        <span className="text-sm font-semibold">AgentDesk</span>
      </div>

      <div className="px-3">
        {onNewTask ? (
          <button type="button" onClick={onNewTask} className={newButtonClass}>
            <Plus size={14} />
            New work item
          </button>
        ) : (
          <Link href="/" className={newButtonClass}>
            <Plus size={14} />
            New work item
          </Link>
        )}
      </div>

      <nav className="mt-4 space-y-0.5 px-3 text-sm" aria-label="Main">
        {comingLater.map(({ label, icon: Icon }) => (
          <span
            key={label}
            title="Coming later"
            className="flex cursor-default items-center gap-2 rounded-md px-2 py-1.5 text-zinc-400"
          >
            <Icon size={15} />
            {label}
          </span>
        ))}
      </nav>

      <div className="mt-6 px-5 text-xs font-medium text-zinc-400">Projects · AgentDesk</div>
      <nav className="mt-1 space-y-0.5 px-3 text-sm" aria-label="Project">
        {links.map(({ href, label, icon: Icon }) => {
          const active = pathname === href;
          return (
            <Link
              key={href}
              href={href}
              aria-current={active ? "page" : undefined}
              className={`flex items-center gap-2 rounded-md px-2 py-1.5 ${
                active ? "bg-zinc-200/70 font-medium text-zinc-900" : "text-zinc-600 hover:bg-zinc-100"
              }`}
            >
              <Icon size={15} className={active ? "text-blue-600" : ""} />
              {label}
            </Link>
          );
        })}
      </nav>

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

/** Top bar for small screens, where the sidebar is hidden: logo and the project links. */
export function MobileNav() {
  const pathname = usePathname();

  return (
    <nav
      aria-label="Project"
      className="flex h-11 shrink-0 items-center gap-1 border-b border-zinc-200 bg-zinc-50 px-3 md:hidden"
    >
      <div className="mr-2 flex h-6 w-6 items-center justify-center rounded-md bg-zinc-900 text-xs font-semibold text-white">
        A
      </div>
      {links.map(({ href, label, icon: Icon }) => {
        const active = pathname === href;
        return (
          <Link
            key={href}
            href={href}
            aria-current={active ? "page" : undefined}
            className={`flex items-center gap-1.5 rounded-md px-2.5 py-1.5 text-sm ${
              active ? "bg-zinc-200/70 font-medium text-zinc-900" : "text-zinc-600"
            }`}
          >
            <Icon size={15} />
            {label}
          </Link>
        );
      })}
    </nav>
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
