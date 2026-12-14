"use client";

import { ArrowDown, ArrowUp, Kanban, List, Plus, Search, Sparkles, X } from "lucide-react";
import type { TaskPriority, TaskSortField, TaskStatus } from "@/lib/api";
import {
  PRIORITY_LABELS,
  SORT_LABELS,
  STATUS_LABELS,
  TASK_PRIORITIES,
  TASK_STATUSES,
  hasActiveFilters,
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
  /** Clears search and filters, keeping the sort order. */
  onClearFilters: () => void;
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
  onClearFilters,
  totalCount,
  onAdd,
  assistantOpen,
  onToggleAssistant,
}: Props) {
  const hasFilters = hasActiveFilters(filters, searchText);

  return (
    <div className="border-b border-zinc-200 bg-white">
      {/* Title row */}
      <div className="flex h-14 items-center gap-3 px-4">
        <h1 className="whitespace-nowrap text-sm font-semibold">Work items</h1>
        <span className="rounded-full bg-zinc-100 px-2 py-0.5 text-xs text-zinc-600">{totalCount}</span>

        <div className="ml-auto flex items-center gap-2">
          <div className="flex rounded-md border border-zinc-200 p-0.5" role="group" aria-label="View">
            <ViewButton active={view === "kanban"} onClick={() => onViewChange("kanban")} label="Kanban">
              <Kanban size={16} />
            </ViewButton>
            <ViewButton active={view === "list"} onClick={() => onViewChange("list")} label="List">
              <List size={16} />
            </ViewButton>
          </div>

          <button
            type="button"
            onClick={onToggleAssistant}
            aria-pressed={assistantOpen}
            aria-label="AI assistant"
            className={`inline-flex items-center gap-2 rounded-md border px-2.5 py-2 text-sm sm:px-3 ${
              assistantOpen
                ? "border-violet-300 bg-violet-50 text-violet-700"
                : "border-zinc-200 text-zinc-700 hover:bg-zinc-50"
            }`}
          >
            <Sparkles size={16} />
            <span className="hidden sm:inline">AI assistant</span>
          </button>

          <button
            type="button"
            onClick={onAdd}
            aria-label="Add work item"
            className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-2.5 py-2 text-sm font-medium text-white shadow-sm hover:bg-blue-700 sm:px-3.5"
          >
            <Plus size={16} />
            <span className="hidden sm:inline">Add work item</span>
          </button>
        </div>
      </div>

      {/* Filter row */}
      <div className="flex flex-wrap items-center gap-2 px-4 pb-3">
        <label className="relative w-full sm:w-auto">
          <span className="sr-only">Search work items</span>
          <Search size={15} className="pointer-events-none absolute left-2.5 top-1/2 -translate-y-1/2 text-zinc-400" />
          <input
            type="search"
            value={searchText}
            maxLength={100}
            onChange={(event) => onSearchTextChange(event.target.value)}
            placeholder="Search…"
            className="h-8 w-full rounded-md sm:w-56 border border-zinc-200 pl-8 pr-2 text-sm outline-none focus:border-blue-400 focus:ring-2 focus:ring-blue-100"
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

        <div className="ml-auto flex items-center gap-1.5 text-sm text-zinc-500">
          <label htmlFor="sort-by">Sort</label>
          <select
            id="sort-by"
            value={filters.sortBy ?? "CreatedAt"}
            onChange={(event) =>
              onFiltersChange({ ...filters, sortBy: event.target.value as TaskSortField })
            }
            className="h-8 rounded-md border border-zinc-200 bg-white px-2 text-sm text-zinc-700"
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
            className="flex h-8 w-8 items-center justify-center rounded-md border border-zinc-200 text-zinc-600 hover:bg-zinc-50"
            aria-label={filters.sortDir === "Asc" ? "Ascending (click for descending)" : "Descending (click for ascending)"}
          >
            {filters.sortDir === "Asc" ? <ArrowUp size={15} /> : <ArrowDown size={15} />}
          </button>
        </div>

        {hasFilters && (
          <button
            type="button"
            onClick={onClearFilters}
            className="inline-flex h-8 items-center gap-1 rounded-md px-2.5 text-sm text-zinc-500 hover:bg-zinc-100"
          >
            <X size={14} />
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
      aria-label={label}
      className={`inline-flex items-center gap-1.5 rounded px-2.5 py-1.5 text-sm ${
        active ? "bg-zinc-100 font-medium text-zinc-900" : "text-zinc-500 hover:text-zinc-800"
      }`}
    >
      {children}
      <span className="hidden sm:inline">{label}</span>
    </button>
  );
}

function ChipGroup({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-center gap-1" role="group" aria-label={label}>
      <span className="text-sm text-zinc-400">{label}</span>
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
      className={`inline-flex h-8 min-w-8 items-center justify-center rounded-md border px-2 text-sm transition ${
        active
          ? "border-blue-300 bg-blue-50 text-blue-700"
          : "border-zinc-200 text-zinc-600 hover:bg-zinc-50"
      }`}
    >
      {children}
    </button>
  );
}
