"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { z } from "zod";
import type { FeatureRow, Plan } from "../../../lib/types";
import { listPriceError, PlanPriceFields } from "./PlanPriceFields";

const schema = z.object({
  code: z.string().min(1).max(64).regex(/^[A-Za-z0-9_]+$/, "Use letters, numbers, or underscores"),
  name: z.string().min(1).max(200),
  description: z.string().max(1000),
  appliesTo: z.enum(["Personal", "Business", "Any"]),
  sortOrder: z.number().int(),
  baseCapacity: z.number().int().min(0),
  showInGrowFit: z.boolean(),
  displayName: z.string().max(200),
  shortDescription: z.string().max(500),
  badgeText: z.string().max(64),
  highlightRecommended: z.boolean(),
  purchaseType: z.enum(["Free", "OneTime", "Subscription"]),
  googlePlayProductId: z.string().max(128),
  googlePlayBasePlanId: z.string().max(128),
  validityDays: z.number().int().positive().nullable(),
  price: z.number().min(0).nullable(),
  currency: z.string().max(3),
  showOnWebsite: z.boolean(),
  freeSelfService: z.boolean(),
  monthlyPrice: z.number().min(0).nullable(),
  yearlyPrice: z.number().min(0).nullable(),
  monthlyListPrice: z.number().min(0).nullable(),
  yearlyListPrice: z.number().min(0).nullable(),
  publicCurrency: z.string().max(3),
  activateNow: z.boolean(),
  features: z.array(z.string()),
}).superRefine((values, context) => {
  if (values.appliesTo === "Personal" && values.purchaseType !== "Free" && values.price != null && values.currency.trim().length !== 3) {
    context.addIssue({ code: "custom", message: "Use a 3-letter currency code", path: ["currency"] });
  }
  if (values.appliesTo !== "Personal" && ((values.monthlyPrice ?? 0) > 0 || (values.yearlyPrice ?? 0) > 0) && values.publicCurrency.trim().length !== 3) {
    context.addIssue({ code: "custom", message: "Use a 3-letter currency code", path: ["publicCurrency"] });
  }
  if (values.appliesTo !== "Personal") {
    for (const [listField, price] of [["monthlyListPrice", values.monthlyPrice], ["yearlyListPrice", values.yearlyPrice]] as const) {
      const message = listPriceError(values[listField], price);
      if (message) {
        context.addIssue({ code: "custom", message, path: [listField] });
      }
    }
  }
});

export type PlanFormValues = z.infer<typeof schema>;

const audienceHelp: Record<PlanFormValues["appliesTo"], string> = {
  Personal: "Assigned to a personal GrowFit account. Business workspaces cannot use this plan.",
  Business: "Assigned to a business workspace. It is not listed in the GrowFit personal catalogue.",
  Any: "The existing assignment rules allow this plan for a person or a business. GrowFit still lists only plans marked Personal.",
};

export function PlanForm({
  initial,
  features,
  pending,
  error,
  onCancel,
  onSubmit,
}: {
  initial: Plan | null;
  features: FeatureRow[];
  pending: boolean;
  error: string | null;
  onCancel: () => void;
  onSubmit: (values: PlanFormValues) => void;
}) {
  const form = useForm<PlanFormValues>({
    resolver: zodResolver(schema),
    defaultValues: valuesFrom(initial),
  });
  const appliesTo = form.watch("appliesTo");
  const purchaseType = form.watch("purchaseType");
  const personal = appliesTo === "Personal";

  useEffect(() => {
    form.reset(valuesFrom(initial));
  }, [form, initial]);

  return (
    <div className="fixed inset-0 z-20 flex justify-end bg-black/60" role="presentation">
      <form aria-modal="true" className="flex h-full w-full max-w-xl flex-col gap-6 overflow-y-auto bg-surface p-6" onSubmit={form.handleSubmit(onSubmit)} role="dialog">
        <div>
          <h2 className="text-2xl font-semibold">{initial ? "Edit plan" : "Create plan"}</h2>
          <p className="mt-2 text-muted">Licensing plans control access. They are separate from workout and nutrition plans.</p>
        </div>
        <section className="grid gap-3">
          <h3 className="font-semibold">Basic information</h3>
          <label className="grid gap-1">Plan code<input aria-label="Plan code" className="field" disabled={Boolean(initial)} {...form.register("code")} /></label>
          {form.formState.errors.code ? <p role="alert">{form.formState.errors.code.message}</p> : null}
          <label className="grid gap-1">Plan name<input aria-label="Plan name" className="field" {...form.register("name")} /></label>
          <label className="grid gap-1">Description<textarea aria-label="Description" className="field" {...form.register("description")} /></label>
          <label className="grid gap-1">Applies to
            <select aria-label="Applies to" className="field" {...form.register("appliesTo")}>
              <option value="Personal">Personal</option>
              <option value="Business">Business</option>
              <option value="Any">Any</option>
            </select>
          </label>
          <p className="text-muted">{audienceHelp[appliesTo]}</p>
        </section>
        <section className="grid gap-3">
          <h3 className="font-semibold">Plan configuration</h3>
          <label className="grid gap-1">Display order<input aria-label="Display order" className="field" type="number" {...form.register("sortOrder", { valueAsNumber: true })} /><span className="text-muted">Lower numbers appear first in admin and GrowFit.</span></label>
          {personal ? null : (
            <>
              <label className="grid gap-1">Base seats<input aria-label="Base seats" className="field" type="number" {...form.register("baseCapacity", { valueAsNumber: true })} /><span className="text-muted">Seats included when this plan is assigned to a business workspace.</span></label>
              <label className="grid gap-1">Duration
                <select aria-label="Duration" className="field" onChange={(event) => form.setValue("validityDays", event.target.value === "" ? null : Number(event.target.value), { shouldDirty: true, shouldValidate: true })} value={form.watch("validityDays") ?? ""}>
                  <option value="">No fixed duration</option>
                  {durationChoices(form.watch("validityDays")).map((choice) => <option key={choice.days} value={choice.days}>{choice.label}</option>)}
                </select>
              </label>
              <label className="flex min-h-11 items-center gap-3">
                <input
                  aria-label="Most recommended"
                  checked={form.watch("highlightRecommended")}
                  onChange={(event) => form.setValue("highlightRecommended", event.target.checked, { shouldDirty: true, shouldValidate: true })}
                  type="checkbox"
                />
                Most recommended
              </label>
              <p className="text-muted">Shows a Most recommended badge on the public business plan card.</p>
              <label className="flex min-h-11 items-center gap-3">
                <input aria-label="Show on public website" checked={form.watch("showOnWebsite")} onChange={(event) => form.setValue("showOnWebsite", event.target.checked, { shouldDirty: true })} type="checkbox" />
                Show on the public pricing page
              </label>
              <label className="flex min-h-11 items-center gap-3">
                <input aria-label="Free self-service" checked={form.watch("freeSelfService")} onChange={(event) => form.setValue("freeSelfService", event.target.checked, { shouldDirty: true })} type="checkbox" />
                Activate free signups without payment
              </label>
              <PlanPriceFields form={form} />
              <label className="grid gap-1">Public currency<input aria-label="Public currency" className="field" maxLength={3} {...form.register("publicCurrency")} /></label>
              {form.formState.errors.publicCurrency ? <p role="alert">{form.formState.errors.publicCurrency.message}</p> : null}
            </>
          )}
        </section>
        <section className="grid gap-3">
          <h3 className="font-semibold">Features</h3>
          {features.map((feature) => (
            <label className="flex min-h-11 items-start gap-3" key={feature.code}>
              <input type="checkbox" value={feature.code} {...form.register("features")} />
              <span><span className="font-medium">{feature.name}</span><span className="block text-muted">{feature.code}{feature.description ? ` · ${feature.description}` : ""}</span></span>
            </label>
          ))}
        </section>
        {personal ? (
          <section className="grid gap-3">
            <h3 className="font-semibold">GrowFit app visibility</h3>
            <label className="flex min-h-11 items-center gap-3">
              <input
                aria-label="Show in GrowFit mobile app"
                checked={form.watch("showInGrowFit")}
                onChange={(event) => form.setValue("showInGrowFit", event.target.checked, { shouldDirty: true, shouldValidate: true })}
                type="checkbox"
              />
              Show in GrowFit mobile app
            </label>
            <p className="text-muted">When enabled, eligible personal users can see this plan after it is Active. Active and published are separate.</p>
            <label className="grid gap-1">Display name<input aria-label="Display name" className="field" {...form.register("displayName")} /></label>
            <label className="grid gap-1">Short description<textarea aria-label="Short description" className="field" {...form.register("shortDescription")} /></label>
            <label className="flex min-h-11 items-center gap-3">
              <input
                aria-label="Mark as most popular"
                checked={form.watch("highlightRecommended")}
                onChange={(event) => form.setValue("highlightRecommended", event.target.checked, { shouldDirty: true, shouldValidate: true })}
                type="checkbox"
              />
              Mark as most popular
            </label>
            <p className="text-muted">Shows a Most Popular badge on this plan in GrowFit.</p>
            <label className="grid gap-1">Badge text<input aria-label="Badge text" className="field" placeholder="Most Popular" {...form.register("badgeText")} /><span className="text-muted">Optional. Defaults to Most Popular when the plan is marked.</span></label>
          </section>
        ) : null}
        {personal ? (
          <section className="grid gap-3">
            <h3 className="font-semibold">Commercial configuration</h3>
            <p className="text-muted">List price is shown in GrowFit. Google Play still verifies paid activation.</p>
            <label className="grid gap-1">Purchase type
              <select aria-label="Purchase type" className="field" {...form.register("purchaseType")}>
                <option value="Free">Free</option>
                <option value="OneTime">One-time</option>
                <option value="Subscription">Subscription</option>
              </select>
            </label>
            {purchaseType !== "Free" ? (
              <>
                <div className="grid grid-cols-2 gap-3">
                  <label className="grid gap-1">Price<input aria-label="Price" className="field" inputMode="decimal" step="0.01" type="number" {...form.register("price", { setValueAs: (value) => value === "" || Number.isNaN(Number(value)) ? null : Number(value) })} /></label>
                  <label className="grid gap-1">Currency<input aria-label="Currency" className="field" maxLength={3} placeholder="INR" {...form.register("currency")} /></label>
                </div>
                {form.formState.errors.currency ? <p role="alert">{form.formState.errors.currency.message}</p> : null}
                <label className="grid gap-1">Google Play product ID<input aria-label="Google Play product ID" className="field" {...form.register("googlePlayProductId")} /></label>
              </>
            ) : null}
            {purchaseType === "Subscription" ? <label className="grid gap-1">Base plan ID<input aria-label="Base plan ID" className="field" {...form.register("googlePlayBasePlanId")} /></label> : null}
            <label className="grid gap-1">Validity days<input aria-label="Validity days" className="field" type="number" {...form.register("validityDays", { setValueAs: (value) => value === "" || Number.isNaN(Number(value)) ? null : Number(value) })} /></label>
          </section>
        ) : null}
        {initial ? null : (
          <label className="flex min-h-11 items-center gap-3">
            <input
              aria-label="Activate after create"
              checked={form.watch("activateNow")}
              onChange={(event) => form.setValue("activateNow", event.target.checked, { shouldDirty: true, shouldValidate: true })}
              type="checkbox"
            />
            Activate after create
          </label>
        )}
        {error ? <p role="alert">{error}</p> : null}
        <div className="mt-auto flex gap-3">
          <button className="min-h-11 rounded-full px-4" onClick={onCancel} type="button">Cancel</button>
          <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={pending} type="submit">{pending ? "Saving..." : initial ? "Save plan" : "Create plan"}</button>
        </div>
      </form>
    </div>
  );
}

const presetDurations = [
  { days: 30, label: "1 month" },
  { days: 90, label: "3 months" },
  { days: 180, label: "6 months" },
  { days: 365, label: "1 year" },
];

function durationChoices(days: number | null) {
  if (days != null && days > 0 && !presetDurations.some((choice) => choice.days === days)) {
    return [...presetDurations, { days, label: `${days} days` }];
  }
  return presetDurations;
}

function valuesFrom(plan: Plan | null): PlanFormValues {
  return {
    code: plan?.code ?? "",
    name: plan?.name ?? "",
    description: plan?.description ?? "",
    appliesTo: (plan?.appliesTo as PlanFormValues["appliesTo"]) ?? "Personal",
    sortOrder: plan?.sortOrder ?? 0,
    baseCapacity: plan?.baseCapacity ?? (plan?.appliesTo === "Business" ? 1 : 0),
    showInGrowFit: plan?.showInGrowFit ?? false,
    displayName: plan?.displayName ?? "",
    shortDescription: plan?.shortDescription ?? "",
    badgeText: plan?.badgeText ?? "",
    highlightRecommended: plan?.highlightRecommended ?? false,
    purchaseType: (plan?.purchaseType as PlanFormValues["purchaseType"]) ?? "Free",
    googlePlayProductId: plan?.googlePlayProductId ?? "",
    googlePlayBasePlanId: plan?.googlePlayBasePlanId ?? "",
    validityDays: plan?.validityDays ?? null,
    price: plan?.price ?? null,
    currency: plan?.currency ?? "INR",
    showOnWebsite: plan?.showOnWebsite ?? false,
    freeSelfService: plan?.freeSelfService ?? false,
    monthlyPrice: plan?.monthlyPrice ?? null,
    yearlyPrice: plan?.yearlyPrice ?? null,
    monthlyListPrice: plan?.monthlyListPrice ?? null,
    yearlyListPrice: plan?.yearlyListPrice ?? null,
    publicCurrency: plan?.publicCurrency ?? "INR",
    activateNow: true,
    features: plan?.featureCodes ?? [],
  };
}
