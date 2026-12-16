export const captionLimit = 500;
export const commentLimit = 300;

const drafts = new Map<string, string>();

export function captionProblem(caption: string, required: boolean): 'empty' | 'long' | null {
  const text = caption.trim();
  if (text.length > captionLimit) {
    return 'long';
  }
  if (required && text.length === 0) {
    return 'empty';
  }
  return null;
}

export function canPublish(caption: string, attachment: 'none' | 'workout' | 'record' | 'achievement'): boolean {
  return captionProblem(caption, attachment === 'none') === null;
}

export function relativeTime(iso: string, now = Date.now()): string {
  const delta = Math.max(0, now - Date.parse(iso));
  const minutes = Math.floor(delta / 60000);
  if (Number.isNaN(minutes) || minutes < 1) {
    return 'Just now';
  }
  if (minutes < 60) {
    return `${minutes} min ago`;
  }
  const hours = Math.floor(minutes / 60);
  if (hours < 24) {
    return `${hours} hr ago`;
  }
  return `${Math.floor(hours / 24)} d ago`;
}

export function shareText(caption: string | null | undefined, title: string | null | undefined): string {
  return [caption?.trim(), title?.trim()].filter((part) => part).join('\n');
}

export function readDraft(key: string): string {
  return drafts.get(key) ?? '';
}

export function writeDraft(key: string, value: string): void {
  drafts.set(key, value);
}

export function clearDraft(key: string): void {
  drafts.delete(key);
}
