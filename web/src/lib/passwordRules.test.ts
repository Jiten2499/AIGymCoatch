import { describe, expect, it } from "vitest";
import { validationMessage } from "./api";
import { newPasswordErrors, passwordErrors } from "./passwordRules";

describe("password rules", () => {
  it("accepts an eight-character password that meets every rule", () => {
    expect(passwordErrors("Abcde1!x")).toEqual([]);
    expect(newPasswordErrors("Abcde1!x", "Abcde1!x")).toEqual([]);
  });

  it("reports each failed requirement", () => {
    expect(passwordErrors("")).toEqual(["Enter a password."]);
    expect(passwordErrors("Abcd1!x")).toEqual(["Password must be at least 8 characters."]);
    expect(passwordErrors("abcdefgh")).toEqual([
      "Password must include an uppercase letter.",
      "Password must include a number.",
      "Password must include a special character.",
    ]);
  });

  it("requires a matching confirmation", () => {
    expect(newPasswordErrors("Abcde1!x", "")).toEqual(["Confirm your password."]);
    expect(newPasswordErrors("Abcde1!x", "Abcde1!y")).toEqual(["Passwords do not match."]);
  });

  it("combines server validation messages", () => {
    expect(validationMessage({ Email: ["Enter a valid email address."], Password: ["Enter a password.", "Enter a password."] }))
      .toBe("Enter a valid email address. Enter a password.");
    expect(validationMessage(undefined)).toBeNull();
  });
});
