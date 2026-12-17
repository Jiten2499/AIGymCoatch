import Link from "next/link";
import { PublicSiteHeader } from "../components/PublicSiteHeader";

export default function NotFound() {
  return (
    <div className="flex min-h-screen flex-1 flex-col">
      <PublicSiteHeader />
      <main className="mx-auto flex w-full max-w-6xl flex-1 flex-col justify-center px-6 py-16">
        <h1 className="text-3xl font-semibold">This page could not be found.</h1>
        <p className="mt-3 text-muted">The address does not match a Growventur page.</p>
        <Link className="mt-6 text-accent" href="/">
          Back to home
        </Link>
      </main>
    </div>
  );
}
