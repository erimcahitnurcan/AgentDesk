"use client";

import { useEffect, useRef, useState } from "react";
import { Trash, X } from "lucide-react";
import {
  createTask,
  deleteTask,
  updateTask,
  type Task,
  type TaskInput,
  type TaskPriority,
  type TaskStatus,
} from "@/lib/api";
import { PRIORITY_LABELS, STATUS_LABELS, TASK_PRIORITIES, TASK_STATUSES, taskKey } from "@/lib/tasks";

type Props = {
  /** The task being edited, or null when creating a new one. */
  task: Task | null;
  initial: TaskInput;
  onClose: () => void;
  onSaved: (task: Task) => void;
  onDeleted: (id: number) => void;
};

const TITLE_MAX = 200;
const DESCRIPTION_MAX = 4000;

export function TaskDialog({ task, initial, onClose, onSaved, onDeleted }: Props) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleRef = useRef<HTMLInputElement>(null);
  const [form, setForm] = useState<TaskInput>(initial);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmingDelete, setConfirmingDelete] = useState(false);

  // The parent mounts this component only while the dialog is open.
  // Focus the title after showModal(), which would otherwise move focus to the first button.
  useEffect(() => {
    dialogRef.current?.showModal();
    titleRef.current?.focus();
  }, []);

  const isEdit = task !== null;

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    const title = form.title.trim();
    if (!title) {
      setError("Title is required.");
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const payload: TaskInput = {
        ...form,
        title,
        description: form.description?.trim() ? form.description : null,
      };
      const saved = isEdit ? await updateTask(task.id, payload) : await createTask(payload);
      onSaved(saved);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not save the work item.");
      setBusy(false);
    }
  }

  async function handleDelete() {
    if (!isEdit) return;
    setBusy(true);
    setError(null);
    try {
      await deleteTask(task.id);
      onDeleted(task.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not delete the work item.");
      setBusy(false);
      setConfirmingDelete(false);
    }
  }

  return (
    <dialog
      ref={dialogRef}
      onClose={onClose}
      aria-labelledby="task-dialog-title"
      className="m-auto w-full max-w-lg rounded-xl border border-zinc-200 p-0 shadow-xl backdrop:bg-zinc-900/30"
    >
      <form onSubmit={handleSubmit} className="flex flex-col gap-4 p-5">
        <div className="flex items-center gap-2">
          <h2 id="task-dialog-title" className="text-sm font-semibold">
            {isEdit ? `Edit ${taskKey(task.id)}` : "New work item"}
          </h2>
          <button
            type="button"
            onClick={() => dialogRef.current?.close()}
            className="ml-auto rounded p-1 text-zinc-400 hover:bg-zinc-100 hover:text-zinc-700"
            aria-label="Close"
          >
            <X size={16} />
          </button>
        </div>

        <label className="flex flex-col gap-1 text-xs font-medium text-zinc-600">
          Title
          <input
            ref={titleRef}
            required
            maxLength={TITLE_MAX}
            value={form.title}
            onChange={(event) => setForm({ ...form, title: event.target.value })}
            placeholder="What needs to be done?"
            className="rounded-md border border-zinc-200 px-3 py-2 text-sm font-normal text-zinc-900 outline-none focus:border-blue-400 focus:ring-2 focus:ring-blue-100"
          />
        </label>

        <label className="flex flex-col gap-1 text-xs font-medium text-zinc-600">
          Description
          <textarea
            rows={4}
            maxLength={DESCRIPTION_MAX}
            value={form.description ?? ""}
            onChange={(event) => setForm({ ...form, description: event.target.value })}
            placeholder="Add details (optional)"
            className="resize-y rounded-md border border-zinc-200 px-3 py-2 text-sm font-normal text-zinc-900 outline-none focus:border-blue-400 focus:ring-2 focus:ring-blue-100"
          />
        </label>

        <div className="grid grid-cols-3 gap-3">
          <label className="flex flex-col gap-1 text-xs font-medium text-zinc-600">
            Status
            <select
              value={form.status}
              onChange={(event) => setForm({ ...form, status: event.target.value as TaskStatus })}
              className="rounded-md border border-zinc-200 bg-white px-2 py-2 text-sm font-normal text-zinc-900"
            >
              {TASK_STATUSES.map((status) => (
                <option key={status} value={status}>
                  {STATUS_LABELS[status]}
                </option>
              ))}
            </select>
          </label>

          <label className="flex flex-col gap-1 text-xs font-medium text-zinc-600">
            Priority
            <select
              value={form.priority}
              onChange={(event) => setForm({ ...form, priority: event.target.value as TaskPriority })}
              className="rounded-md border border-zinc-200 bg-white px-2 py-2 text-sm font-normal text-zinc-900"
            >
              {TASK_PRIORITIES.map((priority) => (
                <option key={priority} value={priority}>
                  {PRIORITY_LABELS[priority]}
                </option>
              ))}
            </select>
          </label>

          <label className="flex flex-col gap-1 text-xs font-medium text-zinc-600">
            Due date
            <input
              type="date"
              value={form.dueDate ?? ""}
              onChange={(event) => setForm({ ...form, dueDate: event.target.value || null })}
              className="rounded-md border border-zinc-200 px-2 py-1.5 text-sm font-normal text-zinc-900"
            />
          </label>
        </div>

        {error && (
          <p role="alert" className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
            {error}
          </p>
        )}

        <div className="flex items-center gap-2 pt-1">
          {isEdit &&
            (confirmingDelete ? (
              <span className="flex items-center gap-2 text-xs text-zinc-600">
                Delete permanently?
                <button
                  type="button"
                  disabled={busy}
                  onClick={handleDelete}
                  className="rounded-md bg-red-600 px-2.5 py-1.5 font-medium text-white hover:bg-red-700 disabled:opacity-50"
                >
                  Delete
                </button>
                <button
                  type="button"
                  onClick={() => setConfirmingDelete(false)}
                  className="rounded-md px-2 py-1.5 hover:bg-zinc-100"
                >
                  Keep
                </button>
              </span>
            ) : (
              <button
                type="button"
                onClick={() => setConfirmingDelete(true)}
                className="inline-flex items-center gap-1 rounded-md px-2 py-1.5 text-xs text-red-600 hover:bg-red-50"
              >
                <Trash size={13} />
                Delete
              </button>
            ))}

          <button
            type="button"
            onClick={() => dialogRef.current?.close()}
            className="ml-auto rounded-md px-3 py-1.5 text-sm text-zinc-600 hover:bg-zinc-100"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={busy}
            className="rounded-md bg-blue-600 px-3 py-1.5 text-sm font-medium text-white hover:bg-blue-700 disabled:opacity-50"
          >
            {busy ? "Saving…" : isEdit ? "Save changes" : "Create"}
          </button>
        </div>
      </form>
    </dialog>
  );
}
