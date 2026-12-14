"use client";

import { useState } from "react";
import { LoaderCircle, RefreshCw } from "lucide-react";
import { getTask, updateTask, type Task, type TaskInput, type TaskStatus } from "@/lib/api";
import { buildTaskQuery, EMPTY_TASK_INPUT, hasActiveFilters, toTaskInput, type TaskFilters } from "@/lib/tasks";
import { useDebouncedValue } from "@/hooks/useDebouncedValue";
import { useTasks } from "@/hooks/useTasks";
import { MobileNav, Sidebar } from "@/components/Sidebar";
import { TaskToolbar, type ViewMode } from "@/components/TaskToolbar";
import { KanbanBoard } from "@/components/KanbanBoard";
import { TaskList } from "@/components/TaskList";
import { EmptyBoard } from "@/components/EmptyBoard";
import { TaskDialog } from "@/components/TaskDialog";
import { AssistantPanel } from "@/components/AssistantPanel";

/** The API caps a page at 100; the board shows one page. */
const PAGE_SIZE = 100;

type DialogState =
  | { kind: "closed" }
  | { kind: "create"; initial: TaskInput }
  | { kind: "edit"; task: Task };

export default function WorkItemsPage() {
  const [view, setView] = useState<ViewMode>("kanban");
  const [filters, setFilters] = useState<TaskFilters>({ sortBy: "CreatedAt", sortDir: "Desc" });
  const [searchText, setSearchText] = useState("");
  const [dialog, setDialog] = useState<DialogState>({ kind: "closed" });
  const [dialogKey, setDialogKey] = useState(0);
  const [notice, setNotice] = useState<string | null>(null);
  const [assistantOpen, setAssistantOpen] = useState(false);

  const search = useDebouncedValue(searchText);
  // Status filtering only applies to the list view; the board shows statuses as columns.
  const query = buildTaskQuery({
    ...filters,
    status: view === "list" ? filters.status : undefined,
    search,
    pageSize: PAGE_SIZE,
  });
  const { tasks, totalCount, loading, error, reload, replaceLocally } = useTasks(query);
  const hasFilters = hasActiveFilters(view === "list" ? filters : { ...filters, status: undefined }, searchText);

  function clearFilters() {
    setSearchText("");
    setFilters({ sortBy: filters.sortBy, sortDir: filters.sortDir });
  }

  function openCreate(status: TaskStatus = "Backlog") {
    setDialogKey((k) => k + 1);
    setDialog({ kind: "create", initial: { ...EMPTY_TASK_INPUT, status } });
  }

  function openEdit(task: Task) {
    setDialogKey((k) => k + 1);
    setDialog({ kind: "edit", task });
  }

  /** Opens a task the assistant referenced; it may be outside the current filters. */
  async function openTaskById(id: number) {
    const loaded = tasks.find((t) => t.id === id);
    if (loaded) {
      openEdit(loaded);
      return;
    }
    try {
      openEdit(await getTask(id));
    } catch (err) {
      setNotice(err instanceof Error ? err.message : "Could not open the work item.");
    }
  }

  async function moveTask(task: Task, status: TaskStatus) {
    replaceLocally({ ...task, status });
    try {
      await updateTask(task.id, { ...toTaskInput(task), status });
      reload();
    } catch (err) {
      setNotice(err instanceof Error ? err.message : "Could not move the work item.");
      reload();
    }
  }

  return (
    <div className="flex h-screen bg-white text-zinc-900">
      <Sidebar onNewTask={() => openCreate()} />

      <main className="flex min-w-0 flex-1 flex-col">
        <MobileNav />
        <TaskToolbar
          view={view}
          onViewChange={setView}
          filters={filters}
          onFiltersChange={setFilters}
          searchText={searchText}
          onSearchTextChange={setSearchText}
          onClearFilters={clearFilters}
          totalCount={totalCount}
          onAdd={() => openCreate()}
          assistantOpen={assistantOpen}
          onToggleAssistant={() => setAssistantOpen((open) => !open)}
        />

        {notice && (
          <div role="alert" className="flex items-center gap-3 border-b border-red-100 bg-red-50 px-4 py-2 text-sm text-red-700">
            {notice}
            <button type="button" onClick={() => setNotice(null)} className="ml-auto text-xs underline">
              Dismiss
            </button>
          </div>
        )}

        <div className="relative min-h-0 flex-1 overflow-auto bg-zinc-50/60">
          {error ? (
            <div className="m-8 rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-700" role="alert">
              <p className="font-medium">Could not load work items.</p>
              <p className="mt-1">{error}</p>
              <button
                type="button"
                onClick={reload}
                className="mt-3 inline-flex items-center gap-1.5 rounded-md border border-red-200 bg-white px-2.5 py-1 text-xs hover:bg-red-100"
              >
                <RefreshCw size={12} />
                Retry
              </button>
            </div>
          ) : loading ? (
            <div className="flex h-full items-center justify-center gap-2 text-sm text-zinc-500">
              <LoaderCircle size={16} className="animate-spin" />
              Loading work items…
            </div>
          ) : (
            <>
              {tasks.length === 0 && (
                <EmptyBoard filtered={hasFilters} onClearFilters={clearFilters} onCreate={() => openCreate()} />
              )}
              {view === "kanban" ? (
                <KanbanBoard tasks={tasks} onOpen={openEdit} onCreateIn={openCreate} onMove={moveTask} />
              ) : (
                tasks.length > 0 && <TaskList tasks={tasks} onOpen={openEdit} />
              )}
            </>
          )}

          {!loading && !error && totalCount > tasks.length && (
            <p className="px-4 pb-4 text-xs text-zinc-500">
              Showing the first {tasks.length} of {totalCount} work items. Narrow the filters to see the rest.
            </p>
          )}
        </div>
      </main>

      {assistantOpen && (
        <AssistantPanel
          onClose={() => setAssistantOpen(false)}
          onOpenTask={(id) => void openTaskById(id)}
          onBoardChanged={reload}
        />
      )}

      {dialog.kind !== "closed" && (
        <TaskDialog
          key={dialogKey}
          task={dialog.kind === "edit" ? dialog.task : null}
          initial={dialog.kind === "edit" ? toTaskInput(dialog.task) : dialog.initial}
          onClose={() => setDialog({ kind: "closed" })}
          onSaved={() => {
            setDialog({ kind: "closed" });
            reload();
          }}
          onDeleted={() => {
            setDialog({ kind: "closed" });
            reload();
          }}
        />
      )}
    </div>
  );
}
