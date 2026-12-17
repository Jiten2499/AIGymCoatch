"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { api, ApiError } from "../../lib/api";

function VerifyEmail() {
  const router = useRouter();
  const params = useSearchParams();
  const token = params.get("token") ?? "";
  const reference = params.get("reference") ?? "";
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function verify() {
    setPending(true);
    setError(null);
    try {
      const status = await api<{ reference: string; status: string }>("/public/tenant-signups/verify-email", { method: "POST", body: JSON.stringify({ token }) });
      router.replace(`/signup/success?reference=${status.reference}`);
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "This verification link could not be used.");
    } finally {
      setPending(false);
    }
  }

  async function resend() {
    setPending(true);
    setError(null);
    try {
      await api("/public/tenant-signups/resend-verification", { method: "POST", body: JSON.stringify({ reference }) });
      setMessage("If this registration is still waiting, a new verification email has been sent. It expires in 30 minutes.");
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "A new email could not be sent.");
    } finally {
      setPending(false);
    }
  }

  return (
    <main className="mx-auto flex min-h-screen max-w-lg flex-col justify-center px-6">
      <h1 className="text-3xl font-semibold">Verify your email</h1>
      <p className="mt-3 text-muted">Open the link from your email, or resend it. Verification links expire in 30 minutes and work once.</p>
      {token ? (
        <button className="mt-6 min-h-11 rounded-full bg-accent font-semibold text-background disabled:opacity-60" disabled={pending} onClick={() => void verify()} type="button">
          {pending ? "Checking..." : "Verify email"}
        </button>
      ) : (
        <p className="mt-6">A verification email is on its way. Use the button in that email to continue.</p>
      )}
      {reference ? (
        <button className="mt-4 min-h-11 rounded-full border border-line disabled:opacity-60" disabled={pending} onClick={() => void resend()} type="button">
          Resend verification
        </button>
      ) : null}
      {message ? <p className="mt-4" role="status">{message}</p> : null}
      {error ? (
        <>
          <p className="mt-4" role="alert">{error}</p>
          <Link className="mt-4 text-accent" href="/signup">Update registration</Link>
        </>
      ) : null}
    </main>
  );
}

export default function VerifyEmailPage() {
  return (
    <Suspense fallback={<p className="p-8 text-muted">Loading verification.</p>}>
      <VerifyEmail />
    </Suspense>
  );
}
