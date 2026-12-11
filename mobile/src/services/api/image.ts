import { apiClient } from './client';
import { toApiError } from './problem';

/**
 * Paths for axios must be relative to `apiRoot` (`…/api/v1`).
 * Backend media summaries already include `/api/v1/...`; strip that prefix so we do not request `/api/v1/api/v1/...`.
 */
export function toApiClientPath(path: string): string {
  const trimmed = path.trim();
  if (!trimmed) {
    return trimmed;
  }
  if (/^https?:\/\//i.test(trimmed)) {
    try {
      const url = new URL(trimmed);
      const pathname = url.pathname + url.search;
      return toApiClientPath(pathname);
    } catch {
      return trimmed;
    }
  }
  if (trimmed.startsWith('/api/v1/')) {
    return trimmed.slice('/api/v1'.length) || '/';
  }
  if (trimmed.startsWith('api/v1/')) {
    return `/${trimmed.slice('api/v1'.length)}`;
  }
  return trimmed.startsWith('/') ? trimmed : `/${trimmed}`;
}

export async function imageDataUri(path: string, signal?: AbortSignal): Promise<string | null> {
  try {
    const response = await apiClient.get<ArrayBuffer>(toApiClientPath(path), { responseType: 'arraybuffer', signal });
    const type = String(response.headers['content-type'] ?? 'image/jpeg').split(';')[0];
    const bytes = toBytes(response.data);
    if (bytes.length === 0 || !type.startsWith('image/')) {
      return null;
    }
    return `data:${type};base64,${encodeBase64(bytes)}`;
  } catch (error) {
    const apiError = toApiError(error);
    if (apiError.offline) {
      throw apiError;
    }
    return null;
  }
}

function toBytes(data: ArrayBuffer | Uint8Array | string): Uint8Array {
  if (typeof data === 'string') {
    const bytes = new Uint8Array(data.length);
    for (let index = 0; index < data.length; index += 1) {
      bytes[index] = data.charCodeAt(index) & 0xff;
    }
    return bytes;
  }
  return data instanceof Uint8Array ? data : new Uint8Array(data);
}

function encodeBase64(bytes: Uint8Array): string {
  let binary = '';
  const size = 0x8000;
  for (let index = 0; index < bytes.length; index += size) {
    binary += String.fromCharCode(...bytes.subarray(index, index + size));
  }
  return globalThis.btoa(binary);
}
