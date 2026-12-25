import { describe, expect, it } from "vitest";
import { emptyContactDraft, fullPhone, submitErrorMessage, validateContact, type ContactDraft } from "./contactEnquiries";

const valid: ContactDraft = {
  ...emptyContactDraft,
  fullName: "Ravi Kumar",
  email: "ravi@fitstudio.in",
  phone: "98765 43210",
  enquiryType: "ProductDemo",
  message: "We run three gyms and want a demo.",
  privacyConsent: true,
};

describe("contact enquiry form", () => {
  it("accepts a complete enquiry", () => {
    expect(validateContact(valid)).toEqual({});
    expect(fullPhone(valid)).toBe("+919876543210");
  });

  it("reports every required field", () => {
    expect(Object.keys(validateContact(emptyContactDraft)).sort()).toEqual(["email", "enquiryType", "fullName", "message", "phone", "privacyConsent"]);
  });

  it("rejects invalid email, phone, markup, and long messages", () => {
    expect(validateContact({ ...valid, email: "ravi@fit" }).email).toBeDefined();
    expect(validateContact({ ...valid, phone: "12" }).phone).toBeDefined();
    expect(validateContact({ ...valid, fullName: "<b>Ravi</b>" }).fullName).toBeDefined();
    expect(validateContact({ ...valid, message: "x".repeat(4001) }).message).toBeDefined();
    expect(validateContact({ ...valid, message: "http://a.co http://b.co http://c.co http://d.co here" }).message).toBeDefined();
  });

  it("never shows internal server errors", () => {
    expect(submitErrorMessage(500, "SqlException: timeout")).toBe("We could not send your enquiry right now. Please try again shortly.");
    expect(submitErrorMessage(429, null)).toContain("wait a few minutes");
    expect(submitErrorMessage(400, "Enter a valid business email address.")).toBe("Enter a valid business email address.");
  });
});
