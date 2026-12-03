import { api, ApiError, apiRoot } from "./api";
import { getSession } from "./session";
import type { Page } from "./types";

/** Keep aligned with backend ExerciseMediaLimits. */
export const exerciseMediaLimits = {
  maxVideoBytes: 100 * 1024 * 1024,
  maxThumbnailBytes: 5 * 1024 * 1024,
  videoTypes: ["video/mp4"] as const,
  imageTypes: ["image/jpeg", "image/png", "image/webp"] as const,
};

export const muscleGroups = [
  "Chest",
  "Back",
  "Shoulders",
  "Biceps",
  "Triceps",
  "Arms",
  "Legs",
  "Glutes",
  "Core",
  "FullBody",
  "Cardio",
  "Mobility",
] as const;

export const exerciseTypes = ["Strength", "Cardio", "HIIT", "Plyometrics", "Mobility", "Stretching"] as const;
export const difficulties = ["Beginner", "Intermediate", "Advanced"] as const;

export type ExerciseDetail = {
  id: string;
  name: string;
  description: string | null;
  instructions: string | null;
  muscleGroup: string;
  equipment: string | null;
  exerciseType: string;
  difficulty: string;
  isSystem: boolean;
  media?: ExerciseMediaSummary | null;
};

export type ExerciseMediaSummary = {
  id: string;
  videoAvailable: boolean;
  streamUrl: string | null;
  thumbnailUrl: string | null;
  durationSeconds: number | null;
  contentType: string | null;
};

export type ExerciseMediaItem = {
  id: string;
  exerciseId: string;
  mediaType: string;
  storageProvider: string;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  durationSeconds: number | null;
  isPrimary: boolean;
  displayOrder: number;
  status: string;
  createdAt: string;
  updatedAt: string;
};

export type CreateExerciseInput = {
  name: string;
  description?: string | null;
  instructions?: string | null;
  muscleGroup: string;
  equipment?: string | null;
  exerciseType: string;
  difficulty: string;
};

export type ExerciseMatchRef = { id: string | null; name: string; scope: "System" | "Custom" | "ThisImport" };

export type ExerciseLibraryImportReport = {
  dryRun: boolean;
  source: string;
  total: number;
  inserted: { id: string | null; name: string; slug: string; muscleGroup: string; exerciseType: string }[];
  skipped: { name: string; slug: string; matched: ExerciseMatchRef; matchedBy: string }[];
  ambiguous: { name: string; slug: string; reason: string; candidates: ExerciseMatchRef[] }[];
  invalid: { name: string; reason: string }[];
  failed: { name: string; reason: string }[];
  insertedCount: number;
  skippedCount: number;
  ambiguousCount: number;
  invalidCount: number;
  failedCount: number;
};

/** SuperAdmin only. Pass no file to use the seed packaged with the API. */
export function importExerciseLibrary(file: File | null, dryRun: boolean) {
  const body = new FormData();
  if (file) {
    body.append("file", file);
  }
  return api<ExerciseLibraryImportReport>(`/exercises/library/import?dryRun=${dryRun}`, { method: "POST", body });
}

export function listExercises(search: string, page: number, pageSize = 20) {
  const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
  if (search.trim()) {
    params.set("search", search.trim());
  }
  return api<Page<ExerciseDetail>>(`/exercises?${params}`);
}

export function getExercise(id: string) {
  return api<ExerciseDetail>(`/exercises/${id}`);
}

export function createExercise(input: CreateExerciseInput) {
  return api<ExerciseDetail>("/exercises", { method: "POST", body: JSON.stringify(input) });
}

export function updateExercise(id: string, input: CreateExerciseInput) {
  return api<ExerciseDetail>(`/exercises/${id}`, { method: "PUT", body: JSON.stringify(input) });
}

export function listExerciseMedia(exerciseId: string) {
  return api<ExerciseMediaItem[]>(`/exercises/${exerciseId}/media`);
}

export function publishExerciseMedia(mediaId: string) {
  return api<ExerciseMediaItem>(`/exercise-media/${mediaId}/publish`, { method: "PUT" });
}

export function archiveExerciseMedia(mediaId: string) {
  return api<void>(`/exercise-media/${mediaId}`, { method: "DELETE" });
}

export function updateExerciseMedia(mediaId: string, durationSeconds: number | null, displayOrder: number) {
  return api<ExerciseMediaItem>(`/exercise-media/${mediaId}`, {
    method: "PUT",
    body: JSON.stringify({ durationSeconds, displayOrder }),
  });
}

export function mediaStreamPath(mediaId: string) {
  return `/exercise-media/${mediaId}/stream`;
}

export function mediaContentPath(mediaId: string) {
  return `/exercise-media/${mediaId}/content`;
}

export function formatBytes(size: number) {
  if (size < 1024) return `${size} B`;
  if (size < 1024 * 1024) return `${(size / 1024).toFixed(1)} KB`;
  return `${(size / (1024 * 1024)).toFixed(1)} MB`;
}

export function formatDuration(seconds: number | null | undefined) {
  if (seconds == null || seconds < 0) return "—";
  const mins = Math.floor(seconds / 60);
  const secs = seconds % 60;
  return `${mins}:${String(secs).padStart(2, "0")}`;
}

export function statusTone(status: string) {
  switch (status) {
    case "Published":
      return "bg-accent/15 text-accent";
    case "Pending":
    case "Approved":
      return "bg-amber-400/15 text-amber-200";
    case "Archived":
      return "bg-white/10 text-muted";
    default:
      return "bg-white/10 text-muted";
  }
}

export function validateMediaFile(file: File, mediaType: "Video" | "Thumbnail") {
  if (mediaType === "Video") {
    if (!exerciseMediaLimits.videoTypes.includes(file.type as (typeof exerciseMediaLimits.videoTypes)[number]) && !file.name.toLowerCase().endsWith(".mp4")) {
      return "Only MP4 videos are supported.";
    }
    if (file.size > exerciseMediaLimits.maxVideoBytes) {
      return `Video must be ${formatBytes(exerciseMediaLimits.maxVideoBytes)} or smaller.`;
    }
    return null;
  }

  const okType = exerciseMediaLimits.imageTypes.includes(file.type as (typeof exerciseMediaLimits.imageTypes)[number]);
  const okExt = /\.(jpe?g|png|webp)$/i.test(file.name);
  if (!okType && !okExt) {
    return "Only WebP, JPEG, or PNG images are supported.";
  }
  if (file.size > exerciseMediaLimits.maxThumbnailBytes) {
    return `Image must be ${formatBytes(exerciseMediaLimits.maxThumbnailBytes)} or smaller.`;
  }
  return null;
}

export function readVideoDurationSeconds(file: File): Promise<number | null> {
  return new Promise((resolve) => {
    const url = URL.createObjectURL(file);
    const video = document.createElement("video");
    video.preload = "metadata";
    video.onloadedmetadata = () => {
      const duration = Number.isFinite(video.duration) ? Math.round(video.duration) : null;
      URL.revokeObjectURL(url);
      resolve(duration);
    };
    video.onerror = () => {
      URL.revokeObjectURL(url);
      resolve(null);
    };
    video.src = url;
  });
}

export function uploadExerciseMedia(
  exerciseId: string,
  file: File,
  mediaType: "Video" | "Thumbnail",
  durationSeconds: number | null | undefined,
  onProgress: (ratio: number) => void,
  signal?: AbortSignal,
): Promise<ExerciseMediaItem> {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open("POST", `${apiRoot()}/exercises/${exerciseId}/media`);
    const session = getSession();
    if (session) {
      xhr.setRequestHeader("Authorization", `Bearer ${session.accessToken}`);
    }
    xhr.setRequestHeader("Accept", "application/json");
    xhr.upload.onprogress = (event) => {
      if (event.lengthComputable) {
        onProgress(event.loaded / event.total);
      }
    };
    const abort = () => xhr.abort();
    signal?.addEventListener("abort", abort);
    xhr.onload = () => {
      signal?.removeEventListener("abort", abort);
      let body: (ExerciseMediaItem & { detail?: string; title?: string }) | { detail?: string; title?: string } | null = null;
      try {
        body = xhr.responseText ? (JSON.parse(xhr.responseText) as ExerciseMediaItem & { detail?: string; title?: string }) : null;
      } catch {
        body = null;
      }
      if (xhr.status >= 200 && xhr.status < 300 && body && "id" in body) {
        resolve(body);
        return;
      }
      reject(new ApiError(body?.detail ?? body?.title ?? "Upload failed.", xhr.status));
    };
    xhr.onerror = () => {
      signal?.removeEventListener("abort", abort);
      reject(new ApiError("Upload failed.", 0));
    };
    xhr.onabort = () => {
      signal?.removeEventListener("abort", abort);
      reject(new ApiError("Upload cancelled.", 0));
    };
    const body = new FormData();
    body.append("file", file);
    body.append("mediaType", mediaType);
    if (durationSeconds != null) {
      body.append("durationSeconds", String(durationSeconds));
    }
    xhr.send(body);
  });
}

export async function fetchAuthenticatedObjectUrl(path: string, signal?: AbortSignal): Promise<string> {
  const session = getSession();
  const headers = new Headers({ Accept: "*/*" });
  if (session) {
    headers.set("Authorization", `Bearer ${session.accessToken}`);
  }
  const response = await fetch(`${apiRoot()}${path}`, { headers, signal });
  if (!response.ok) {
    throw new ApiError("Media could not be loaded.", response.status);
  }
  const blob = await response.blob();
  return URL.createObjectURL(blob);
}
