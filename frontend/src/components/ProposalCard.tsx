"use client";

import { useState } from "react";
import { Check, LoaderCircle, Pencil, Plus, Trash, X } from "lucide-react";
import { decideProposal, type Proposal } from "@/lib/api";
import { proposalRows, proposalTitle } from "@/lib/proposals";

type Props = {
  proposal: Proposal;
  /** Called after the proposal was approved or rejected. */
  onDecided: (proposal: Proposal, applied: boolean) => void;
  /** Called when the decision failed (e.g. 409: the task changed since the proposal was made). */
  onFailed: (message: string) => void;
};

const ACTION_STYLE = {
  Create: { icon: Plus, className: "text-emerald-700 bg-emerald-50 border-emerald-200" },
  Update: { icon: Pencil, className: "text-blue-700 bg-blue-50 border-blue-200" },
  Delete: { icon: Trash, className: "text-red-700 bg-red-50 border-red-200" },
} as const;

/**
 * Approval card for one AI proposal. Shows the concrete change (live current values vs. stored
 * proposed values), not the assistant's summary, and applies it only on an explicit click.
 */
export function ProposalCard({ proposal, onDecided, onFailed }: Props) {
  const [busy, setBusy] = useState<"approve" | "reject" | null>(null);
  const style = ACTION_STYLE[proposal.action];
  const Icon = style.icon;
  const rows = proposalRows(proposal);

  async function decide(decision: "approve" | "reject") {
    setBusy(decision);
    try {
      const result = await decideProposal(proposal.id, decision);
      onDecided(result, decision === "approve");
    } catch (err) {
      setBusy(null);
      onFailed(err instanceof Error ? err.message : "Could not save your decision.");
    }
  }

  return (
    <article className="rounded-lg border border-zinc-200 bg-white p-3 shadow-sm" aria-label={proposalTitle(proposal)}>
      <header className="flex items-start gap-2">
        <span className={`inline-flex items-center gap-1 rounded border px-1.5 py-0.5 text-xs font-medium ${style.className}`}>
          <Icon size={12} />
          {proposal.action}
        </span>
        <h3 className="min-w-0 flex-1 text-sm font-medium text-zinc-900">{proposalTitle(proposal)}</h3>
      </header>

      {rows.length > 0 && (
        <table className="mt-2 w-full text-xs">
          <tbody>
            {rows.map((row) => (
              <tr key={row.field} className="align-top">
                <th scope="row" className="w-20 py-0.5 pr-2 text-left font-normal text-zinc-500">
                  {row.field}
                </th>
                <td className="py-0.5 text-zinc-800">
                  {row.before !== null && (
                    <>
                      <span className="text-zinc-400 line-through">{row.before}</span>
                      <span className="px-1 text-zinc-400">→</span>
                    </>
                  )}
                  <span className="whitespace-pre-wrap font-medium">{row.after}</span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {proposal.action === "Delete" && (
        <p className="mt-2 text-xs text-red-700">The work item will be deleted. Its history stays in the activity log.</p>
      )}

      {proposal.reason && <p className="mt-2 text-xs italic text-zinc-500">“{proposal.reason}”</p>}

      <div className="mt-3 flex gap-2">
        <button
          type="button"
          onClick={() => void decide("approve")}
          disabled={busy !== null}
          className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-md bg-emerald-600 px-3 py-1.5 text-sm font-medium text-white hover:bg-emerald-700 disabled:opacity-50"
        >
          {busy === "approve" ? <LoaderCircle size={14} className="animate-spin" /> : <Check size={14} />}
          Approve
        </button>
        <button
          type="button"
          onClick={() => void decide("reject")}
          disabled={busy !== null}
          className="inline-flex flex-1 items-center justify-center gap-1.5 rounded-md border border-zinc-200 px-3 py-1.5 text-sm text-zinc-700 hover:bg-zinc-50 disabled:opacity-50"
        >
          {busy === "reject" ? <LoaderCircle size={14} className="animate-spin" /> : <X size={14} />}
          Reject
        </button>
      </div>
    </article>
  );
}
