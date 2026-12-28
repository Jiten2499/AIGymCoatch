"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { api, ApiError } from "../../lib/api";
import { newPasswordErrors } from "../../lib/passwordRules";
import { PasswordField } from "../../components/PasswordField";
import { PasswordErrors, PasswordRequirements } from "../../components/PasswordRequirements";

function ResetPasswordForm() {
  const router = useRouter();
  const params = useSearchParams();
  const token = params.get("token") ?? "";
  const [password, setPassword] = useState("");
  const [confirm, setConfirm] = useState("");
  const [submitted, setSubmitted] = useState(false);
  const mismatch = confirm.length > 0 && password !== confirm;
  const errors = newPasswordErrors(password, confirm);

  const reset = useMutation({
    mutationFn: () => api("/auth/reset-password", { method: "POST", body: JSON.stringify({ token, newPassword: password }) }),
    onSuccess: () => router.replace("/login"),
  });

  return (
    <main className="mx-auto flex min-h-screen max-w-md flex-col justify-center px-6">
      <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">Growventur</p>
      <h1 className="mt-3 text-3xl font-semibold">Choose a new password</h1>
      <p className="mt-2 text-muted">Use the link from your email once. After you save a password, sign in with it.</p>
      {!token ? <p className="mt-6" role="alert">This reset link is missing a token.</p> : null}
      {token ? (
        <form
          className="mt-8 grid gap-4"
          noValidate
          onSubmit={(event) => {
            event.preventDefault();
            setSubmitted(true);
            if (errors.length === 0 && !reset.isPending) {
              reset.mutate();
            }
          }}
        >
          <div className="grid gap-2">
            <label htmlFor="reset-password">New password</label>
            <PasswordField aria-describedby="reset-password-requirements" autoComplete="new-password" id="reset-password" onChange={(event) => { setPassword(event.target.value); reset.reset(); }} value={password} />
          </div>
          <PasswordRequirements id="reset-password-requirements" password={password} submitted={submitted} />
          <div className="grid gap-2">
            <label htmlFor="reset-confirm">Confirm password</label>
            <PasswordField autoComplete="new-password" id="reset-confirm" onChange={(event) => setConfirm(event.target.value)} value={confirm} />
          </div>
          <PasswordErrors errors={submitted ? errors : mismatch ? ["Passwords do not match."] : []} />
          {reset.error ? <p className="text-sm text-red-300" role="alert">{reset.error instanceof ApiError ? reset.error.message : "The password could not be saved. Check your connection and try again."}</p> : null}
          <button className="min-h-11 rounded-full bg-accent font-semibold text-background disabled:opacity-60" disabled={reset.isPending} type="submit">
            {reset.isPending ? "Saving..." : "Save password"}
          </button>
        </form>
      ) : null}
      <Link className="mt-6 text-accent" href="/login">Back to sign in</Link>
    </main>
  );
}

export default function ResetPasswordPage() {
  return (
    <Suspense fallback={<p className="p-8 text-muted">Loading password reset.</p>}>
      <ResetPasswordForm />
    </Suspense>
  );
}
