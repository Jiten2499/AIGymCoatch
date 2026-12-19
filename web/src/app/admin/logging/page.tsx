"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { api, ApiError } from "../../../lib/api";

type Settings = { level: string; levels: string[]; updatedAt: string | null };

const labels: Record<string, string> = {
  Verbose: "All",
  Debug: "Debug",
  Information: "Information",
  Warning: "Warning",
  Error: "Error",
  Fatal: "Fatal",
};

export default function LoggingSettingsPage() {
  const client = useQueryClient();
  const settings = useQuery({ queryKey: ["log-settings"], queryFn: () => api<Settings>("/platform/settings/logging") });
  const [draft, setDraft] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const level = draft ?? settings.data?.level ?? "Information";
  const save = useMutation({
    mutationFn: () => api<Settings>("/platform/settings/logging", { method: "PUT", body: JSON.stringify({ level }) }),
    onSuccess: (saved) => {
      setDraft(saved.level);
      setNotice(`Log level saved as ${labels[saved.level] ?? saved.level}. New log lines use this level immediately.`);
      void client.invalidateQueries({ queryKey: ["log-settings"] });
    },
    onError: (caught) => setNotice(caught instanceof ApiError ? caught.message : "The log level could not be saved."),
  });

  return (
    <section>
      <p className="text-sm text-muted">System Settings &gt; Logging</p>
      <h1 className="mt-2 text-3xl font-semibold">Logging</h1>
      <p className="mt-2 max-w-3xl text-sm text-muted">Choose the lowest level that should be written to the API log files. All includes debug and every higher level. Error writes only errors and fatal events.</p>
      <PageState error={settings.error instanceof ApiError ? settings.error.message : null} loading={settings.isLoading} onRetry={() => void settings.refetch()}>
        <form className="mt-6 max-w-xl rounded-2xl border border-line bg-surface p-4" onSubmit={(event) => { event.preventDefault(); save.mutate(); }}>
          <fieldset className="grid gap-2">
            <legend className="font-semibold">Log level</legend>
            {(settings.data?.levels ?? ["Verbose", "Debug", "Information", "Warning", "Error", "Fatal"]).map((choice) => (
              <label key={choice} className="flex items-center gap-2 text-sm">
                <input type="radio" name="log-level" checked={level === choice} onChange={() => setDraft(choice)} />
                {labels[choice] ?? choice}
              </label>
            ))}
          </fieldset>
          {settings.data?.updatedAt ? <p className="mt-3 text-sm text-muted">Last saved {new Date(settings.data.updatedAt).toLocaleString()}</p> : null}
          {notice ? <p className="mt-3" role="status">{notice}</p> : null}
          <button className="mt-4 min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={save.isPending} type="submit">Save</button>
        </form>
      </PageState>
    </section>
  );
}
