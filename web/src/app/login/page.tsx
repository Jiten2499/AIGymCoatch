"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { z } from "zod";
import { PasswordField } from "../../components/PasswordField";
import { ApiError, api, login } from "../../lib/api";
import { enterWorkspace } from "../../lib/home";
import { touchActivity } from "../../lib/session";

const loginSchema = z.object({
  email: z.string().email("Enter a valid email"),
  password: z.string().min(1, "Enter your password"),
});

const forgotSchema = z.object({
  email: z.string().email("Enter a valid email"),
});

type LoginValues = z.infer<typeof loginSchema>;
type ForgotValues = z.infer<typeof forgotSchema>;

export default function LoginPage() {
  const router = useRouter();
  const [mode, setMode] = useState<"sign-in" | "forgot">("sign-in");
  const [serverError, setServerError] = useState<string | null>(null);
  const [forgotSent, setForgotSent] = useState(false);
  const loginForm = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: "", password: "" },
  });
  const forgotForm = useForm<ForgotValues>({
    resolver: zodResolver(forgotSchema),
    defaultValues: { email: "" },
  });

  const submitLogin = loginForm.handleSubmit(async (values) => {
    setServerError(null);
    try {
      await login(values.email, values.password);
      touchActivity();
      router.replace(await enterWorkspace());
    } catch (error) {
      setServerError(error instanceof ApiError ? error.message : "Sign-in failed.");
    }
  });

  const submitForgot = forgotForm.handleSubmit(async (values) => {
    setServerError(null);
    setForgotSent(false);
    try {
      await api("/auth/forgot-password", {
        method: "POST",
        body: JSON.stringify({ email: values.email.trim() }),
      });
      setForgotSent(true);
    } catch (error) {
      setServerError(
        error instanceof ApiError ? error.message : "The reset email could not be sent.",
      );
    }
  });

  return (
    <main className="grid h-dvh grid-rows-2 overflow-hidden bg-[#05080c] lg:grid-cols-2 lg:grid-rows-1">
      <div className="contents">
        <section className="flex h-full min-h-0 flex-col overflow-hidden bg-[#12182c] px-6 py-6 sm:px-10 lg:px-16 lg:py-10">
          <div className="flex items-center gap-3">
            <span className="grid h-11 w-11 place-items-center rounded-2xl bg-accent text-[#10200a]">
              <svg aria-hidden="true" className="h-6 w-6" fill="none" viewBox="0 0 24 24">
                <path
                  d="M4 16.5 9.2 11l3.3 3.2L20 7"
                  stroke="currentColor"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth="2.4"
                />
                <path
                  d="M14 7h6v6"
                  stroke="currentColor"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  strokeWidth="2.4"
                />
              </svg>
            </span>
            <p className="text-xl font-semibold tracking-tight">Growventur</p>
          </div>
          <h2 className="mt-8 text-4xl font-semibold tracking-tight text-balance sm:text-5xl">
            Build. Grow. Succeed.
          </h2>
          <p className="mt-4 max-w-md text-base leading-7 text-[#b7c0d4]">
            One platform to manage your business, empower your team and grow your community.
          </p>
          <div className="relative mt-6 min-h-0 flex-1">
            <Image
              alt="Glowing blocks rising into an upward arrow"
              className="object-contain"
              fill
              priority
              sizes="(min-width: 1024px) 50vw, 100vw"
              src="/growventur-growth.png"
            />
          </div>
          <p className="mt-4 shrink-0 text-sm text-[#9aa6bd]">Your growth journey starts here.</p>
        </section>
        <section className="flex h-full min-h-0 items-center overflow-hidden bg-background px-6 py-6 sm:px-12 lg:px-16">
          <div className="w-full max-w-md">
            <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">
              Growventur
            </p>
            {mode === "sign-in" ? (
              <>
                <h1 className="mt-3 text-3xl font-semibold">Platform sign in</h1>
                <p className="mt-2 text-muted">Your workspace opens after sign-in.</p>
                <form className="mt-8 grid gap-4" onSubmit={submitLogin}>
                  <label className="grid gap-2">
                    Email
                    <input
                      className="min-h-11 rounded-xl border border-line bg-surface px-3"
                      type="email"
                      {...loginForm.register("email")}
                    />
                    {loginForm.formState.errors.email ? (
                      <span className="text-sm text-red-300">
                        {loginForm.formState.errors.email.message}
                      </span>
                    ) : null}
                  </label>
                  <div className="grid gap-2">
                    <label htmlFor="login-password">Password</label>
                    <PasswordField
                      autoComplete="current-password"
                      id="login-password"
                      inputClassName="min-h-11 rounded-xl border border-line bg-surface px-3"
                      {...loginForm.register("password")}
                    />
                    {loginForm.formState.errors.password ? (
                      <span className="text-sm text-red-300">
                        {loginForm.formState.errors.password.message}
                      </span>
                    ) : null}
                  </div>
                  {serverError ? <p role="alert">{serverError}</p> : null}
                  <button
                    className="min-h-11 rounded-full bg-accent font-semibold text-background disabled:opacity-60"
                    disabled={loginForm.formState.isSubmitting}
                    type="submit"
                  >
                    {loginForm.formState.isSubmitting ? "Signing in..." : "Sign in"}
                  </button>
                </form>
                <button
                  className="mt-4 min-h-11 text-left text-accent"
                  onClick={() => {
                    setMode("forgot");
                    setServerError(null);
                    setForgotSent(false);
                    forgotForm.reset({ email: loginForm.getValues("email") });
                  }}
                  type="button"
                >
                  Forgot password?
                </button>
              </>
            ) : (
              <>
                <h1 className="mt-3 text-3xl font-semibold">Reset your password</h1>
                <p className="mt-2 text-muted">
                  Enter the email registered on your GrowFit AI account. If it matches an active
                  account, a reset link is emailed.
                </p>
                {forgotSent ? (
                  <p className="mt-6 rounded-2xl border border-line bg-surface p-4" role="status">
                    If that email is registered, a password reset link is on its way. Check your
                    inbox and spam folder.
                  </p>
                ) : (
                  <form className="mt-8 grid gap-4" onSubmit={submitForgot}>
                    <label className="grid gap-2">
                      Email
                      <input
                        className="min-h-11 rounded-xl border border-line bg-surface px-3"
                        type="email"
                        {...forgotForm.register("email")}
                      />
                      {forgotForm.formState.errors.email ? (
                        <span className="text-sm text-red-300">
                          {forgotForm.formState.errors.email.message}
                        </span>
                      ) : null}
                    </label>
                    {serverError ? <p role="alert">{serverError}</p> : null}
                    <button
                      className="min-h-11 rounded-full bg-accent font-semibold text-background disabled:opacity-60"
                      disabled={forgotForm.formState.isSubmitting}
                      type="submit"
                    >
                      {forgotForm.formState.isSubmitting
                        ? "Sending..."
                        : "Send password reset link"}
                    </button>
                  </form>
                )}
                <button
                  className="mt-4 min-h-11 text-left text-accent"
                  onClick={() => {
                    setMode("sign-in");
                    setServerError(null);
                    setForgotSent(false);
                  }}
                  type="button"
                >
                  Back to sign in
                </button>
                {forgotSent ? (
                  <Link className="mt-2 text-sm text-muted" href="/login">
                    Open sign in
                  </Link>
                ) : null}
              </>
            )}
          </div>
        </section>
      </div>
    </main>
  );
}
