"use client";

import type { UseFormReturn } from "react-hook-form";
import type { PlanFormValues } from "./PlanForm";

const money = { setValueAs: (value: unknown) => (value === "" || Number.isNaN(Number(value)) ? null : Number(value)) };

export function discountPercent(listPrice: number | null, price: number | null) {
  if (listPrice == null || price == null || price <= 0 || listPrice <= price) {
    return null;
  }
  return Math.round(((listPrice - price) / listPrice) * 100);
}

export function listPriceError(listPrice: number | null, price: number | null) {
  if (listPrice == null) {
    return null;
  }
  if (price == null || price <= 0) {
    return "Set the price customers pay before adding an actual price.";
  }
  return listPrice < price ? "The actual price cannot be lower than the price after discount." : null;
}

export function PlanPriceFields({ form }: { form: UseFormReturn<PlanFormValues> }) {
  return (
    <div className="grid gap-3">
      <p className="text-muted">Customers pay the price after discount. Add an actual price to show a struck-through price and the discount on the public plans.</p>
      <PeriodPrices form={form} label="Monthly" listField="monthlyListPrice" priceField="monthlyPrice" />
      <PeriodPrices form={form} label="Yearly" listField="yearlyListPrice" priceField="yearlyPrice" />
    </div>
  );
}

function PeriodPrices({
  form,
  label,
  listField,
  priceField,
}: {
  form: UseFormReturn<PlanFormValues>;
  label: string;
  listField: "monthlyListPrice" | "yearlyListPrice";
  priceField: "monthlyPrice" | "yearlyPrice";
}) {
  const listPrice = form.watch(listField);
  const price = form.watch(priceField);
  const percent = discountPercent(listPrice, price);
  const error = form.formState.errors[listField]?.message;
  return (
    <fieldset className="grid gap-2 rounded-2xl border border-line p-3">
      <legend className="px-1 font-medium">{label}</legend>
      <div className="grid grid-cols-2 gap-3">
        <label className="grid gap-1">Actual price
          <input aria-label={`${label} actual price`} className="field" inputMode="decimal" min={0} step="0.01" type="number" {...form.register(listField, money)} />
        </label>
        <label className="grid gap-1">Price after discount
          <input aria-label={`${label} price after discount`} className="field" inputMode="decimal" min={0} step="0.01" type="number" {...form.register(priceField, money)} />
        </label>
      </div>
      {error ? <p role="alert">{error}</p> : null}
      <p aria-live="polite" className="text-sm text-accent">
        {percent != null ? `${percent}% discount` : listPrice != null && price != null ? "No discount" : "No discount shown"}
      </p>
    </fieldset>
  );
}
