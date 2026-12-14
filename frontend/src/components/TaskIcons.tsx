import {
  Circle,
  CircleCheck,
  CircleDashed,
  CircleDot,
  CircleX,
  Minus,
  SignalHigh,
  SignalLow,
  SignalMedium,
} from "lucide-react";
import type { TaskPriority, TaskStatus } from "@/lib/api";
import { PRIORITY_LABELS, STATUS_LABELS } from "@/lib/tasks";

const iconSize = 14;

export function StatusIcon({ status }: { status: TaskStatus }) {
  const label = STATUS_LABELS[status];
  switch (status) {
    case "Backlog":
      return <CircleDashed size={iconSize} className="text-zinc-400" aria-label={label} />;
    case "Todo":
      return <Circle size={iconSize} className="text-zinc-500" aria-label={label} />;
    case "InProgress":
      return <CircleDot size={iconSize} className="text-amber-500" aria-label={label} />;
    case "Done":
      return <CircleCheck size={iconSize} className="text-emerald-600" aria-label={label} />;
    case "Cancelled":
      return <CircleX size={iconSize} className="text-zinc-400" aria-label={label} />;
  }
}

export function PriorityIcon({ priority }: { priority: TaskPriority }) {
  const label = PRIORITY_LABELS[priority];
  switch (priority) {
    case "Urgent":
      return (
        <span
          aria-label={label}
          className="inline-flex h-3.5 w-3.5 items-center justify-center rounded-[3px] bg-red-500 text-[10px] font-bold leading-none text-white"
        >
          !
        </span>
      );
    case "High":
      return <SignalHigh size={iconSize} className="text-orange-500" aria-label={label} />;
    case "Medium":
      return <SignalMedium size={iconSize} className="text-amber-500" aria-label={label} />;
    case "Low":
      return <SignalLow size={iconSize} className="text-sky-500" aria-label={label} />;
    case "None":
      return <Minus size={iconSize} className="text-zinc-400" aria-label={label} />;
  }
}
