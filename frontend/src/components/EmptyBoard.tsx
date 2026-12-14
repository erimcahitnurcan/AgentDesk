import { Plus, SearchX, X } from "lucide-react";

type Props = {
  filtered: boolean;
  onClearFilters: () => void;
  onCreate: () => void;
};

/** Shown when the board has no work items to display: explains why and offers the next step. */
export function EmptyBoard({ filtered, onClearFilters, onCreate }: Props) {
  return (
    <div className="mx-4 mt-4 flex flex-col items-center gap-2 rounded-lg border border-dashed border-zinc-300 bg-white px-6 py-6 text-center">
      <SearchX size={22} className="text-zinc-400" />
      <p className="text-sm font-medium text-zinc-800">
        {filtered ? "No work items match these filters" : "No work items yet"}
      </p>
      <p className="text-sm text-zinc-500">
        {filtered
          ? "Try a different search or clear the filters."
          : "Create your first one, or ask the AI assistant to propose it."}
      </p>
      <button
        type="button"
        onClick={filtered ? onClearFilters : onCreate}
        className="mt-1 inline-flex items-center gap-1.5 rounded-md border border-zinc-200 px-3 py-1.5 text-sm text-zinc-700 hover:bg-zinc-50"
      >
        {filtered ? <X size={14} /> : <Plus size={14} />}
        {filtered ? "Clear filters" : "New work item"}
      </button>
    </div>
  );
}
