"use client";

import { useMutation } from "@tanstack/react-query";
import { useState } from "react";
import { FormDialog } from "../../../components/FormDialog";
import { api, ApiError } from "../../../lib/api";
import { formatAmount } from "../../../lib/money";
import { memberPaymentMethods } from "./memberWizard";

const referenceMethods = new Set<string>(["Upi", "DebitCard", "CreditCard", "BankTransfer", "OnlinePayment", "Cheque"]);

export function PtPendingPaymentDialog({
  assignmentId,
  currency,
  memberId,
  onCancel,
  onSaved,
  packageName,
  pending,
}: {
  assignmentId: string;
  currency: string;
  memberId: string;
  onCancel: () => void;
  onSaved: () => Promise<void>;
  packageName: string;
  pending: number;
}) {
  const [amount, setAmount] = useState(String(pending));
  const [method, setMethod] = useState<(typeof memberPaymentMethods)[number]>("Cash");
  const [payDate, setPayDate] = useState(new Date().toISOString().slice(0, 10));
  const [reference, setReference] = useState("");
  const [formError, setFormError] = useState<string | null>(null);
  const collect = useMutation({
    mutationFn: () => api(`/members/${memberId}/pt-assignments/${assignmentId}/payments`, {
      method: "POST",
      body: JSON.stringify({ amount: Number(amount), paymentMethod: method, paymentDate: payDate, referenceNumber: reference.trim() || null, notes: null }),
    }),
    onSuccess: onSaved,
  });

  function save() {
    const value = Number(amount);
    if (!amount.trim() || !(value > 0)) {
      setFormError("Enter the amount received.");
      return;
    }
    if (value > pending) {
      setFormError(`Payment cannot be more than the pending ${formatAmount(pending, currency)}.`);
      return;
    }
    if (referenceMethods.has(method) && !reference.trim()) {
      setFormError("Enter a reference number for this payment method.");
      return;
    }
    setFormError(null);
    collect.mutate();
  }

  return (
    <FormDialog onCancel={onCancel} title="Pay pending PT amount">
      <div className="grid gap-3">
        <p className="text-sm text-muted">{packageName} · pending {formatAmount(pending, currency)}</p>
        <input aria-label="Pending payment amount" className="field" max={pending} min="0" onChange={(event) => setAmount(event.target.value)} step="0.01" type="number" value={amount} />
        <select aria-label="Pending payment method" className="field" onChange={(event) => setMethod(event.target.value as (typeof memberPaymentMethods)[number])} value={method}>
          {memberPaymentMethods.map((item) => <option key={item} value={item}>{item}</option>)}
        </select>
        <input aria-label="Pending payment date" className="field" onChange={(event) => setPayDate(event.target.value)} type="date" value={payDate} />
        <input aria-label="Pending payment reference" className="field" onChange={(event) => setReference(event.target.value)} placeholder={referenceMethods.has(method) ? "Reference number" : "Reference number, optional"} value={reference} />
        {formError ? <p role="alert">{formError}</p> : null}
        {collect.error instanceof ApiError ? <p role="alert">{collect.error.message}</p> : null}
        <div className="mt-2 flex flex-wrap justify-end gap-3">
          <button className="min-h-11 rounded-full border border-line px-4" disabled={collect.isPending} onClick={onCancel} type="button">Cancel</button>
          <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={collect.isPending} onClick={save} type="button">{collect.isPending ? "Saving..." : "Save payment"}</button>
        </div>
      </div>
    </FormDialog>
  );
}
