import { api, apiRoot } from "./api";

export type GrowFitPublicBuild = {
  platform: string;
  versionName: string;
  versionCode: number;
  fileName: string;
  fileSize: number;
  releaseNotes: string | null;
  publishedAt: string;
  downloadPath: string;
};

export type GrowFitRelease = {
  android: GrowFitPublicBuild | null;
  ios: GrowFitPublicBuild | null;
  iosInstallUrl: string | null;
};

export type GrowFitBuild = {
  id: string;
  platform: string;
  versionName: string;
  versionCode: number;
  fileName: string;
  fileSize: number;
  releaseNotes: string | null;
  isPublished: boolean;
  createdAt: string;
};

export type GrowFitAdminRelease = {
  builds: GrowFitBuild[];
  iosInstallUrl: string | null;
};

export function growFitDownloadUrl(path: string): string {
  return `${apiRoot()}${path}`;
}

export async function getPublicGrowFitRelease(): Promise<GrowFitRelease> {
  const response = await fetch(`${apiRoot()}/growfit/releases`, { headers: { Accept: "application/json" } });
  if (!response.ok) {
    throw new Error("The GrowFit download details could not be loaded.");
  }
  return (await response.json()) as GrowFitRelease;
}

export function listGrowFitBuilds(): Promise<GrowFitAdminRelease> {
  return api<GrowFitAdminRelease>("/platform/growfit/builds");
}

export function saveGrowFitIosInstallUrl(iosInstallUrl: string): Promise<GrowFitAdminRelease> {
  return api<GrowFitAdminRelease>("/platform/growfit/settings", {
    method: "PUT",
    body: JSON.stringify({ iosInstallUrl: iosInstallUrl.trim() || null }),
  });
}

export function publishGrowFitBuild(id: string, publish: boolean): Promise<GrowFitBuild> {
  return api<GrowFitBuild>(`/platform/growfit/builds/${id}/${publish ? "publish" : "unpublish"}`, { method: "POST" });
}

export async function uploadGrowFitBuild(
  input: {
    platform: "Android" | "Ios";
    versionName: string;
    versionCode: number;
    releaseNotes: string;
    file: File;
  },
  onProgress?: (received: number, total: number) => void,
): Promise<GrowFitBuild> {
  const started = await api<{ uploadId: string; chunkSize: number; chunkCount: number }>("/platform/growfit/uploads", {
    method: "POST",
    body: JSON.stringify({
      platform: input.platform,
      versionName: input.versionName,
      versionCode: input.versionCode,
      fileName: input.file.name,
      fileSize: input.file.size,
      releaseNotes: input.releaseNotes,
    }),
  });

  for (let index = 0; index < started.chunkCount; index += 1) {
    const start = index * started.chunkSize;
    const chunk = input.file.slice(start, Math.min(start + started.chunkSize, input.file.size));
    await api(`/platform/growfit/uploads/${started.uploadId}/chunks/${index}`, {
      method: "PUT",
      headers: { "Content-Type": "application/octet-stream" },
      body: chunk,
    });
    onProgress?.(index + 1, started.chunkCount);
  }

  return api<GrowFitBuild>(`/platform/growfit/uploads/${started.uploadId}/complete`, { method: "POST" });
}

export function formatBuildSize(bytes: number): string {
  if (bytes < 1024 * 1024) {
    return `${Math.max(1, Math.round(bytes / 1024))} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}
