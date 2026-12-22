"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { formatBuildSize, getPublicGrowFitRelease, growFitDownloadUrl, type GrowFitRelease } from "../../lib/growfitRelease";

export default function GrowFitDownloadPage() {
  const [release, setRelease] = useState<GrowFitRelease | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    void getPublicGrowFitRelease()
      .then(setRelease)
      .catch(() => setError("The GrowFit download details could not be loaded."));
  }, []);

  return (
    <div className="scroll-smooth bg-background text-foreground">
      <header className="border-b border-line">
        <div className="mx-auto flex w-full max-w-3xl items-center justify-between gap-4 px-6 py-5">
          <Link className="text-sm font-semibold tracking-[0.18em] text-accent uppercase" href="/">
            Growventur
          </Link>
          <nav aria-label="Site" className="flex gap-4 text-sm">
            <Link className="text-accent" href="/docs/growfit">
              Guides
            </Link>
            <Link className="text-accent" href="/growfit/privacy">
              Privacy
            </Link>
          </nav>
        </div>
      </header>
      <main className="mx-auto w-full max-w-3xl px-6 py-12">
        <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">GrowFit</p>
        <h1 className="mt-3 text-4xl font-semibold tracking-tight sm:text-5xl">Download GrowFit</h1>
        <p className="mt-4 text-lg leading-8 text-muted">
          Install the GrowFit app from this page. Android uses the APK download. iPhone can use the website now, or a TestFlight link when one is published.
        </p>
        {error ? <p className="mt-6 text-sm">{error}</p> : null}
        <section className="mt-10 grid gap-4">
          <article className="rounded-3xl border border-line bg-surface p-6">
            <h2 className="text-2xl font-semibold">Android</h2>
            {release?.android ? (
              <>
                <p className="mt-3 text-sm text-muted">
                  Version {release.android.versionName} ({release.android.versionCode}) · {formatBuildSize(release.android.fileSize)}
                </p>
                {release.android.releaseNotes ? <p className="mt-3 leading-7">{release.android.releaseNotes}</p> : null}
                <a className="mt-5 inline-flex min-h-11 items-center rounded-full bg-accent px-5 font-semibold text-background" href={growFitDownloadUrl(release.android.downloadPath)}>
                  Download Android APK
                </a>
              </>
            ) : (
              <p className="mt-3 text-muted">An Android build is not published yet.</p>
            )}
            <ol className="mt-5 list-decimal space-y-2 pl-5 leading-7">
              <li>Open this page on the Android phone.</li>
              <li>Tap Download Android APK.</li>
              <li>Allow the browser to install apps if Android asks.</li>
              <li>Open the downloaded file and tap Install. If Play Protect warns that the app is not from the Play Store, choose Install anyway.</li>
            </ol>
          </article>
          <article className="rounded-3xl border border-line bg-surface p-6">
            <h2 className="text-2xl font-semibold">iPhone</h2>
            <Link className="mt-5 inline-flex min-h-11 items-center rounded-full bg-accent px-5 font-semibold text-background" href="/growfit">
              Open GrowFit in Safari
            </Link>
            {release?.iosInstallUrl ? (
              <a className="mt-5 inline-flex min-h-11 items-center rounded-full bg-accent px-5 font-semibold text-background" href={release.iosInstallUrl} rel="noopener noreferrer">
                Install with TestFlight
              </a>
            ) : null}
            {release?.ios ? (
              <>
                <p className="mt-3 text-sm text-muted">
                  Version {release.ios.versionName} ({release.ios.versionCode}) · {formatBuildSize(release.ios.fileSize)}
                </p>
                <a className="mt-5 inline-flex min-h-11 items-center rounded-full border border-line px-5 font-semibold" href={growFitDownloadUrl(release.ios.downloadPath)}>
                  Download iOS package
                </a>
              </>
            ) : null}
            <ol className="mt-5 list-decimal space-y-2 pl-5 leading-7">
              <li>Open https://growventur.com/growfit in Safari.</li>
              <li>Use GrowFit in the browser, or tap Share, then Add to Home Screen.</li>
              <li>If a TestFlight button is shown, install the TestFlight app first, then open that link.</li>
              <li>An IPA file cannot be installed from Safari on a normal iPhone. Use the website or TestFlight.</li>
            </ol>
          </article>
        </section>
      </main>
      <footer className="border-t border-line px-6 py-6 text-sm text-muted">
        <div className="mx-auto flex w-full max-w-3xl flex-wrap gap-4">
          <span>Growventur</span>
          <Link className="text-accent" href="/growfit/terms">
            Terms
          </Link>
          <Link className="text-accent" href="/growfit/privacy">
            Privacy
          </Link>
        </div>
      </footer>
    </div>
  );
}
