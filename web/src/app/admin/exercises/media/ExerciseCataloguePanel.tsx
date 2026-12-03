"use client";

import type { ExerciseDetail, ExerciseMediaItem } from "../../../../lib/exerciseMedia";
import { muscleGroups, statusTone } from "../../../../lib/exerciseMedia";

export function ExerciseCataloguePanel({
  exercises,
  totalCount,
  page,
  pageSize,
  search,
  muscleFilter,
  mediaFilter,
  selectedId,
  mediaByExercise,
  loading,
  error,
  onSearch,
  onMuscleFilter,
  onMediaFilter,
  onSelect,
  onPage,
  onAdd,
  onImport,
}: {
  exercises: ExerciseDetail[];
  totalCount: number;
  page: number;
  pageSize: number;
  search: string;
  muscleFilter: string;
  mediaFilter: string;
  selectedId: string | null;
  mediaByExercise: Record<string, ExerciseMediaItem[]>;
  loading: boolean;
  error: string | null;
  onSearch: (value: string) => void;
  onMuscleFilter: (value: string) => void;
  onMediaFilter: (value: string) => void;
  onSelect: (id: string) => void;
  onPage: (page: number) => void;
  onAdd: () => void;
  onImport: () => void;
}) {
  const pages = Math.max(1, Math.ceil(totalCount / pageSize));

  return (
    <aside className="flex min-h-0 flex-col rounded-2xl border border-line bg-surface">
      <div className="border-b border-line p-4">
        <div className="flex items-start justify-between gap-3">
          <div>
            <h2 className="font-semibold">Exercises ({totalCount})</h2>
            <p className="text-xs text-muted">Canonical catalogue</p>
          </div>
          <button className="min-h-10 shrink-0 rounded-full bg-accent px-3 text-sm font-semibold text-background" type="button" onClick={onAdd}>
            + Add Exercise
          </button>
        </div>
        <button className="mt-3 min-h-9 w-full rounded-full border border-line px-3 text-xs font-semibold text-muted hover:border-accent hover:text-accent" type="button" onClick={onImport}>
          Import Exercise Library
        </button>
        <input
          aria-label="Search exercises"
          className="field mt-4"
          placeholder="Search exercises"
          value={search}
          onChange={(event) => onSearch(event.target.value)}
        />
        <div className="mt-3 grid grid-cols-2 gap-2">
          <select aria-label="Filter muscle group" className="field" value={muscleFilter} onChange={(event) => onMuscleFilter(event.target.value)}>
            <option value="">All muscles</option>
            {muscleGroups.map((group) => (
              <option key={group} value={group}>
                {group}
              </option>
            ))}
          </select>
          <select aria-label="Filter media status" className="field" value={mediaFilter} onChange={(event) => onMediaFilter(event.target.value)}>
            <option value="">Any media</option>
            <option value="with">Has media</option>
            <option value="published">Published</option>
            <option value="none">No media</option>
          </select>
        </div>
      </div>

      <div className="min-h-0 flex-1 overflow-y-auto p-2">
        {loading ? <p className="p-4 text-sm text-muted">Loading exercises…</p> : null}
        {error ? (
          <p className="p-4 text-sm text-red-300" role="alert">
            {error}
          </p>
        ) : null}
        {!loading && !error && exercises.length === 0 ? <p className="p-4 text-sm text-muted">No exercises match this search.</p> : null}
        <ul className="grid gap-2">
          {exercises.map((exercise) => {
            const media = mediaByExercise[exercise.id] ?? [];
            const videos = media.filter((item) => item.mediaType === "Video");
            const published = media.some((item) => item.status === "Published");
            const selected = selectedId === exercise.id;
            return (
              <li key={exercise.id}>
                <button
                  className={`w-full rounded-xl border px-3 py-3 text-left transition ${selected ? "border-accent bg-accent/10" : "border-transparent hover:border-line hover:bg-background/40"}`}
                  type="button"
                  onClick={() => onSelect(exercise.id)}
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="min-w-0">
                      <p className="truncate font-medium">{exercise.name}</p>
                      <p className="mt-1 truncate text-xs text-muted">
                        {[exercise.muscleGroup, exercise.equipment].filter(Boolean).join(" · ")}
                      </p>
                    </div>
                    <span className={`rounded-full px-2 py-0.5 text-[11px] ${published ? statusTone("Published") : videos.length ? statusTone("Pending") : "bg-white/10 text-muted"}`}>
                      {published ? "Published" : videos.length ? "Draft" : "No media"}
                    </span>
                  </div>
                  <p className="mt-2 text-xs text-accent">{videos.length} Video{videos.length === 1 ? "" : "s"}</p>
                </button>
              </li>
            );
          })}
        </ul>
      </div>

      <div className="flex items-center justify-between gap-2 border-t border-line p-3 text-xs text-muted">
        <button className="min-h-9 rounded-full border border-line px-3 disabled:opacity-40" disabled={page <= 1} type="button" onClick={() => onPage(page - 1)}>
          Prev
        </button>
        <span>
          Page {page} of {pages}
        </span>
        <button className="min-h-9 rounded-full border border-line px-3 disabled:opacity-40" disabled={page >= pages} type="button" onClick={() => onPage(page + 1)}>
          Next
        </button>
      </div>
    </aside>
  );
}
