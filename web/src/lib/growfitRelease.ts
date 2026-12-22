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

export function uploadGrowFitBuild(input: {
  platform: "Android" | "Ios";
  versionName: string;
  versionCode: number;
  releaseNotes: string;
  file: File;
}): Promise<GrowFitBuild> {
  const body = new FormData();
  body.set("platform", input.platform);
  body.set("versionName", input.versionName);
  body.set("versionCode", String(input.versionCode));
  body.set("releaseNotes", input.releaseNotes);
  body.set("file", input.file);
  return api<GrowFitBuild>("/platform/growfit/builds", { method: "POST", body });
}

export function formatBuildSize(bytes: number): string {
  if (bytes < 1024 * 1024) {
    return `${Math.max(1, Math.round(bytes / 1024))} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}
