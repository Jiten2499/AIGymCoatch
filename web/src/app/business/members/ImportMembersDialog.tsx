"use client";

import { useMutation } from "@tanstack/react-query";
import { useState } from "react";
import { FormDialog } from "../../../components/FormDialog";
import { api, apiBlob, ApiError } from "../../../lib/api";

type ImportRowResult = {
  rowNumber: number;
  succeeded: boolean;
  email?: string | null;
  memberCode?: string | null;
  memberId?: string | null;
  errorCode?: string | null;
  errorMessage?: string | null;
};

type ImportReport = {
  totalRows: number;
  succeeded: number;
  failed: number;
  invitationsQueued: number;
  rows: ImportRowResult[];
};

export function ImportMembersDialog({ onCancel, onImported }: { onCancel: () => void; onImported: () => void }) {
  const [file, setFile] = useState<File | null>(null);
  const [report, setReport] = useState<ImportReport | null>(null);
  const [downloadError, setDownloadError] = useState<string | null>(null);

  const downloadTemplate = useMutation({
    mutationFn: async () => {
      const blob = await apiBlob("/members/import/template");
      if (!blob) {
        throw new ApiError("The template could not be downloaded.", 404);
      }
      return blob;
    },
    onSuccess: (blob) => {
      setDownloadError(null);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      anchor.download = "member-import-template.xlsx";
      anchor.click();
      URL.revokeObjectURL(url);
    },
    onError: (error) => {
      setDownloadError(error instanceof ApiError ? error.message : "The template could not be downloaded.");
    },
  });

  const importFile = useMutation({
    mutationFn: async () => {
      if (!file) {
        throw new ApiError("Choose an Excel file to import.", 400);
      }
      const body = new FormData();
      body.append("file", file);
      return api<ImportReport>("/members/import", { method: "POST", body });
    },
    onSuccess: (result) => {
      setReport(result);
      if (result.succeeded > 0) {
        onImported();
      }
    },
  });

  return (
    <FormDialog onCancel={onCancel} title="Import members from Excel" wide>
      <p className="text-muted">
        Download the template, fill one member per row, then upload the .xlsx file. Every imported row needs FirstName, LastName, Phone, and Email.
        GrowFit creates basic app access and queues a password-setting invitation for each email.
      </p>
      <div className="mt-4 flex flex-wrap gap-2">
        <button className="min-h-11 rounded-full border border-line px-4" disabled={downloadTemplate.isPending} onClick={() => downloadTemplate.mutate()} type="button">
          {downloadTemplate.isPending ? "Preparing..." : "Download template"}
        </button>
      </div>
      {downloadError ? <p className="mt-3" role="alert">{downloadError}</p> : null}
      <label className="mt-4 grid gap-2">
        Excel file
        <input
          accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
          aria-label="Excel file"
          className="field"
          onChange={(event) => {
            setReport(null);
            setFile(event.target.files?.[0] ?? null);
          }}
          type="file"
        />
      </label>
      {importFile.error instanceof ApiError ? <p className="mt-3" role="alert">{importFile.error.message}</p> : null}
      {report ? (
        <div className="mt-4 rounded-2xl border border-line p-4">
          <p role="status">
            Imported {report.succeeded} of {report.totalRows}. Failed {report.failed}. Invitations queued {report.invitationsQueued}.
          </p>
          {report.rows.some((row) => !row.succeeded) ? (
            <ul className="mt-3 max-h-48 list-disc overflow-y-auto pl-5 text-sm text-muted">
              {report.rows.filter((row) => !row.succeeded).map((row) => (
                <li key={row.rowNumber}>
                  Row {row.rowNumber}{row.email ? ` (${row.email})` : ""}: {row.errorMessage || row.errorCode || "Import failed"}
                </li>
              ))}
            </ul>
          ) : null}
        </div>
      ) : null}
      <div className="mt-6 flex justify-end gap-3">
        <button className="min-h-11 rounded-full px-4" onClick={onCancel} type="button">{report ? "Close" : "Cancel"}</button>
        {!report || report.failed > 0 ? (
          <button
            className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60"
            disabled={importFile.isPending || !file}
            onClick={() => importFile.mutate()}
            type="button"
          >
            {importFile.isPending ? "Importing..." : "Import members"}
          </button>
        ) : null}
      </div>
    </FormDialog>
  );
}
