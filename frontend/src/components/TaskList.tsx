"use client";

import type { Task } from "@/lib/api";
import { formatDueDate, isOverdue, PRIORITY_LABELS, STATUS_LABELS, taskKey } from "@/lib/tasks";
import { PriorityIcon, StatusIcon } from "@/components/TaskIcons";

type Props = {
  tasks: Task[];
  onOpen: (task: Task) => void;
};

export function TaskList({ tasks, onOpen }: Props) {
  if (tasks.length === 0) {
    return <p className="p-8 text-center text-sm text-zinc-500">No work items match these filters.</p>;
  }

  return (
    <div className="overflow-x-auto p-4">
      <table className="w-full min-w-[640px] border-separate border-spacing-0 text-sm">
        <thead>
          <tr className="text-left text-xs text-zinc-500">
            <th className="border-b border-zinc-200 px-3 py-2 font-medium">Key</th>
            <th className="border-b border-zinc-200 px-3 py-2 font-medium">Title</th>
            <th className="border-b border-zinc-200 px-3 py-2 font-medium">Status</th>
            <th className="border-b border-zinc-200 px-3 py-2 font-medium">Priority</th>
            <th className="border-b border-zinc-200 px-3 py-2 font-medium">Due</th>
          </tr>
        </thead>
        <tbody>
          {tasks.map((task) => (
            <tr key={task.id} className="hover:bg-zinc-50">
              <td className="border-b border-zinc-100 px-3 py-2 text-xs text-zinc-400">{taskKey(task.id)}</td>
              <td className="border-b border-zinc-100 px-3 py-2">
                <button
                  type="button"
                  onClick={() => onOpen(task)}
                  className="text-left font-medium text-zinc-900 hover:text-blue-700 hover:underline"
                >
                  {task.title}
                </button>
              </td>
              <td className="border-b border-zinc-100 px-3 py-2">
                <span className="inline-flex items-center gap-1.5 text-zinc-700">
                  <StatusIcon status={task.status} />
                  {STATUS_LABELS[task.status]}
                </span>
              </td>
              <td className="border-b border-zinc-100 px-3 py-2">
                <span className="inline-flex items-center gap-1.5 text-zinc-700">
                  <PriorityIcon priority={task.priority} />
                  {PRIORITY_LABELS[task.priority]}
                </span>
              </td>
              <td
                className={`border-b border-zinc-100 px-3 py-2 ${
                  isOverdue(task) ? "font-medium text-red-600" : "text-zinc-600"
                }`}
              >
                {task.dueDate ? formatDueDate(task.dueDate) : "—"}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
