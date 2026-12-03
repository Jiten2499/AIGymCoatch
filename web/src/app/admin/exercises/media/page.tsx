"use client";

import { useMutation, useQueries, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useMemo, useState } from "react";
import { PageState } from "../../../../components/AdminShell";
import { ApiError } from "../../../../lib/api";
import {
  archiveExerciseMedia,
  getExercise,
  listExerciseMedia,
  listExercises,
  muscleGroups,
  publishExerciseMedia,
  type ExerciseDetail,
  type ExerciseMediaItem,
} from "../../../../lib/exerciseMedia";
import { ExerciseCataloguePanel } from "./ExerciseCataloguePanel";
import { ExerciseFormDialog } from "./ExerciseFormDialog";
import { ExerciseMediaWorkspace } from "./ExerciseMediaWorkspace";
import { ImportExerciseLibraryDialog } from "./ImportExerciseLibraryDialog";
import { MediaUploadPanel } from "./MediaUploadPanel";

const pageSize = 20;

export default function ExerciseMediaLibraryPage() {
  const client = useQueryClient();
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [muscleFilter, setMuscleFilter] = useState("");
  const [mediaFilter, setMediaFilter] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [formMode, setFormMode] = useState<"create" | "edit" | null>(null);
  const [importOpen, setImportOpen] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setSearch(searchInput);
      setPage(1);
    }, 300);
    return () => window.clearTimeout(handle);
  }, [searchInput]);

  const catalogue = useQuery({
    queryKey: ["exercises", search, page, pageSize],
    queryFn: () => listExercises(search, page, pageSize),
  });

  const filteredItems = useMemo(() => {
    const items = catalogue.data?.items ?? [];
    return items.filter((item) => !muscleFilter || item.muscleGroup === muscleFilter);
  }, [catalogue.data?.items, muscleFilter]);

  const mediaQueries = useQueries({
    queries: filteredItems.map((exercise) => ({
      queryKey: ["exercise-media", exercise.id],
      queryFn: () => listExerciseMedia(exercise.id),
      staleTime: 30_000,
    })),
  });

  const mediaByExercise = useMemo(() => {
    const map: Record<string, ExerciseMediaItem[]> = {};
    filteredItems.forEach((exercise, index) => {
      map[exercise.id] = mediaQueries[index]?.data ?? [];
    });
    return map;
  }, [filteredItems, mediaQueries]);

  const visibleExercises = useMemo(() => {
    if (!mediaFilter) return filteredItems;
    return filteredItems.filter((exercise) => {
      const media = mediaByExercise[exercise.id] ?? [];
      if (mediaFilter === "none") return media.length === 0;
      if (mediaFilter === "with") return media.length > 0;
      if (mediaFilter === "published") return media.some((item) => item.status === "Published");
      return true;
    });
  }, [filteredItems, mediaByExercise, mediaFilter]);

  const effectiveSelectedId = selectedId ?? visibleExercises[0]?.id ?? null;

  const selected = useQuery({
    queryKey: ["exercise", effectiveSelectedId],
    enabled: Boolean(effectiveSelectedId),
    queryFn: () => getExercise(effectiveSelectedId!),
  });

  const selectedMedia = useQuery({
    queryKey: ["exercise-media", effectiveSelectedId],
    enabled: Boolean(effectiveSelectedId),
    queryFn: () => listExerciseMedia(effectiveSelectedId!),
  });

  const publish = useMutation({
    mutationFn: (mediaId: string) => publishExerciseMedia(mediaId),
    onSuccess: async () => {
      setNotice("Media published. Eligible mobile users can now stream it.");
      await client.invalidateQueries({ queryKey: ["exercise-media", effectiveSelectedId] });
      await client.invalidateQueries({ queryKey: ["exercise", effectiveSelectedId] });
      await client.invalidateQueries({ queryKey: ["exercises"] });
    },
    onError: (err: unknown) => setNotice(err instanceof ApiError ? err.message : "Publish failed."),
  });

  const archive = useMutation({
    mutationFn: (mediaId: string) => archiveExerciseMedia(mediaId),
    onSuccess: async () => {
      setNotice("Media archived.");
      await client.invalidateQueries({ queryKey: ["exercise-media", effectiveSelectedId] });
      await client.invalidateQueries({ queryKey: ["exercise", effectiveSelectedId] });
      await client.invalidateQueries({ queryKey: ["exercises"] });
    },
    onError: (err: unknown) => setNotice(err instanceof ApiError ? err.message : "Archive failed."),
  });

  function handleUploaded(_item: ExerciseMediaItem, message: string) {
    setNotice(message);
    void client.invalidateQueries({ queryKey: ["exercise-media", effectiveSelectedId] });
    void client.invalidateQueries({ queryKey: ["exercise", effectiveSelectedId] });
    void client.invalidateQueries({ queryKey: ["exercises"] });
  }

  function handleSaved(exercise: ExerciseDetail) {
    const editing = formMode === "edit";
    setFormMode(null);
    setNotice(editing ? `Updated ${exercise.name}.` : `Created ${exercise.name}.`);
    setSelectedId(exercise.id);
    void client.invalidateQueries({ queryKey: ["exercises"] });
    void client.invalidateQueries({ queryKey: ["exercise", exercise.id] });
  }

  const catalogueError = catalogue.error instanceof ApiError ? catalogue.error.message : catalogue.isError ? "Could not load exercises." : null;
  const mediaError = selectedMedia.error instanceof ApiError ? selectedMedia.error.message : selectedMedia.isError ? "Could not load media." : null;

  return (
    <PageState error={null} loading={false} onRetry={() => void catalogue.refetch()}>
      <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold">Exercise Media Library</h1>
          <p className="mt-2 max-w-2xl text-muted">
            Upload private demonstration videos to Google Drive, preview them, then publish for GrowFit workout plans.
          </p>
        </div>
        <p className="text-sm text-muted">Muscle filters: {muscleGroups.length} groups</p>
      </div>

      {notice ? (
        <p className="mb-4 rounded-xl border border-line bg-surface px-4 py-3 text-sm" role="status">
          {notice}
        </p>
      ) : null}

      <div className="grid gap-4 xl:grid-cols-[minmax(16rem,20rem)_minmax(0,1fr)_minmax(16rem,20rem)]">
        <div className="min-h-[36rem]">
          <ExerciseCataloguePanel
            error={catalogueError}
            exercises={visibleExercises}
            loading={catalogue.isLoading}
            mediaByExercise={mediaByExercise}
            mediaFilter={mediaFilter}
            muscleFilter={muscleFilter}
            page={page}
            pageSize={pageSize}
            search={searchInput}
            selectedId={effectiveSelectedId}
            totalCount={catalogue.data?.totalCount ?? 0}
            onAdd={() => setFormMode("create")}
            onImport={() => setImportOpen(true)}
            onMediaFilter={(value) => {
              setMediaFilter(value);
            }}
            onMuscleFilter={(value) => {
              setMuscleFilter(value);
            }}
            onPage={setPage}
            onSearch={setSearchInput}
            onSelect={setSelectedId}
          />
        </div>

        <ExerciseMediaWorkspace
          archivingId={archive.isPending ? (archive.variables as string) : null}
          error={mediaError}
          exercise={selected.data ?? null}
          loading={selected.isLoading || selectedMedia.isLoading}
          media={selectedMedia.data ?? []}
          publishingId={publish.isPending ? (publish.variables as string) : null}
          onArchive={(mediaId) => archive.mutate(mediaId)}
          onEdit={() => setFormMode("edit")}
          onPublish={(mediaId) => publish.mutate(mediaId)}
        />

        <MediaUploadPanel exercise={selected.data ?? null} onUploaded={handleUploaded} />
      </div>

      {importOpen ? (
        <ImportExerciseLibraryDialog
          onClose={() => setImportOpen(false)}
          onImported={(report) => {
            setNotice(`Exercise library import added ${report.insertedCount} exercises and skipped ${report.skippedCount} that already exist.`);
            void client.invalidateQueries({ queryKey: ["exercises"] });
          }}
        />
      ) : null}
      {formMode === "create" ? <ExerciseFormDialog onCancel={() => setFormMode(null)} onSaved={handleSaved} /> : null}
      {formMode === "edit" && selected.data ? (
        <ExerciseFormDialog exercise={selected.data} onCancel={() => setFormMode(null)} onSaved={handleSaved} />
      ) : null}
    </PageState>
  );
}
