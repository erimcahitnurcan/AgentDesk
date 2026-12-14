"use client";

import { useState } from "react";
import { Plus } from "lucide-react";
import type { Task, TaskStatus } from "@/lib/api";
import { groupByStatus, STATUS_LABELS, TASK_STATUSES } from "@/lib/tasks";
import { StatusIcon } from "@/components/TaskIcons";
import { TaskCard } from "@/components/TaskCard";

type Props = {
  tasks: Task[];
  onOpen: (task: Task) => void;
  onCreateIn: (status: TaskStatus) => void;
  onMove: (task: Task, status: TaskStatus) => void;
};

export function KanbanBoard({ tasks, onOpen, onCreateIn, onMove }: Props) {
  const groups = groupByStatus(tasks);
  const [dropTarget, setDropTarget] = useState<TaskStatus | null>(null);

  function handleDrop(status: TaskStatus, taskId: string) {
    setDropTarget(null);
    const task = tasks.find((t) => String(t.id) === taskId);
    if (task && task.status !== status) {
      onMove(task, status);
    }
  }

  return (
    <div className="flex h-full gap-3 overflow-x-auto p-4">
      {TASK_STATUSES.map((status) => (
        <section
          key={status}
          aria-label={STATUS_LABELS[status]}
          onDragOver={(event) => {
            event.preventDefault();
            setDropTarget(status);
          }}
          onDragLeave={() => setDropTarget((current) => (current === status ? null : current))}
          onDrop={(event) => {
            event.preventDefault();
            handleDrop(status, event.dataTransfer.getData("text/plain"));
          }}
          className={`flex w-72 shrink-0 flex-col rounded-xl p-2 transition ${
            dropTarget === status ? "bg-blue-50 ring-2 ring-blue-200" : "bg-zinc-100/70"
          }`}
        >
          <header className="flex items-center gap-2 px-1 pb-2 pt-1 text-sm">
            <StatusIcon status={status} />
            <span className="font-medium text-zinc-800">{STATUS_LABELS[status]}</span>
            <span className="text-zinc-400">{groups[status].length}</span>
            <button
              type="button"
              onClick={() => onCreateIn(status)}
              className="ml-auto rounded p-1 text-zinc-400 hover:bg-zinc-200 hover:text-zinc-700"
              aria-label={`Add work item to ${STATUS_LABELS[status]}`}
            >
              <Plus size={14} />
            </button>
          </header>

          <div className="flex min-h-16 flex-1 flex-col gap-2 overflow-y-auto">
            {groups[status].map((task) => (
              <TaskCard key={task.id} task={task} onOpen={onOpen} />
            ))}
          </div>

          <button
            type="button"
            onClick={() => onCreateIn(status)}
            className="mt-2 flex items-center gap-1 rounded-md px-2 py-1.5 text-xs text-zinc-500 hover:bg-zinc-200/70"
          >
            <Plus size={12} />
            New work item
          </button>
        </section>
      ))}
    </div>
  );
}
