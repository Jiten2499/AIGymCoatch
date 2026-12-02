"use client";

import { useMemo, useState } from "react";
import { ConfirmDialog } from "../../../../components/ConfirmDialog";
import {
  formatBytes,
  formatDuration,
  statusTone,
  type ExerciseDetail,
  type ExerciseMediaItem,
} from "../../../../lib/exerciseMedia";
import { MediaPreviewPlayer } from "./MediaPreviewPlayer";

type Tab = "media" | "details" | "instructions" | "mistakes" | "variations" | "muscles";

export function ExerciseMediaWorkspace({
  exercise,
  media,
  loading,
  error,
  onPublish,
  onArchive,
  onEdit,
  publishingId,
  archivingId,
}: {
  exercise: ExerciseDetail | null;
  media: ExerciseMediaItem[];
  loading: boolean;
  error: string | null;
  onPublish: (mediaId: string) => void;
  onArchive: (mediaId: string) => void;
  onEdit: () => void;
  publishingId: string | null;
  archivingId: string | null;
}) {
  const [tab, setTab] = useState<Tab>("media");
  const [selectedMediaId, setSelectedMediaId] = useState<string | null>(null);
  const [confirmArchiveId, setConfirmArchiveId] = useState<string | null>(null);
  const [mobilePreview, setMobilePreview] = useState(false);

  const videos = useMemo(() => media.filter((item) => item.mediaType === "Video"), [media]);
  const thumbnails = useMemo(() => media.filter((item) => item.mediaType === "Thumbnail"), [media]);
  const primaryVideo = videos.find((item) => item.isPrimary && item.status === "Published") ?? videos.find((item) => item.isPrimary) ?? videos[0] ?? null;
  const primaryThumb = thumbnails.find((item) => item.isPrimary && item.status === "Published") ?? thumbnails[0] ?? null;
  const selected = media.find((item) => item.id === selectedMediaId) ?? primaryVideo ?? primaryThumb ?? null;

  if (!exercise) {
    return (
      <section className="flex min-h-[28rem] items-center justify-center rounded-2xl border border-dashed border-line bg-surface/60 p-8 text-center text-muted">
        Select an exercise from the catalogue to manage demonstration media.
      </section>
    );
  }

  const published = media.some((item) => item.status === "Published");

  return (
    <section className="rounded-2xl border border-line bg-surface p-5">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="text-2xl font-semibold">{exercise.name}</h2>
            <span className={`rounded-full px-2.5 py-1 text-xs ${published ? statusTone("Published") : statusTone("Pending")}`}>
              {published ? "Published" : "Draft"}
            </span>
          </div>
          <p className="mt-1 text-sm text-muted">
            {[exercise.muscleGroup, exercise.equipment, exercise.exerciseType, exercise.difficulty].filter(Boolean).join(" · ")}
          </p>
          <p className="mt-1 font-mono text-xs text-muted">{exercise.id}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <button className="min-h-11 rounded-full border border-line px-4" type="button" onClick={() => setMobilePreview(true)}>
            Preview (App)
          </button>
          <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background" type="button" onClick={onEdit}>
            Edit Exercise
          </button>
        </div>
      </div>

      <div className="mt-5 flex flex-wrap gap-2">
        {(
          [
            ["media", "Media"],
            ["details", "Details"],
            ["instructions", "Instructions"],
            ["mistakes", "Mistakes"],
            ["variations", "Variations"],
            ["muscles", "Muscles"],
          ] as const
        ).map(([id, label]) => (
          <button
            key={id}
            className={`min-h-10 rounded-full px-4 text-sm ${tab === id ? "bg-accent font-semibold text-background" : "border border-line text-muted"}`}
            type="button"
            onClick={() => setTab(id)}
          >
            {label}
          </button>
        ))}
      </div>

      <div className="mt-5">
        {tab === "media" ? (
          <div className="grid gap-5">
            {loading ? <p className="text-sm text-muted">Loading media…</p> : null}
            {error ? (
              <p className="text-sm text-red-300" role="alert">
                {error}
              </p>
            ) : null}
            <div className="relative">
              {selected?.isPrimary && selected.mediaType === "Video" ? (
                <span className="absolute left-3 top-3 z-10 rounded-full bg-accent px-2.5 py-1 text-xs font-semibold text-background">Primary Video</span>
              ) : null}
              <MediaPreviewPlayer
                fileName={selected?.fileName}
                mediaId={selected?.id ?? null}
                mediaType={(selected?.mediaType as "Video" | "Thumbnail" | undefined) ?? null}
                posterMediaId={selected?.mediaType === "Video" ? primaryThumb?.id : null}
              />
            </div>

            <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
              {media.map((item) => (
                <button
                  key={item.id}
                  className={`rounded-xl border p-3 text-left ${selected?.id === item.id ? "border-accent bg-accent/10" : "border-line bg-background/30"}`}
                  type="button"
                  onClick={() => setSelectedMediaId(item.id)}
                >
                  <p className="truncate text-sm font-medium">{item.fileName}</p>
                  <p className="mt-1 text-xs text-muted">
                    {item.mediaType} · {item.mediaType === "Video" ? formatDuration(item.durationSeconds) : "Image"} · {formatBytes(item.fileSizeBytes)}
                  </p>
                  <div className="mt-2 flex flex-wrap gap-1">
                    {item.isPrimary ? <span className="rounded-full bg-accent/20 px-2 py-0.5 text-[11px] text-accent">Primary</span> : null}
                    <span className={`rounded-full px-2 py-0.5 text-[11px] ${statusTone(item.status)}`}>{item.status}</span>
                  </div>
                </button>
              ))}
              {!loading && media.length === 0 ? (
                <div className="rounded-xl border border-dashed border-line px-4 py-8 text-center text-sm text-muted sm:col-span-2 xl:col-span-4">
                  No media uploaded for this exercise yet.
                </div>
              ) : null}
            </div>

            <div className="overflow-x-auto rounded-xl border border-line">
              <table className="min-w-full text-left text-sm">
                <thead className="border-b border-line text-muted">
                  <tr>
                    <th className="px-3 py-3 font-medium">File</th>
                    <th className="px-3 py-3 font-medium">Type</th>
                    <th className="px-3 py-3 font-medium">Size</th>
                    <th className="px-3 py-3 font-medium">Status</th>
                    <th className="px-3 py-3 font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {media.map((item) => (
                    <tr key={item.id} className="border-b border-line/70">
                      <td className="px-3 py-3">
                        <button className="text-left hover:text-accent" type="button" onClick={() => setSelectedMediaId(item.id)}>
                          {item.fileName}
                        </button>
                        {item.mediaType === "Video" ? <p className="text-xs text-muted">{formatDuration(item.durationSeconds)}</p> : null}
                      </td>
                      <td className="px-3 py-3 text-muted">{item.mediaType}</td>
                      <td className="px-3 py-3 text-muted">{formatBytes(item.fileSizeBytes)}</td>
                      <td className="px-3 py-3">
                        <span className={`rounded-full px-2 py-0.5 text-xs ${statusTone(item.status)}`}>
                          {item.isPrimary ? "Primary · " : ""}
                          {item.status}
                        </span>
                      </td>
                      <td className="px-3 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button className="rounded-full border border-line px-3 py-1 text-xs" type="button" onClick={() => setSelectedMediaId(item.id)}>
                            Preview
                          </button>
                          {item.status !== "Published" || !item.isPrimary ? (
                            <button
                              className="rounded-full border border-line px-3 py-1 text-xs disabled:opacity-50"
                              disabled={publishingId === item.id}
                              type="button"
                              onClick={() => onPublish(item.id)}
                            >
                              {publishingId === item.id ? "Publishing…" : item.mediaType === "Video" ? "Publish / Primary" : "Publish"}
                            </button>
                          ) : null}
                          <button
                            className="rounded-full border border-line px-3 py-1 text-xs text-red-200 disabled:opacity-50"
                            disabled={archivingId === item.id}
                            type="button"
                            onClick={() => setConfirmArchiveId(item.id)}
                          >
                            Archive
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        ) : null}

        {tab === "details" ? (
          <div className="grid gap-3 text-sm">
            <p>{exercise.description || "No description provided."}</p>
            <p className="text-muted">Type: {exercise.exerciseType}</p>
            <p className="text-muted">Difficulty: {exercise.difficulty}</p>
            <p className="text-muted">Equipment: {exercise.equipment || "—"}</p>
          </div>
        ) : null}

        {tab === "instructions" ? (
          <div className="whitespace-pre-wrap text-sm text-muted">{exercise.instructions || "No instructions stored for this exercise."}</div>
        ) : null}

        {tab === "mistakes" || tab === "variations" ? (
          <p className="text-sm text-muted">This catalogue field is not stored separately yet. Use instructions and description for coaching notes.</p>
        ) : null}

        {tab === "muscles" ? <p className="text-sm text-muted">Primary muscle group: {exercise.muscleGroup}</p> : null}
      </div>

      {mobilePreview ? (
        <div className="fixed inset-0 z-30 flex items-center justify-center bg-black/70 p-4" role="presentation">
          <div className="w-full max-w-sm rounded-[2rem] border border-line bg-background p-4 shadow-2xl" role="dialog" aria-modal="true">
            <div className="mb-3 flex items-center justify-between">
              <div>
                <p className="text-xs text-accent">GrowFit preview</p>
                <h3 className="font-semibold">{exercise.name}</h3>
              </div>
              <button className="min-h-10 rounded-full border border-line px-3" type="button" onClick={() => setMobilePreview(false)}>
                Close
              </button>
            </div>
            <MediaPreviewPlayer
              fileName={primaryVideo?.fileName}
              mediaId={primaryVideo?.id ?? null}
              mediaType={primaryVideo ? "Video" : null}
              posterMediaId={primaryThumb?.id}
            />
            <p className="mt-3 text-sm text-muted">{exercise.muscleGroup}</p>
          </div>
        </div>
      ) : null}

      {confirmArchiveId ? (
        <ConfirmDialog
          body="Archive removes this asset from published mobile playback. The Google Drive file ID stays until a later cleanup job."
          confirmLabel="Archive media"
          pending={archivingId === confirmArchiveId}
          title="Archive media?"
          onCancel={() => setConfirmArchiveId(null)}
          onConfirm={() => {
            onArchive(confirmArchiveId);
            setConfirmArchiveId(null);
          }}
        />
      ) : null}
    </section>
  );
}
