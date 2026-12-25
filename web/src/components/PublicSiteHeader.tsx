"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";

const links = [
  { href: "/growfit", label: "GrowFit app" },
  { href: "/pricing", label: "Pricing" },
  { href: "/docs", label: "Documentation" },
  { href: "/contact", label: "Contact" },
  { href: "/login", label: "Sign in" },
];

export function PublicSiteHeader() {
  const pathname = usePathname();
  const [open, setOpen] = useState(false);

  useEffect(() => {
    if (!open) {
      return;
    }
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setOpen(false);
      }
    };
    const onResize = () => {
      if (window.matchMedia("(min-width: 768px)").matches) {
        setOpen(false);
      }
    };
    window.addEventListener("keydown", onKey);
    window.addEventListener("resize", onResize);
    return () => {
      window.removeEventListener("keydown", onKey);
      window.removeEventListener("resize", onResize);
    };
  }, [open]);

  return (
    <header className="sticky top-0 z-20 border-b border-line bg-background">
      <div className="mx-auto flex w-full max-w-6xl items-center justify-between gap-4 px-6 py-4 md:py-6">
        <Link className="text-sm font-semibold tracking-[0.18em] text-accent uppercase" href="/" onClick={() => setOpen(false)}>
          Growventur
        </Link>
        <nav className="hidden items-center gap-6 text-sm md:flex" aria-label="Site">
          {links.map((link) => (
            <Link
              aria-current={pathname === link.href ? "page" : undefined}
              className={`text-accent ${pathname === link.href ? "font-semibold underline underline-offset-8" : ""}`}
              href={link.href}
              key={link.href}
            >
              {link.label}
            </Link>
          ))}
        </nav>
        <button
          aria-controls="public-mobile-menu"
          aria-expanded={open}
          aria-label={open ? "Close menu" : "Open menu"}
          className="grid size-11 place-items-center rounded-full border border-line text-accent md:hidden"
          onClick={() => setOpen((current) => !current)}
          type="button"
        >
          <svg aria-hidden fill="none" height="20" stroke="currentColor" strokeLinecap="round" strokeWidth="2" viewBox="0 0 24 24" width="20">
            {open ? <path d="M6 6l12 12M18 6L6 18" /> : <path d="M4 7h16M4 12h16M4 17h16" />}
          </svg>
        </button>
      </div>
      {open ? (
        <nav aria-label="Mobile site" className="border-t border-line md:hidden" id="public-mobile-menu">
          <ul className="mx-auto grid w-full max-w-6xl px-6 py-2">
            {links.map((link) => (
              <li key={link.href}>
                <Link
                  aria-current={pathname === link.href ? "page" : undefined}
                  className={`flex min-h-12 items-center border-b border-line/60 text-base last:border-b-0 ${pathname === link.href ? "font-semibold text-accent" : ""}`}
                  href={link.href}
                  onClick={() => setOpen(false)}
                >
                  {link.label}
                </Link>
              </li>
            ))}
          </ul>
        </nav>
      ) : null}
    </header>
  );
}
