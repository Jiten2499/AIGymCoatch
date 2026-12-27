"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { api, ApiError } from "../../../lib/api";
import { newPasswordErrors } from "../../../lib/passwordRules";
import { PasswordErrors, PasswordRequirements } from "../../../components/PasswordRequirements";

type Preview = { fullName: string; email: string; expiresAt: string };

function SetupForm() {
  const router = useRouter();
  const token = useSearchParams().get("token") ?? "";
  const [password, setPassword] = useState("");
  const [confirm, setConfirm] = useState("");
  const [visible, setVisible] = useState(false);
  const [preview, setPreview] = useState<Preview | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const mismatch = confirm.length > 0 && password !== confirm;
  const errors = newPasswordErrors(password, confirm);

  async function checkLink() {
    setPending(true);
    setError(null);
    try {
      setPreview(await api<Preview>("/auth/activation/preview", { method: "POST", body: JSON.stringify({ token }) }));
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "This setup link is invalid or has already been used.");
    } finally {
      setPending(false);
    }
  }

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    setSubmitted(true);
    if (errors.length > 0 || pending) return;
    setPending(true);
    setError(null);
    try {
      await api("/auth/reset-password", { method: "POST", body: JSON.stringify({ token, newPassword: password }) });
      router.replace("/login");
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "The password could not be saved.");
      setPending(false);
    }
  }

  return (
    <main className="mx-auto flex min-h-screen max-w-md flex-col justify-center px-6">
      <h1 className="text-3xl font-semibold">Set your password</h1>
      <p className="mt-3 text-muted">Choose a password for your account. This link expires in 24 hours and works once.</p>
      {!token ? <p className="mt-6" role="alert">This setup link is missing a token.</p> : null}
      {preview ? (
        <div className="mt-6 rounded-2xl border border-line bg-surface p-4 text-sm">
          <p>{preview.fullName}</p>
          <p className="text-muted">{preview.email}</p>
          <p className="mt-2 text-muted">Expires {new Date(preview.expiresAt).toLocaleString()}</p>
        </div>
      ) : token ? (
        <button className="mt-6 min-h-11 rounded-full border border-line" disabled={pending} onClick={() => void checkLink()} type="button">
          {pending ? "Checking link..." : "Check setup link"}
        </button>
      ) : null}
      {preview ? (
        <form className="mt-6 grid gap-4" noValidate onSubmit={(event) => void submit(event)}>
          <label className="grid gap-2">New password
            <input aria-describedby="setup-password-requirements" autoComplete="new-password" className="field" onChange={(event) => { setPassword(event.target.value); setError(null); }} type={visible ? "text" : "password"} value={password} />
          </label>
          <PasswordRequirements id="setup-password-requirements" password={password} submitted={submitted} />
          <label className="grid gap-2">Confirm password
            <input autoComplete="new-password" className="field" onChange={(event) => setConfirm(event.target.value)} type={visible ? "text" : "password"} value={confirm} />
          </label>
          <button className="min-h-11 self-start text-sm font-semibold text-accent" onClick={() => setVisible((current) => !current)} type="button">{visible ? "Hide password" : "Show password"}</button>
          <PasswordErrors errors={submitted ? errors : mismatch ? ["Passwords do not match."] : []} />
          <button className="min-h-11 rounded-full bg-accent font-semibold text-background disabled:opacity-60" disabled={pending} type="submit">
            {pending ? "Saving..." : "Set password"}
          </button>
        </form>
      ) : null}
      {error ? <p className="mt-4" role="alert">{error}</p> : null}
    </main>
  );
}

export default function AccountSetupPage() {
  return (
    <Suspense fallback={<p className="p-8 text-muted">Loading account setup.</p>}>
      <SetupForm />
    </Suspense>
  );
}
