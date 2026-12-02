/** Calendar-local date helpers. Avoid UTC midnight shifting DOB values. */

export function parseDateOnly(value: string): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
  if (!match) {
    return null;
  }
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const date = new Date(year, month - 1, day);
  if (date.getFullYear() !== year || date.getMonth() !== month - 1 || date.getDate() !== day) {
    return null;
  }
  return date;
}

export function formatDateOnly(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

export function displayDateOnly(value: string, locale: string): string {
  const date = parseDateOnly(value);
  if (!date) {
    return '';
  }
  return date.toLocaleDateString(locale, { day: 'numeric', month: 'short', year: 'numeric' });
}

export function earliestBirthDate(today = new Date()) {
  return new Date(today.getFullYear() - 120, today.getMonth(), today.getDate());
}

export function latestBirthDate(today = new Date()) {
  return new Date(today.getFullYear(), today.getMonth(), today.getDate());
}
