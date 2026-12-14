"use client";

import { CalendarDays } from "lucide-react";
import type { Task } from "@/lib/api";
import { formatDueDate, isOverdue, PRIORITY_LABELS, taskKey } from "@/lib/tasks";
import { PriorityIcon } from "@/components/TaskIcons";

type Props = {
  task: Task;
  onOpen: (task: Task) => void;
};

export function TaskCard({ task, onOpen }: Props) {
  const overdue = isOverdue(task);

  return (
    <button
      type="button"
      draggable
      onDragStart={(event) => {
        event.dataTransfer.setData("text/plain", String(task.id));
        event.dataTransfer.effectAllowed = "move";
      }}
      onClick={() => onOpen(task)}
      className="w-full cursor-grab rounded-lg border border-zinc-200 bg-white p-3 text-left shadow-sm transition hover:border-zinc-300 hover:shadow active:cursor-grabbing"
    >
      <div className="text-xs text-zinc-400">{taskKey(task.id)}</div>
      <div className="mt-1 line-clamp-2 text-sm font-medium text-zinc-900">{task.title}</div>

      <div className="mt-3 flex flex-wrap items-center gap-1.5">
        <span
          className="inline-flex h-6 items-center gap-1 rounded border border-zinc-200 px-1.5 text-xs text-zinc-600"
          title={`Priority: ${PRIORITY_LABELS[task.priority]}`}
        >
          <PriorityIcon priority={task.priority} />
        </span>

        {task.dueDate && (
          <span
            className={`inline-flex h-6 items-center gap-1 rounded border px-1.5 text-xs ${
              overdue ? "border-red-200 bg-red-50 text-red-700" : "border-zinc-200 text-zinc-600"
            }`}
            title={overdue ? "Overdue" : "Due date"}
          >
            <CalendarDays size={12} />
            {formatDueDate(task.dueDate)}
          </span>
        )}
      </div>
    </button>
  );
}
