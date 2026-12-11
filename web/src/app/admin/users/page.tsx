"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { UserAvatar } from "../../../components/UserAvatar";
import { DataTable } from "../../../components/DataTable";
import { api, ApiError } from "../../../lib/api";
import type { Page, PlatformUser } from "../../../lib/types";
import { AssignCatalogPlanDialog } from "../AssignPlanDialog";

export default function UsersPage() {
  const client = useQueryClient();
  const users = useQuery({ queryKey: ["platform-users"], queryFn: () => api<Page<PlatformUser>>("/platform/users?page=1&pageSize=100") });
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [assigning, setAssigning] = useState(false);
  const [revoking, setRevoking] = useState(false);
  const rows = users.data?.items ?? [];
  const selectedRows = rows.filter((row) => selected.has(row.id));
  const selectedUser = selectedRows[0] ?? null;
  const canRevoke = selectedRows.length === 1 && Boolean(selectedUser?.plan);

  const revoke = useMutation({
    mutationFn: (userId: string) => api(`/platform/users/${userId}/plan/revoke`, { method: "POST" }),
    onSuccess: async () => {
      setRevoking(false);
      await client.invalidateQueries({ queryKey: ["platform-users"] });
    },
  });

  function toggle(row: PlatformUser) {
    setSelected((current) => {
      const next = new Set(current);
      if (next.has(row.id)) {
        next.delete(row.id);
      } else {
        next.add(row.id);
      }
      return next;
    });
  }

  function toggleVisible(visible: PlatformUser[]) {
    setSelected((current) => {
      const next = new Set(current);
      const ids = visible.map((row) => row.id);
      if (ids.every((id) => next.has(id))) {
        ids.forEach((id) => next.delete(id));
      } else {
        ids.forEach((id) => next.add(id));
      }
      return next;
    });
  }

  return (
    <PageState error={users.error instanceof ApiError ? users.error.message : null} loading={users.isLoading} onRetry={() => void users.refetch()}>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-3xl font-semibold">Users</h1>
          <p className="mt-2 max-w-3xl text-muted">Select one account, then Assign plan or Revoke plan. Assign gives that person a personal plan. Revoke cancels their active personal subscription. A business workspace assigns seats to its own members from Business, then Users. {users.data ? `${users.data.totalCount} total.` : ""}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <button className="min-h-11 rounded-full border border-line px-4" disabled={selectedRows.length !== 1} onClick={() => setAssigning(true)} type="button">Assign plan</button>
          <button className="min-h-11 rounded-full border border-line px-4" disabled={!canRevoke} onClick={() => setRevoking(true)} type="button">Revoke plan</button>
        </div>
      </div>
      {revoke.error instanceof ApiError ? <p className="mt-4" role="alert">{revoke.error.message}</p> : null}
      <div className="mt-6">
        <DataTable
          columns={[
            { header: "Name", cell: (row) => <span className="flex items-center gap-2"><UserAvatar firstName={row.firstName} hasPhoto={row.hasPhoto} lastName={row.lastName} size={32} userId={row.id} />{row.firstName} {row.lastName}</span> },
            { header: "Email", cell: (row) => row.email },
            { header: "Plan", cell: (row) => row.plan || "—" },
            { header: "Status", cell: (row) => row.status },
            { header: "Personal workspace", cell: (row) => row.personalTenantName || row.personalTenantId },
            { header: "Created", value: (row) => row.createdAt, cell: (row) => new Date(row.createdAt).toLocaleDateString() },
          ]}
          empty="No users were returned."
          rowKey={(row) => row.id}
          rows={rows}
          selection={{ isSelected: (row) => selected.has(row.id), label: (row) => `Select ${row.firstName} ${row.lastName}`, onToggle: toggle, onToggleVisible: toggleVisible }}
        />
      </div>
      {assigning && selectedUser ? (
        <AssignCatalogPlanDialog
          audience="personal"
          description={`Choose the personal plan for ${selectedUser.firstName} ${selectedUser.lastName}.`}
          onCancel={() => setAssigning(false)}
          onSaved={async () => {
            setAssigning(false);
            await client.invalidateQueries({ queryKey: ["platform-users"] });
          }}
          path={`/platform/users/${selectedUser.id}/plan`}
          title="Assign plan"
        />
      ) : null}
      {revoking && selectedUser ? (
        <ConfirmDialog
          body={`Revoke the ${selectedUser.plan} plan from ${selectedUser.firstName} ${selectedUser.lastName}? They will lose personal plan features until another plan is assigned.`}
          confirmLabel="Revoke plan"
          onCancel={() => setRevoking(false)}
          onConfirm={() => revoke.mutate(selectedUser.id)}
          pending={revoke.isPending}
          title="Revoke personal plan"
        />
      ) : null}
    </PageState>
  );
}
