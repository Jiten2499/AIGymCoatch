import { passwordRules } from "../lib/passwordRules";

export function PasswordRequirements({ id, password, submitted = false }: { id: string; password: string; submitted?: boolean }) {
  return (
    <div className="rounded-xl border border-line p-3 text-sm" id={id}>
      <p className="font-medium">Your password must have:</p>
      <ul className="mt-2 grid gap-1">
        {passwordRules(password).map((rule) => (
          <li className={`flex items-start gap-2 ${rule.met ? "text-accent" : submitted ? "text-red-300" : "text-muted"}`} key={rule.key}>
            <span aria-hidden="true">{rule.met ? "✓" : "○"}</span>
            <span>{rule.label}<span className="sr-only">{rule.met ? " (met)" : " (not met)"}</span></span>
          </li>
        ))}
      </ul>
    </div>
  );
}

export function PasswordErrors({ errors }: { errors: string[] }) {
  if (errors.length === 0) {
    return null;
  }
  return (
    <div className="text-sm text-red-300" role="alert">
      <ul className="grid gap-1">
        {errors.map((error) => <li key={error}>{error}</li>)}
      </ul>
    </div>
  );
}
