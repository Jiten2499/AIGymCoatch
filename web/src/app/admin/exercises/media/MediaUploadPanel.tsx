"use client";

import { useMemo, useRef, useState } from "react";
import { ApiError } from "../../../../lib/api";
import {
  exerciseMediaLimits,
  formatBytes,
  readVideoDurationSeconds,
  uploadExerciseMedia,
  validateMediaFile,
  type ExerciseDetail,
  type ExerciseMediaItem,
} from "../../../../lib/exerciseMedia";

export function MediaUploadPanel({
  exercise,
  onUploaded,
}: {
  exercise: ExerciseDetail | null;
  onUploaded: (item: ExerciseMediaItem, message: string) => void;
}) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [mediaType, setMediaType] = useState<"Video" | "Thumbnail">("Video");
  const [file, setFile] = useState<File | null>(null);
  const [durationSeconds, setDurationSeconds] = useState<number | null>(null);
  const [progress, setProgress] = useState(0);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [dragOver, setDragOver] = useState(false);
  const abortRef = useRef<AbortController | null>(null);

  const accept = mediaType === "Video" ? "video/mp4,.mp4" : "image/jpeg,image/png,image/webp,.jpg,.jpeg,.png,.webp";
  const maxLabel = mediaType === "Video" ? formatBytes(exerciseMediaLimits.maxVideoBytes) : formatBytes(exerciseMediaLimits.maxThumbnailBytes);

  const summary = useMemo(() => {
    if (!file || !exercise) return null;
    return {
      exercise: exercise.name,
      fileName: file.name,
      size: formatBytes(file.size),
      mediaType,
      duration: durationSeconds,
    };
  }, [durationSeconds, exercise, file, mediaType]);

  async function chooseFile(next: File | null) {
    setError(null);
    setFile(null);
    setDurationSeconds(null);
    setProgress(0);
    if (!next) return;
    const invalid = validateMediaFile(next, mediaType);
    if (invalid) {
      setError(invalid);
      return;
    }
    setFile(next);
    if (mediaType === "Video") {
      setDurationSeconds(await readVideoDurationSeconds(next));
    }
  }

  async function upload() {
    if (!exercise || !file) return;
    const invalid = validateMediaFile(file, mediaType);
    if (invalid) {
      setError(invalid);
      return;
    }
    setUploading(true);
    setError(null);
    setProgress(0);
    const controller = new AbortController();
    abortRef.current = controller;
    try {
      const item = await uploadExerciseMedia(exercise.id, file, mediaType, durationSeconds, setProgress, controller.signal);
      onUploaded(item, mediaType === "Video" ? "Video uploaded successfully. Saved to Google Drive — Private." : "Thumbnail uploaded successfully. Saved to Google Drive — Private.");
      setFile(null);
      setDurationSeconds(null);
      setProgress(0);
      if (inputRef.current) inputRef.current.value = "";
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Upload failed.");
    } finally {
      abortRef.current = null;
      setUploading(false);
    }
  }

  return (
    <aside className="rounded-2xl border border-line bg-surface p-5">
      <h2 className="text-lg font-semibold">Upload New Media</h2>
      <p className="mt-1 text-sm text-muted">Files go to the ASP.NET API, then private Google Drive.</p>

      {!exercise ? (
        <p className="mt-6 rounded-xl border border-dashed border-line px-4 py-8 text-center text-sm text-muted">Select an exercise to upload media.</p>
      ) : (
        <div className="mt-5 grid gap-4">
          <label className="grid gap-2 text-sm">
            Media type
            <select
              className="field"
              disabled={uploading}
              value={mediaType}
              onChange={(event) => {
                setMediaType(event.target.value as "Video" | "Thumbnail");
                setFile(null);
                setDurationSeconds(null);
                setError(null);
                if (inputRef.current) inputRef.current.value = "";
              }}
            >
              <option value="Video">Demonstration video (MP4)</option>
              <option value="Thumbnail">Thumbnail image</option>
            </select>
          </label>

          <div
            className={`rounded-2xl border border-dashed px-4 py-8 text-center transition ${dragOver ? "border-accent bg-accent/10" : "border-line bg-background/30"}`}
            onDragEnter={(event) => {
              event.preventDefault();
              setDragOver(true);
            }}
            onDragLeave={(event) => {
              event.preventDefault();
              setDragOver(false);
            }}
            onDragOver={(event) => event.preventDefault()}
            onDrop={(event) => {
              event.preventDefault();
              setDragOver(false);
              void chooseFile(event.dataTransfer.files?.[0] ?? null);
            }}
          >
            <p className="text-sm text-foreground">Drag & drop video or image here</p>
            <p className="mt-1 text-xs text-muted">or click to browse</p>
            <p className="mt-3 text-xs text-muted">
              {mediaType === "Video" ? `MP4 ≤ ${maxLabel}` : `WebP, JPG, PNG ≤ ${maxLabel}`}
            </p>
            <button className="mt-4 min-h-11 rounded-full bg-accent px-5 font-semibold text-background" disabled={uploading} onClick={() => inputRef.current?.click()} type="button">
              Choose File
            </button>
            <input
              ref={inputRef}
              accept={accept}
              className="sr-only"
              type="file"
              onChange={(event) => void chooseFile(event.target.files?.[0] ?? null)}
            />
          </div>

          {summary ? (
            <div className="rounded-xl border border-line bg-background/40 p-4 text-sm">
              <p className="font-medium">Upload confirmation</p>
              <dl className="mt-3 grid gap-2 text-muted">
                <div className="flex justify-between gap-3">
                  <dt>Exercise</dt>
                  <dd className="text-foreground">{summary.exercise}</dd>
                </div>
                <div className="flex justify-between gap-3">
                  <dt>File</dt>
                  <dd className="truncate text-foreground">{summary.fileName}</dd>
                </div>
                <div className="flex justify-between gap-3">
                  <dt>Type</dt>
                  <dd className="text-foreground">{summary.mediaType}</dd>
                </div>
                <div className="flex justify-between gap-3">
                  <dt>Size</dt>
                  <dd className="text-foreground">{summary.size}</dd>
                </div>
                {summary.mediaType === "Video" ? (
                  <div className="flex justify-between gap-3">
                    <dt>Duration</dt>
                    <dd className="text-foreground">{summary.duration != null ? `${summary.duration}s` : "—"}</dd>
                  </div>
                ) : null}
              </dl>
            </div>
          ) : null}

          {uploading ? (
            <div className="grid gap-2">
              <div className="h-2 overflow-hidden rounded-full bg-line">
                <div className="h-full bg-accent transition-all" style={{ width: `${Math.round(progress * 100)}%` }} />
              </div>
              <div className="flex items-center justify-between text-xs text-muted">
                <span>Uploading… {Math.round(progress * 100)}%</span>
                <button className="underline" type="button" onClick={() => abortRef.current?.abort()}>
                  Cancel
                </button>
              </div>
            </div>
          ) : null}

          {error ? (
            <p className="text-sm text-red-300" role="alert">
              {error}
            </p>
          ) : null}

          <button
            className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-50"
            disabled={!file || uploading}
            type="button"
            onClick={() => void upload()}
          >
            Upload to Google Drive
          </button>
          <p className="text-xs text-muted">Save to Google Drive (Private). Unpublished media stays hidden from the mobile app.</p>
        </div>
      )}
    </aside>
  );
}
