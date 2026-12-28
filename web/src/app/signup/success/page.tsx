"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useCallback, useEffect, useRef, useState } from "react";
import { api, ApiError } from "../../../lib/api";

type Status = { status: string; paymentStatus: string; planName: string; billingPeriod: string; maskedEmail: string; setupPath?: string | null };
type Checkout = { keyId: string; subscriptionId: string | null; orderId: string | null; amountMinor: number; name: string; description: string; amount: number; currency: string; businessName: string; email: string };

const pollAttempts = 20;
const pollDelayMs = 3000;

function Success() {
  const router = useRouter();
  const reference = useSearchParams().get("reference") ?? "";
  const [status, setStatus] = useState<Status | null>(null);
  const [checking, setChecking] = useState(true);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const running = useRef(false);

  const settle = useCallback(async () => {
    if (running.current) return;
    running.current = true;
    setChecking(true);
    setMessage(null);
    try {
      for (let attempt = 0; attempt < pollAttempts; attempt++) {
        const next = await api<Status>("/public/tenant-signups/checkout/settle", { method: "POST", body: JSON.stringify({ reference }) });
        setStatus(next);
        if (next.status === "Completed") {
          if (next.setupPath) {
            router.push(next.setupPath);
            return;
          }
          setMessage("Payment successful. Your password setup link is on its way to your email.");
          return;
        }
        if (next.paymentStatus === "Failed" || next.status === "ProvisioningFailed" || next.status !== "AwaitingPayment") return;
        await new Promise((resolve) => setTimeout(resolve, pollDelayMs));
      }
      setMessage("Razorpay has not confirmed the payment yet. If money was deducted, it will be confirmed automatically within a few minutes. You will not be charged twice.");
    } catch (caught) {
      setMessage(caught instanceof ApiError ? caught.message : "The payment status could not be checked. Refresh this page to try again.");
    } finally {
      running.current = false;
      setChecking(false);
    }
  }, [reference, router]);

  useEffect(() => {
    if (!reference) return;
    void api<Status>(`/public/tenant-signups/status?reference=${encodeURIComponent(reference)}`).then((next) => {
      setStatus(next);
      if (next.status === "Completed" || next.paymentStatus === "Pending") {
        void settle();
        return;
      }
      setChecking(false);
    }).catch((caught: unknown) => {
      setStatus(null);
      setChecking(false);
      setMessage(caught instanceof ApiError ? caught.message : "This registration could not be loaded.");
    });
  }, [reference, settle]);

  async function pay() {
    setBusy(true);
    setMessage(null);
    try {
      await loadCheckout();
      const session = await api<Checkout>("/public/tenant-signups/checkout", { method: "POST", body: JSON.stringify({ reference }) });
      openCheckout(
        session,
        () => void settle(),
        () => {
          setMessage("Checkout was closed before the payment finished. You can try again.");
          void refreshStatus(reference, setStatus);
        },
        (reason) => {
          setMessage(`Payment failed: ${reason}. You can try again.`);
          void settle();
        },
      );
    } catch (caught) {
      setMessage(caught instanceof ApiError ? caught.message : "Checkout could not be started.");
    } finally {
      setBusy(false);
    }
  }

  const completed = status?.status === "Completed";
  const failed = status?.paymentStatus === "Failed";
  const activationFailed = status?.status === "ProvisioningFailed";
  const canPay = status?.status === "AwaitingPayment" && !checking;
  const heading = completed
    ? "Payment successful."
    : checking
      ? "Checking your payment…"
      : failed
        ? "Payment failed."
        : activationFailed
          ? "Payment received, but activation needs help."
          : status?.status === "AwaitingPayment"
            ? "Your registration is saved."
            : status
              ? "Your Growventur account is being prepared."
              : "Registration not found.";

  return (
    <main className="mx-auto flex min-h-screen max-w-lg flex-col justify-center px-6">
      <h1 className="text-3xl font-semibold">{heading}</h1>
      {checking ? (
        <div aria-live="polite" className="mt-6 flex items-center gap-4 rounded-2xl border border-line bg-surface p-4" role="status">
          <span aria-hidden="true" className="h-8 w-8 animate-spin rounded-full border-4 border-line border-t-accent" />
          <p>Confirming your payment with Razorpay and setting up your workspace. This usually takes less than a minute. Please do not close this page.</p>
        </div>
      ) : (
        <p className="mt-4 leading-7 text-muted">
          {completed
            ? "Your workspace is ready. If you already have an account, sign in with your existing password. Otherwise use the password setup link sent to your email."
            : failed
              ? "Razorpay did not complete this payment. You can retry with the same or a different payment method."
              : activationFailed
                ? "Your payment is recorded. Growventur support will finish setting up your workspace; you do not need to pay again."
                : !status
                  ? "Check the link from your verification email, or start the registration again."
                  : "Your email address has been verified and your selected Growventur plan has been saved. Your account will be activated once the payment is completed."}
        </p>
      )}
      {status ? (
        <div className="mt-6 rounded-2xl border border-line bg-surface p-4 text-sm">
          <p>{status.planName}</p>
          <p className="text-muted">{status.billingPeriod} · {status.paymentStatus}</p>
          <p className="mt-2 text-muted">{status.maskedEmail}</p>
        </div>
      ) : null}
      {canPay ? (
        <button className="mt-6 min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={busy} type="button" onClick={() => void pay()}>
          {failed || status?.paymentStatus === "Pending" ? "Retry payment" : "Continue to payment"}
        </button>
      ) : null}
      {completed && status?.setupPath ? (
        <button className="mt-6 min-h-11 rounded-full bg-accent px-4 font-semibold text-background" type="button" onClick={() => router.push(status.setupPath!)}>Create password</button>
      ) : null}
      {!checking && status?.paymentStatus === "Pending" && status.status === "AwaitingPayment" ? (
        <button className="mt-3 min-h-11 rounded-full border border-line px-4" type="button" onClick={() => void settle()}>Check payment again</button>
      ) : null}
      {message ? <p className="mt-4" role="status">{message}</p> : null}
      <Link className="mt-6 text-accent" href="/login">Go to sign in</Link>
    </main>
  );
}

async function refreshStatus(reference: string, setStatus: (status: Status) => void) {
  try {
    setStatus(await api<Status>(`/public/tenant-signups/status?reference=${encodeURIComponent(reference)}`));
  } catch {
    // The existing status stays on screen.
  }
}

function loadCheckout() {
  if (document.querySelector("script[data-razorpay]")) return Promise.resolve();
  return new Promise<void>((resolve, reject) => {
    const script = document.createElement("script");
    script.src = "https://checkout.razorpay.com/v1/checkout.js";
    script.dataset.razorpay = "true";
    script.onload = () => resolve();
    script.onerror = () => reject(new Error("Checkout script failed"));
    document.body.appendChild(script);
  });
}

function openCheckout(session: Checkout, onPaid: () => void, onDismiss: () => void, onFailed: (reason: string) => void) {
  const Razorpay = (window as unknown as { Razorpay?: new (options: object) => { open: () => void; on: (event: string, handler: (response: { error?: { description?: string } }) => void) => void } }).Razorpay;
  if (!Razorpay) {
    onDismiss();
    return;
  }
  const oneTime = session.orderId ? { order_id: session.orderId, amount: session.amountMinor, currency: session.currency } : { subscription_id: session.subscriptionId };
  const checkout = new Razorpay({
    key: session.keyId,
    ...oneTime,
    name: session.name,
    description: session.description,
    prefill: { email: session.email, name: session.businessName },
    handler: () => onPaid(),
    modal: { ondismiss: onDismiss },
  });
  checkout.on("payment.failed", (response) => onFailed(response.error?.description ?? "the payment was not completed"));
  checkout.open();
}

export default function SignupSuccessPage() {
  return (
    <Suspense fallback={<p className="p-8 text-muted">Loading confirmation.</p>}>
      <Success />
    </Suspense>
  );
}
