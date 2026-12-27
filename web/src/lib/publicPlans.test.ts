import { describe, expect, it } from "vitest";
import { defaultPeriod, discountPercent, offeredPeriod, periodOffer, priceLabel, signupHref, type PublicPlan } from "./publicPlans";

const free: PublicPlan = {
  id: "free",
  name: "Business Free",
  description: null,
  seats: 0,
  validityDays: null,
  duration: null,
  recommended: false,
  badgeText: null,
  features: ["Chat"],
  availability: "Free",
  currency: null,
  monthlyPrice: null,
  yearlyPrice: null,
  periods: ["Free"],
};

const paid: PublicPlan = {
  ...free,
  id: "pro",
  name: "Pro",
  availability: "Available",
  currency: "INR",
  monthlyPrice: 999,
  yearlyPrice: 9990,
  periods: ["Monthly", "Yearly"],
};

describe("public business plans", () => {
  it("sends a free plan to signup without a paid period", () => {
    expect(offeredPeriod(free, "Monthly")).toBe("Free");
    expect(priceLabel(free, "Yearly")).toBe("Free");
    expect(signupHref(free, "Monthly")).toBe("/signup?plan=free&period=Free");
  });

  it("switches paid plans between monthly and yearly prices", () => {
    expect(signupHref(paid, "Monthly")).toBe("/signup?plan=pro&period=Monthly");
    expect(signupHref(paid, "Yearly")).toBe("/signup?plan=pro&period=Yearly");
    expect(priceLabel(paid, "Monthly")).toContain("999");
    expect(priceLabel(paid, "Monthly")).toContain("/ month");
    expect(priceLabel(paid, "Yearly")).toContain("832.50");
    expect(priceLabel(paid, "Yearly")).toContain("/ month");
  });

  it("uses each plan's fixed term and keeps yearly-only plans available", () => {
    expect(defaultPeriod(paid)).toBe("Monthly");
    expect(defaultPeriod({ ...paid, periods: ["Yearly"] })).toBe("Yearly");
    expect(signupHref(free, defaultPeriod(free))).toBe("/signup?plan=free&period=Free");
  });

  it("shows only the monthly amount for a longer term", () => {
    const quarter = { ...paid, monthlyPrice: 199, termMonths: 3, termPrice: 597, periods: ["Monthly"] };
    expect(priceLabel(quarter, "Monthly")).toContain("199");
    expect(priceLabel(quarter, "Monthly")).toContain("/ month");
    expect(priceLabel(quarter, "Monthly")).not.toContain("597");
    expect(priceLabel({ ...quarter, termMonths: 12, termPrice: 2388 }, "Monthly")).toContain("/ month");
  });

  it("calculates the discount from the actual price and the price customers pay", () => {
    expect(discountPercent(199, 149)).toBe(25);
    expect(discountPercent(999, 832.5)).toBe(17);
    expect(discountPercent(149, 149)).toBeNull();
    expect(discountPercent(null, 149)).toBeNull();
    expect(discountPercent(199, 0)).toBeNull();
  });

  it("scales the actual monthly price to the plan term", () => {
    const quarter = { ...paid, monthlyPrice: 149, monthlyListPrice: 199, termMonths: 3, termPrice: 447, periods: ["Monthly"] };
    expect(periodOffer(quarter, "Monthly")).toEqual({ price: 447, listPrice: 597, percent: 25 });
    expect(periodOffer({ ...paid, yearlyListPrice: 11988 }, "Yearly")).toEqual({ price: 9990, listPrice: 11988, percent: 17 });
    expect(periodOffer(paid, "Monthly").percent).toBeNull();
  });

  it("does not start signup for contact sales", () => {
    const contact = { ...free, availability: "ContactSales", periods: [] };
    expect(signupHref(contact, "Monthly")).toBeNull();
    expect(priceLabel(contact, "Monthly")).toBe("Contact sales");
  });
});
