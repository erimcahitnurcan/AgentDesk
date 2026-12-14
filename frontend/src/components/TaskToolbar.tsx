"use client";

import { ArrowDown, ArrowUp, Kanban, List, Plus, Search, Sparkles, X } from "lucide-react";
import type { TaskPriority, TaskSortField, TaskStatus } from "@/lib/api";
import {
  PRIORITY_LABELS,
  SORT_LABELS,
  STATUS_LABELS,
  TASK_PRIORITIES,
  TASK_STATUSES,
  type TaskFilters,
} from "@/lib/tasks";
import { PriorityIcon, StatusIcon } from "@/components/TaskIcons";

export type ViewMode = "kanban" | "list";

type Props = {
  view: ViewMode;
  onViewChange: (view: ViewMode) => void;
  filters: TaskFilters;
  onFiltersChange: (filters: TaskFilters) => void;
  searchText: string;
  onSearchTextChange: (text: string) => void;
  totalCount: number;
  onAdd: () => void;
  assistantOpen: boolean;
  onToggleAssistant: () => void;
};

function toggle<T>(values: T[] | undefined, value: T): T[] {
  const current = values ?? [];
  return current.includes(value) ? current.filter((v) => v !== value) : [...current, value];
}

export function TaskToolbar({
  view,
  onViewChange,
  filters,
  onFiltersChange,
  searchText,
  onSearchTextChange,
  totalCount,
  onAdd,
  assistantOpen,
  onToggleAssistant,
}: Props) {
  const hasFilters =
    (filters.status?.length ?? 0) > 0 ||
    (filters.priority?.length ?? 0) > 0 ||
    filters.overdue ||
    searchText.trim().length > 0;

  return (
    <div className="border-b border-zinc-200 bg-white">
      {/* Title row */}
      <div className="flex h-12 items-center gap-3 px-4">
        <h1 className="text-sm font-semibold">Work items</h1>
        <span className="rounded-full bg-zinc-100 px-2 py-0.5 text-xs text-zinc-600">{totalCount}</span>

        <div className="ml-auto flex items-center gap-2">
          <div className="flex rounded-md border border-zinc-200 p-0.5" role="group" aria-label="View">
            <ViewButton active={view === "kanban"} onClick={() => onViewChange("kanban")} label="Kanban">
              <Kanban size={14} />
            </ViewButton>
            <ViewButton active={view === "list"} onClick={() => onViewChange("list")} label="List">
              <List size={14} />
            </ViewButton>
          </div>

          <button
            type="button"
            onClick={onToggleAssistant}
            aria-pressed={assistantOpen}
            className={`inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1.5 text-xs ${
              assistantOpen
                ? "border-violet-300 bg-violet-50 text-violet-700"
                : "border-zinc-200 text-zinc-700 hover:bg-zinc-50"
            }`}
          >
            <Sparkles size={13} />
            AI assistant
          </button>

          <button
            type="button"
            onClick={onAdd}
            className="inline-flex items-center gap-1.5 rounded-md bg-blue-600 px-3 py-1.5 text-xs font-medium text-white shadow-sm hover:bg-blue-700"
          >
            <Plus size={14} />
            Add work item
          </button>
        </div>
      </div>

      {/* Filter row */}
      <div className="flex flex-wrap items-center gap-2 px-4 pb-3">
        <label className="relative">
          <span className="sr-only">Search work items</span>
          <Search size={13} className="pointer-events-none absolute left-2 top-1/2 -translate-y-1/2 text-zinc-400" />
          <input
            type="search"
            value={searchText}
            maxLength={100}
            onChange={(event) => onSearchTextChange(event.target.value)}
            placeholder="Search…"
            className="h-7 w-48 rounded-md border border-zinc-200 pl-7 pr-2 text-xs outline-none focus:border-blue-400 focus:ring-2 focus:ring-blue-100"
          />
        </label>

        <ChipGroup label="Priority">
          {TASK_PRIORITIES.map((priority: TaskPriority) => (
            <Chip
              key={priority}
              active={filters.priority?.includes(priority) ?? false}
              onClick={() => onFiltersChange({ ...filters, priority: toggle(filters.priority, priority) })}
              title={PRIORITY_LABELS[priority]}
            >
              <PriorityIcon priority={priority} />
            </Chip>
          ))}
        </ChipGroup>

        {view === "list" && (
          <ChipGroup label="Status">
            {TASK_STATUSES.map((status: TaskStatus) => (
              <Chip
                key={status}
                active={filters.status?.includes(status) ?? false}
                onClick={() => onFiltersChange({ ...filters, status: toggle(filters.status, status) })}
                title={STATUS_LABELS[status]}
              >
                <StatusIcon status={status} />
              </Chip>
            ))}
          </ChipGroup>
        )}

        <Chip
          active={filters.overdue ?? false}
          onClick={() => onFiltersChange({ ...filters, overdue: !filters.overdue })}
          title="Past due and still open"
        >
          <span className="px-0.5">Overdue</span>
        </Chip>

        <div className="ml-auto flex items-center gap-1 text-xs text-zinc-500">
          <label htmlFor="sort-by">Sort</label>
          <select
            id="sort-by"
            value={filters.sortBy ?? "CreatedAt"}
            onChange={(event) =>
              onFiltersChange({ ...filters, sortBy: event.target.value as TaskSortField })
            }
            className="h-7 rounded-md border border-zinc-200 bg-white px-1.5 text-xs text-zinc-700"
          >
            {(Object.keys(SORT_LABELS) as TaskSortField[]).map((field) => (
              <option key={field} value={field}>
                {SORT_LABELS[field]}
              </option>
            ))}
          </select>
          <button
            type="button"
            onClick={() =>
              onFiltersChange({ ...filters, sortDir: filters.sortDir === "Asc" ? "Desc" : "Asc" })
            }
            className="flex h-7 w-7 items-center justify-center rounded-md border border-zinc-200 text-zinc-600 hover:bg-zinc-50"
            aria-label={filters.sortDir === "Asc" ? "Ascending (click for descending)" : "Descending (click for ascending)"}
          >
            {filters.sortDir === "Asc" ? <ArrowUp size={13} /> : <ArrowDown size={13} />}
          </button>
        </div>

        {hasFilters && (
          <button
            type="button"
            onClick={() => {
              onSearchTextChange("");
              onFiltersChange({ sortBy: filters.sortBy, sortDir: filters.sortDir });
            }}
            className="inline-flex h-7 items-center gap-1 rounded-md px-2 text-xs text-zinc-500 hover:bg-zinc-100"
          >
            <X size={12} />
            Clear
          </button>
        )}
      </div>
    </div>
  );
}

function ViewButton({
  active,
  onClick,
  label,
  children,
}: {
  active: boolean;
  onClick: () => void;
  label: string;
  children: React.ReactNode;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={active}
      className={`inline-flex items-center gap-1 rounded px-2 py-1 text-xs ${
        active ? "bg-zinc-100 font-medium text-zinc-900" : "text-zinc-500 hover:text-zinc-800"
      }`}
    >
      {children}
      {label}
    </button>
  );
}

function ChipGroup({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-center gap-1" role="group" aria-label={label}>
      <span className="text-xs text-zinc-400">{label}</span>
      {children}
    </div>
  );
}

function Chip({
  active,
  onClick,
  title,
  children,
}: {
  active: boolean;
  onClick: () => void;
  title: string;
  children: React.ReactNode;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={active}
      title={title}
      aria-label={title}
      className={`inline-flex h-7 min-w-7 items-center justify-center rounded-md border px-1.5 text-xs transition ${
        active
          ? "border-blue-300 bg-blue-50 text-blue-700"
          : "border-zinc-200 text-zinc-600 hover:bg-zinc-50"
      }`}
    >
      {children}
    </button>
  );
}
