"use client";

import { useCallback, useEffect, useState } from "react";
import { listTasks, type Task } from "@/lib/api";

type TasksState = {
  tasks: Task[];
  totalCount: number;
  loading: boolean;
  error: string | null;
};

/**
 * Loads GET /api/tasks for the given query string and refetches whenever it changes.
 * Keeps showing the previous result while a new one loads, so the board doesn't flash.
 */
export function useTasks(query: string) {
  const [state, setState] = useState<TasksState>({
    tasks: [],
    totalCount: 0,
    loading: true,
    error: null,
  });
  const [version, setVersion] = useState(0);

  useEffect(() => {
    const controller = new AbortController();

    listTasks(query, controller.signal)
      .then((page) =>
        setState({ tasks: page.items, totalCount: page.totalCount, loading: false, error: null }),
      )
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setState((previous) => ({
          ...previous,
          loading: false,
          error: error instanceof Error ? error.message : "Could not load tasks.",
        }));
      });

    return () => controller.abort();
  }, [query, version]);

  /** Refetch with the current query (after create/update/delete). */
  const reload = useCallback(() => setVersion((v) => v + 1), []);

  /** Optimistically swap one task in place, e.g. while a drag-and-drop update is saving. */
  const replaceLocally = useCallback((task: Task) => {
    setState((previous) => ({
      ...previous,
      tasks: previous.tasks.map((t) => (t.id === task.id ? task : t)),
    }));
  }, []);

  return { ...state, reload, replaceLocally };
}
