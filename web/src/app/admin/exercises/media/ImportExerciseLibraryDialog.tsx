"use client";

import { useState } from "react";
import { FormDialog } from "../../../../components/FormDialog";
import { ApiError } from "../../../../lib/api";
import { importExerciseLibrary, type ExerciseLibraryImportReport } from "../../../../lib/exerciseMedia";

type Source = "packaged" | "upload";

function Summary({ report }: { report: ExerciseLibraryImportReport }) {
  const cards = [
    { label: report.dryRun ? "Would insert" : "Inserted", value: report.insertedCount },
    { label: "Skipped (exists)", value: report.skippedCount },
    { label: "Ambiguous", value: report.ambiguousCount },
    { label: "Invalid", value: report.invalidCount },
    { label: "Failed", value: report.failedCount },
  ];
  return (
    <div className="grid gap-3">
      <p className="text-sm text-muted">
        {report.source} · {report.total} records · {report.dryRun ? "Dry run, nothing was saved." : "Import complete."}
      </p>
      <div className="grid grid-cols-5 gap-2 text-center">
        {cards.map((card) => (
          <div className="rounded-xl border border-line px-2 py-3" key={card.label}>
            <p className="text-xl font-semibold">{card.value}</p>
            <p className="text-[11px] text-muted">{card.label}</p>
          </div>
        ))}
      </div>
    </div>
  );
}

function Section({ title, count, children }: { title: string; count: number; children: React.ReactNode }) {
  if (count === 0) return null;
  return (
    <details className="rounded-xl border border-line px-3 py-2">
      <summary className="cursor-pointer text-sm font-medium">
        {title} ({count})
      </summary>
      <ul className="mt-2 grid max-h-48 gap-1 overflow-y-auto text-xs text-muted">{children}</ul>
    </details>
  );
}

function Details({ report }: { report: ExerciseLibraryImportReport }) {
  return (
    <div className="grid gap-2">
      <Section count={report.insertedCount} title={report.dryRun ? "New exercises to add" : "Added exercises"}>
        {report.inserted.map((item) => (
          <li key={item.slug}>
            {item.name} · {item.muscleGroup} · {item.exerciseType}
          </li>
        ))}
      </Section>
      <Section count={report.skippedCount} title="Skipped, already in the catalogue">
        {report.skipped.map((item) => (
          <li key={item.slug}>
            {item.name} matches {item.matched.name} ({item.matched.scope}, by {item.matchedBy.toLowerCase()})
          </li>
        ))}
      </Section>
      <Section count={report.ambiguousCount} title="Ambiguous, needs manual review">
        {report.ambiguous.map((item) => (
          <li key={item.slug}>
            {item.name}: {item.candidates.map((candidate) => candidate.name).join("; ")}
          </li>
        ))}
      </Section>
      <Section count={report.invalidCount} title="Invalid records">
        {report.invalid.map((item, index) => (
          <li key={`${item.name}-${index}`}>
            {item.name}: {item.reason}
          </li>
        ))}
      </Section>
      <Section count={report.failedCount} title="Failed">
        {report.failed.map((item, index) => (
          <li key={`${item.name}-${index}`}>
            {item.name}: {item.reason}
          </li>
        ))}
      </Section>
    </div>
  );
}

export function ImportExerciseLibraryDialog({ onClose, onImported }: { onClose: () => void; onImported: (report: ExerciseLibraryImportReport) => void }) {
  const [source, setSource] = useState<Source>("packaged");
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<ExerciseLibraryImportReport | null>(null);
  const [result, setResult] = useState<ExerciseLibraryImportReport | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const selectedFile = source === "upload" ? file : null;
  const ready = source === "packaged" || file !== null;

  function changeSource(next: Source) {
    setSource(next);
    setPreview(null);
    setError(null);
  }

  async function run(dryRun: boolean) {
    setPending(true);
    setError(null);
    try {
      const report = await importExerciseLibrary(selectedFile, dryRun);
      if (dryRun) {
        setPreview(report);
      } else {
        setResult(report);
        setPreview(null);
        onImported(report);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "The import could not be completed.");
    } finally {
      setPending(false);
    }
  }

  const shown = result ?? preview;
  const canConfirm = preview !== null && preview.insertedCount > 0 && result === null && !pending;

  return (
    <FormDialog onCancel={onClose} title="Import Exercise Library" wide>
      <div className="grid gap-4">
        <p className="text-sm text-muted">
          Adds only exercises that are missing from the catalogue. Existing exercises, media, and publication status are never changed. Imported exercises have no media until you upload and publish it.
        </p>

        {result === null ? (
          <fieldset className="grid gap-2 text-sm">
            <label className="flex items-center gap-2">
              <input checked={source === "packaged"} name="source" type="radio" onChange={() => changeSource("packaged")} />
              GrowFit Common Exercise Starter Library (packaged with the server)
            </label>
            <label className="flex items-center gap-2">
              <input checked={source === "upload"} name="source" type="radio" onChange={() => changeSource("upload")} />
              Upload a JSON file
            </label>
            {source === "upload" ? (
              <input
                accept="application/json,.json"
                aria-label="Exercise library JSON file"
                className="field"
                type="file"
                onChange={(event) => {
                  setFile(event.target.files?.[0] ?? null);
                  setPreview(null);
                }}
              />
            ) : null}
          </fieldset>
        ) : null}

        {error ? (
          <p className="text-sm text-red-300" role="alert">
            {error}
          </p>
        ) : null}

        {shown ? <Summary report={shown} /> : null}
        {shown ? <Details report={shown} /> : null}

        <div className="mt-2 flex flex-wrap justify-end gap-3">
          <button className="min-h-11 rounded-full px-4" type="button" onClick={onClose}>
            {result ? "Close" : "Cancel"}
          </button>
          {result === null ? (
            <>
              <button className="min-h-11 rounded-full border border-line px-4 disabled:opacity-60" disabled={!ready || pending} type="button" onClick={() => void run(true)}>
                {pending && preview === null ? "Checking..." : "Preview (dry run)"}
              </button>
              <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={!canConfirm} type="button" onClick={() => void run(false)}>
                {pending && preview !== null ? "Importing..." : `Confirm import${preview ? ` (${preview.insertedCount})` : ""}`}
              </button>
            </>
          ) : null}
        </div>
      </div>
    </FormDialog>
  );
}
