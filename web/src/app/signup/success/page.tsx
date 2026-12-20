"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { api, ApiError } from "../../../lib/api";

type Status = { status: string; paymentStatus: string; planName: string; billingPeriod: string; maskedEmail: string; setupPath?: string | null };
type Checkout = { keyId: string; subscriptionId: string; name: string; description: string; amount: number; currency: string; businessName: string; email: string };
type PaymentResult = { razorpay_payment_id?: string; razorpay_subscription_id?: string; razorpay_signature?: string };

const setupMessage = "Payment successful. You will get a password set link on your email.";
const pendingMessage = "Payment received. Your workspace is being activated. Refresh this page in a minute; you will not be charged again.";

function Success() {
  const router = useRouter();
  const reference = useSearchParams().get("reference") ?? "";
  const [status, setStatus] = useState<Status | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [setupPath, setSetupPath] = useState<string | null>(null);
  const [paidSuccess, setPaidSuccess] = useState(false);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!reference) return;
    void api<Status>(`/public/tenant-signups/status?reference=${encodeURIComponent(reference)}`).then(async (next) => {
      setStatus(next);
      if (next.status !== "Completed") return;
      setPaidSuccess(true);
      setMessage(setupMessage);
      const stored = sessionStorage.getItem(setupKey(reference));
      if (stored) {
        setSetupPath(stored);
        return;
      }
      const issued = await api<{ setupPath: string | null }>("/public/tenant-signups/setup-path", { method: "POST", body: JSON.stringify({ reference }) });
      if (issued.setupPath) {
        sessionStorage.setItem(setupKey(reference), issued.setupPath);
        setSetupPath(issued.setupPath);
      }
    }).catch(() => setStatus(null));
  }, [reference]);

  async function pay() {
    setBusy(true);
    setMessage(null);
    try {
      await loadCheckout();
      const session = await api<Checkout>("/public/tenant-signups/checkout", { method: "POST", body: JSON.stringify({ reference }) });
      openCheckout(session, reference, async (result) => {
        setPaidSuccess(true);
        setMessage("Payment received. Activating your account…");
        const confirmed = await confirmPayment(reference, session.subscriptionId, result);
        if (confirmed) {
          setStatus(confirmed);
          setMessage(confirmed.status === "Completed" ? setupMessage : pendingMessage);
          if (confirmed.setupPath) {
            sessionStorage.setItem(setupKey(reference), confirmed.setupPath);
            setSetupPath(confirmed.setupPath);
            return;
          }
        } else {
          setMessage(pendingMessage);
        }
        try {
          const issued = await api<{ setupPath: string | null }>("/public/tenant-signups/setup-path", { method: "POST", body: JSON.stringify({ reference }) });
          if (issued.setupPath) {
            sessionStorage.setItem(setupKey(reference), issued.setupPath);
            setSetupPath(issued.setupPath);
          }
        } catch {
          // The email link remains available if the setup path is not ready yet.
        }
        for (let attempt = 0; attempt < 10 && !sessionStorage.getItem(setupKey(reference)); attempt++) {
          await new Promise((resolve) => setTimeout(resolve, 3000));
          try {
            const next = await api<Status>(`/public/tenant-signups/status?reference=${encodeURIComponent(reference)}`);
            setStatus(next);
            if (next.status === "Completed") {
              setMessage(setupMessage);
              const issued = await api<{ setupPath: string | null }>("/public/tenant-signups/setup-path", { method: "POST", body: JSON.stringify({ reference }) });
              if (issued.setupPath) {
                sessionStorage.setItem(setupKey(reference), issued.setupPath);
                setSetupPath(issued.setupPath);
              }
              break;
            }
            if (next.status === "ProvisioningFailed") break;
          } catch {
            // Keep polling while activation settles.
          }
        }
      }, setMessage);
    } catch (caught) {
      setMessage(caught instanceof ApiError ? caught.message : "Checkout could not be started.");
    } finally {
      setBusy(false);
    }
  }

  const awaitingPayment = status?.status === "AwaitingPayment" && !paidSuccess;
  const readyForPassword = status?.status === "Completed";
  const activationFailed = paidSuccess && status?.status === "ProvisioningFailed";
  return (
    <main className="mx-auto flex min-h-screen max-w-lg flex-col justify-center px-6">
      <h1 className="text-3xl font-semibold">{awaitingPayment ? "Your registration is saved." : readyForPassword ? "Payment successful." : activationFailed ? "Payment received, but activation needs help." : paidSuccess ? "Payment received." : "Your Growventur account is being prepared."}</h1>
      <p className="mt-4 leading-7 text-muted">
        {awaitingPayment
          ? "Your email address has been verified and your selected Growventur plan has been saved. Your account will be activated once the subscription payment process is completed."
          : readyForPassword
            ? setupMessage
            : activationFailed
              ? "Your payment is recorded. Growventur support will finish setting up your workspace; you do not need to pay again."
              : paidSuccess
                ? pendingMessage
                : "The administrator will receive a secure account setup link. Use that one-time link to choose a password. No password is sent by email."}
      </p>
      {status ? (
        <div className="mt-6 rounded-2xl border border-line bg-surface p-4 text-sm">
          <p>{status.planName}</p>
          <p className="text-muted">{status.billingPeriod} · {status.paymentStatus}</p>
          <p className="mt-2 text-muted">{status.maskedEmail}</p>
        </div>
      ) : null}
      {awaitingPayment ? <button className="mt-6 min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={busy} type="button" onClick={() => void pay()}>Continue to payment</button> : null}
      {readyForPassword ? (
        <button className="mt-6 min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={!setupPath} type="button" onClick={() => setupPath && router.push(setupPath)}>
          {setupPath ? "Create password" : "Preparing password setup"}
        </button>
      ) : null}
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

function openCheckout(session: Checkout, reference: string, onPaid: (result: PaymentResult) => Promise<void>, onDone: (message: string) => void) {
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
    handler: (response: PaymentResult) => {
      void onPaid(response);
    },
    modal: { ondismiss: () => onDone("Checkout was closed. You can try again from this page.") },
  }).open();
}

function setupKey(reference: string) {
  return `lifefit.signup.setup.${reference}`;
}

async function confirmPayment(reference: string, subscriptionId: string, response: PaymentResult) {
  const body = JSON.stringify({ reference, razorpayPaymentId: response.razorpay_payment_id ?? "", razorpaySubscriptionId: response.razorpay_subscription_id ?? subscriptionId, razorpaySignature: response.razorpay_signature ?? "" });
  for (let attempt = 0; attempt < 6; attempt++) {
    try {
      const confirmed = await api<Status>("/public/tenant-signups/checkout/confirm", { method: "POST", body });
      if (confirmed.setupPath || confirmed.status === "Completed") {
        if (confirmed.setupPath) return confirmed;
        const refreshed = await api<Status>("/public/tenant-signups/checkout/confirm", { method: "POST", body });
        return refreshed.setupPath ? refreshed : confirmed;
      }
    } catch {
      // Retry while the subscription confirmation settles.
    }
    await new Promise((resolve) => setTimeout(resolve, 1500));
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
