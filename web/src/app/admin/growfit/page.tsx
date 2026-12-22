"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { ApiError } from "../../../lib/api";
import {
  formatBuildSize,
  listGrowFitBuilds,
  publishGrowFitBuild,
  saveGrowFitIosInstallUrl,
  uploadGrowFitBuild,
} from "../../../lib/growfitRelease";

export default function GrowFitBuildsPage() {
  const client = useQueryClient();
  const release = useQuery({ queryKey: ["growfit-builds"], queryFn: listGrowFitBuilds });
  const [platform, setPlatform] = useState<"Android" | "Ios">("Android");
  const [versionName, setVersionName] = useState("1.0.0");
  const [versionCode, setVersionCode] = useState("23");
  const [releaseNotes, setReleaseNotes] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const [iosInstallUrl, setIosInstallUrl] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [progress, setProgress] = useState<string | null>(null);
  const iosUrl = iosInstallUrl ?? release.data?.iosInstallUrl ?? "";

  const upload = useMutation({
    mutationFn: () => {
      if (!file) {
        throw new ApiError("Choose an app package to upload.", 400);
      }
      if (file.size > 150 * 1024 * 1024) {
        throw new ApiError("Choose an app package that is 150 MB or smaller.", 400);
      }
      setProgress("Starting upload.");
      return uploadGrowFitBuild(
        {
          platform,
          versionName: versionName.trim(),
          versionCode: Number(versionCode),
          releaseNotes: releaseNotes.trim(),
          file,
        },
        (received, total) => setProgress(`Uploaded ${received} of ${total} pieces.`),
      );
    },
    onSuccess: (saved) => {
      setProgress(null);
      setNotice(`${saved.platform} ${saved.versionName} is published on the GrowFit download page.`);
      setFile(null);
      void client.invalidateQueries({ queryKey: ["growfit-builds"] });
    },
    onError: (caught) => {
      setProgress(null);
      setNotice(caught instanceof ApiError ? caught.message : "The build could not be uploaded.");
    },
  });

  const saveUrl = useMutation({
    mutationFn: () => saveGrowFitIosInstallUrl(iosUrl),
    onSuccess: (saved) => {
      setIosInstallUrl(saved.iosInstallUrl ?? "");
      setNotice("iOS install link saved.");
      void client.invalidateQueries({ queryKey: ["growfit-builds"] });
    },
    onError: (caught) => setNotice(caught instanceof ApiError ? caught.message : "The iOS install link could not be saved."),
  });

  const publish = useMutation({
    mutationFn: ({ id, next }: { id: string; next: boolean }) => publishGrowFitBuild(id, next),
    onSuccess: () => void client.invalidateQueries({ queryKey: ["growfit-builds"] }),
    onError: (caught) => setNotice(caught instanceof ApiError ? caught.message : "The build status could not be changed."),
  });

  return (
    <section>
      <p className="text-sm text-muted">System Settings &gt; GrowFit builds</p>
      <h1 className="mt-2 text-3xl font-semibold">GrowFit builds</h1>
      <p className="mt-2 max-w-3xl text-sm text-muted">
        Upload the Android APK and optional iOS IPA that appear on growventur.com/growfit. The package is stored on the connected Google Drive. The database keeps the Drive file location. A new upload becomes the live download for that platform.
      </p>
      <PageState error={release.error instanceof ApiError ? release.error.message : null} loading={release.isLoading} onRetry={() => void release.refetch()}>
        <form
          className="mt-6 grid max-w-xl gap-3 rounded-2xl border border-line bg-surface p-4"
          onSubmit={(event) => {
            event.preventDefault();
            upload.mutate();
          }}
        >
          <label className="grid gap-1 text-sm">
            Platform
            <select className="min-h-11 rounded-xl border border-line bg-background px-3" value={platform} onChange={(event) => setPlatform(event.target.value as "Android" | "Ios")}>
              <option value="Android">Android APK</option>
              <option value="Ios">iOS IPA</option>
            </select>
          </label>
          <label className="grid gap-1 text-sm">
            Version name
            <input className="min-h-11 rounded-xl border border-line bg-background px-3" value={versionName} onChange={(event) => setVersionName(event.target.value)} />
          </label>
          <label className="grid gap-1 text-sm">
            Version code
            <input className="min-h-11 rounded-xl border border-line bg-background px-3" inputMode="numeric" value={versionCode} onChange={(event) => setVersionCode(event.target.value)} />
          </label>
          <label className="grid gap-1 text-sm">
            Release notes
            <textarea className="min-h-24 rounded-xl border border-line bg-background px-3 py-2" value={releaseNotes} onChange={(event) => setReleaseNotes(event.target.value)} />
          </label>
          <label className="grid gap-1 text-sm">
            App package
            <input accept={platform === "Android" ? ".apk" : ".ipa"} type="file" onChange={(event) => setFile(event.target.files?.[0] ?? null)} />
          </label>
          <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={upload.isPending} type="submit">
            Upload and publish
          </button>
        </form>
        <form
          className="mt-6 grid max-w-xl gap-3 rounded-2xl border border-line bg-surface p-4"
          onSubmit={(event) => {
            event.preventDefault();
            saveUrl.mutate();
          }}
        >
          <label className="grid gap-1 text-sm">
            iOS TestFlight or install link
            <input className="min-h-11 rounded-xl border border-line bg-background px-3" placeholder="https://testflight.apple.com/join/..." value={iosUrl} onChange={(event) => setIosInstallUrl(event.target.value)} />
          </label>
          <button className="min-h-11 rounded-full border border-line px-4 font-semibold disabled:opacity-60" disabled={saveUrl.isPending} type="submit">
            Save iOS link
          </button>
        </form>
        {progress ? <p className="mt-4" role="status">{progress}</p> : null}
        {notice ? <p className="mt-4" role="status">{notice}</p> : null}
        <div className="mt-8 overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead>
              <tr className="border-b border-line">
                <th className="py-2">Platform</th>
                <th>Version</th>
                <th>File</th>
                <th>Status</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {(release.data?.builds ?? []).map((build) => (
                <tr className="border-b border-line" key={build.id}>
                  <td className="py-3">{build.platform}</td>
                  <td>
                    {build.versionName} ({build.versionCode})
                  </td>
                  <td>
                    {build.fileName} · {formatBuildSize(build.fileSize)}
                  </td>
                  <td>{build.isPublished ? "Published" : "Hidden"}</td>
                  <td>
                    <button className="text-accent" onClick={() => publish.mutate({ id: build.id, next: !build.isPublished })} type="button">
                      {build.isPublished ? "Unpublish" : "Publish"}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </PageState>
    </section>
  );
}
