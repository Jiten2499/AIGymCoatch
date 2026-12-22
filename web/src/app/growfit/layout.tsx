import type { Metadata } from "next";

export const metadata: Metadata = {
  metadataBase: new URL(process.env.NEXT_PUBLIC_SITE_URL ?? "https://growventur.com"),
  title: "Download GrowFit | Growventur",
  description: "Download GrowFit for Android, or open GrowFit on iPhone from Safari.",
  alternates: { canonical: "/growfit" },
  robots: { index: true, follow: true },
};

export default function GrowFitLayout({ children }: { children: React.ReactNode }) {
  return children;
}
