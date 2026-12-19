"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { api, ApiError } from "../../../lib/api";

type Status = { status: string; paymentStatus: string; planName: string; billingPeriod: string; maskedEmail: string; setupPath?: string | null };
type Checkout = { keyId: string; subscriptionId: string; name: string; description: string; amount: number; currency: string; businessName: string; email: string };

const setupMessage = "Payment successful. You will get a password set link on your email.";

function Success() {
  const router = useRouter();
  const reference = useSearchParams().get("reference") ?? "";
  const [status, setStatus] = useState<Status | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!reference) return;
    void api<Status>(`/public/tenant-signups/status?reference=${encodeURIComponent(reference)}`).then(setStatus).catch(() => setStatus(null));
  }, [reference]);

  async function pay() {
    setBusy(true);
    setMessage(null);
    try {
      await loadCheckout();
      const session = await api<Checkout>("/public/tenant-signups/checkout", { method: "POST", body: JSON.stringify({ reference }) });
      openCheckout(session, reference, router, setStatus, setMessage);
    } catch (caught) {
      setMessage(caught instanceof ApiError ? caught.message : "Checkout could not be started.");
    } finally {
      setBusy(false);
    }
  }

  const paid = status?.status === "AwaitingPayment";
  const ready = status?.status === "Completed";
  return (
    <main className="mx-auto flex min-h-screen max-w-lg flex-col justify-center px-6">
      <h1 className="text-3xl font-semibold">{paid ? "Your registration is saved." : ready ? "Payment successful." : "Your Growventur account is being prepared."}</h1>
      <p className="mt-4 leading-7 text-muted">
        {paid
          ? "Your email address has been verified and your selected Growventur plan has been saved. Your account will be activated once the subscription payment process is completed."
          : ready
            ? setupMessage
            : "The administrator will receive a secure account setup link. Use that one-time link to choose a password. No password is sent by email."}
      </p>
      {status ? (
        <div className="mt-6 rounded-2xl border border-line bg-surface p-4 text-sm">
          <p>{status.planName}</p>
          <p className="text-muted">{status.billingPeriod} · {status.paymentStatus}</p>
          <p className="mt-2 text-muted">{status.maskedEmail}</p>
        </div>
      ) : null}
      {paid ? <button className="mt-6 min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={busy} type="button" onClick={() => void pay()}>Continue to payment</button> : null}
      {message ? <p className="mt-4" role="status">{message}</p> : null}
      <Link className="mt-6 text-accent" href="/login">Go to sign in</Link>
    </main>
  );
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

function openCheckout(session: Checkout, reference: string, router: { replace: (path: string) => void }, setStatus: (status: Status) => void, onDone: (message: string) => void) {
  const Razorpay = (window as unknown as { Razorpay?: new (options: object) => { open: () => void } }).Razorpay;
  if (!Razorpay) {
    onDone("Checkout could not be opened. Refresh and try again.");
    return;
  }
  new Razorpay({
    key: session.keyId,
    subscription_id: session.subscriptionId,
    name: session.name,
    description: session.description,
    prefill: { email: session.email, name: session.businessName },
    handler: (response: { razorpay_payment_id?: string; razorpay_subscription_id?: string; razorpay_signature?: string }) => {
      void finishPayment(reference, session.subscriptionId, response, router, setStatus, onDone);
    },
    modal: { ondismiss: () => onDone("Checkout was closed. You can try again from this page.") },
  }).open();
}

async function finishPayment(reference: string, subscriptionId: string, response: { razorpay_payment_id?: string; razorpay_subscription_id?: string; razorpay_signature?: string }, router: { replace: (path: string) => void }, setStatus: (status: Status) => void, onDone: (message: string) => void) {
  onDone("Payment successful. Preparing your password setup.");
  try {
    const confirmed = await api<Status>("/public/tenant-signups/checkout/confirm", { method: "POST", body: JSON.stringify({ reference, razorpayPaymentId: response.razorpay_payment_id ?? "", razorpaySubscriptionId: response.razorpay_subscription_id ?? subscriptionId, razorpaySignature: response.razorpay_signature ?? "" }) });
    setStatus(confirmed);
    if (confirmed.setupPath) {
      onDone(confirmed.setupPath === "/login" ? "Payment successful. Sign in with your existing account. A confirmation email is also on its way." : setupMessage);
      router.replace(confirmed.setupPath);
      return;
    }
    if (confirmed.status === "Completed") {
      onDone(setupMessage);
      return;
    }
  } catch {
    // Webhook provisioning can finish after the browser confirm call.
  }

  const completed = await waitForCompletion(reference);
  if (completed) {
    setStatus(completed);
    onDone(setupMessage);
    return;
  }

  onDone(setupMessage);
}

async function waitForCompletion(reference: string) {
  for (let attempt = 0; attempt < 8; attempt++) {
    await new Promise((resolve) => setTimeout(resolve, 1500));
    try {
      const status = await api<Status>(`/public/tenant-signups/status?reference=${encodeURIComponent(reference)}`);
      if (status.status === "Completed") {
        return status;
      }
    } catch {
      // Keep polling while provisioning finishes.
    }
  }
  return null;
}

export default function SignupSuccessPage() {
  return (
    <Suspense fallback={<p className="p-8 text-muted">Loading confirmation.</p>}>
      <Success />
    </Suspense>
  );
}
