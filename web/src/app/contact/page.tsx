import type { Metadata } from "next";
import { ContactForm } from "../../components/ContactForm";
import { PublicSiteHeader } from "../../components/PublicSiteHeader";

export const metadata: Metadata = {
  metadataBase: new URL(process.env.NEXT_PUBLIC_SITE_URL ?? "https://growventur.com"),
  title: "Contact Us | Growventur",
  description: "Talk to the Growventur team about gym management, product demonstrations, pricing, onboarding, and support.",
  alternates: { canonical: "/contact" },
  robots: { index: true, follow: true },
};

const topics = [
  { title: "General enquiries", copy: "Questions about Growventur, our company, or how the platform fits your fitness business." },
  { title: "Product support", copy: "Help with your workspace, members, staff, billing records, or the GrowFit app." },
  { title: "Pricing and subscriptions", copy: "Find the right plan, compare seats and features, or discuss yearly billing." },
  { title: "Gym onboarding", copy: "Plan your move to Growventur, import members, and get your team trained." },
];

export default function ContactPage() {
  return (
    <div className="flex flex-1 flex-col">
      <PublicSiteHeader />
      <main className="mx-auto w-full max-w-6xl flex-1 px-6 py-12 sm:py-16">
        <div className="grid gap-12 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)] lg:gap-16">
          <section aria-labelledby="contact-heading">
            <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">Contact us</p>
            <h1 className="mt-4 text-4xl leading-tight font-semibold tracking-tight sm:text-5xl" id="contact-heading">
              Let&apos;s grow your fitness business together.
            </h1>
            <p className="mt-6 text-lg leading-8 text-muted">
              Have questions about Growventur? Looking to manage your gym more efficiently, explore our features, or discuss how we can help your fitness
              business grow? Our team is here to help. Send us a message and we&apos;ll get back to you as soon as possible.
            </p>
            <ul className="mt-10 grid gap-4 sm:grid-cols-2">
              {topics.map((topic) => (
                <li className="rounded-3xl border border-line bg-surface p-5" key={topic.title}>
                  <span aria-hidden className="block h-1.5 w-10 rounded-full bg-accent" />
                  <h2 className="mt-4 text-lg font-semibold">{topic.title}</h2>
                  <p className="mt-2 text-sm leading-6 text-muted">{topic.copy}</p>
                </li>
              ))}
            </ul>
          </section>
          <section aria-label="Contact form" className="self-start rounded-3xl border border-line bg-surface p-6 shadow-[0_30px_80px_-40px_rgba(200,245,78,0.25)] sm:p-8">
            <ContactForm />
          </section>
        </div>
      </main>
    </div>
  );
}
