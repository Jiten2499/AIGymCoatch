import Link from "next/link";

export function PublicSiteHeader() {
  return (
    <header className="sticky top-0 z-20 border-b border-line bg-background">
      <div className="mx-auto flex w-full max-w-6xl flex-wrap items-center justify-between gap-4 px-6 py-6">
        <Link className="text-sm font-semibold tracking-[0.18em] text-accent uppercase" href="/">
          Growventur
        </Link>
        <nav className="flex flex-wrap gap-4 text-sm" aria-label="Site">
          <Link className="text-accent" href="/growfit">
            GrowFit app
          </Link>
          <Link className="text-accent" href="/pricing">
            Pricing
          </Link>
          <Link className="text-accent" href="/docs">
            Documentation
          </Link>
          <Link className="text-accent" href="/contact">
            Contact
          </Link>
          <Link className="text-accent" href="/login">
            Sign in
          </Link>
        </nav>
      </div>
    </header>
  );
}
