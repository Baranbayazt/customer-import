import { session } from './auth';

export const API_BASE = '/api/v1';

interface ProblemDetails {
  code?: string;
  title?: string;
  detail?: string;
  missingColumns?: string[];
}

export class ApiError extends Error {
  readonly status: number;
  readonly code?: string;
  readonly detail?: string;
  readonly missingColumns: string[];

  /** status 0 means the request never got an HTTP response (offline, aborted proxy, DNS). */
  constructor(status: number, problem: ProblemDetails = {}) {
    super(problem.detail ?? problem.title ?? `HTTP ${status}`);
    this.name = 'ApiError';
    this.status = status;
    this.code = problem.code;
    this.detail = problem.detail;
    this.missingColumns = problem.missingColumns ?? [];
  }
}

function parseProblem(contentType: string | null, body: string): ProblemDetails {
  if (!contentType?.includes('json')) return {};
  try {
    return JSON.parse(body) as ProblemDetails;
  } catch {
    return {};
  }
}

export async function toApiError(response: Response): Promise<ApiError> {
  const body = await response.text();
  return new ApiError(response.status, parseProblem(response.headers.get('Content-Type'), body));
}

function onUnauthorized(status: number) {
  if (status === 401 && session.get()) session.end(true);
}

function authHeaders(init?: HeadersInit) {
  const headers = new Headers(init);
  const token = session.get()?.token;
  if (token) headers.set('Authorization', `Bearer ${token}`);
  return headers;
}

async function send(path: string, init: RequestInit = {}): Promise<Response> {
  let response: Response;
  try {
    response = await fetch(`${API_BASE}${path}`, { ...init, headers: authHeaders(init.headers) });
  } catch {
    throw new ApiError(0);
  }
  if (!response.ok) {
    onUnauthorized(response.status);
    throw await toApiError(response);
  }
  return response;
}

export async function api<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await send(path, init);
  return (await response.json()) as T;
}

export function postJson<T>(path: string, body: unknown): Promise<T> {
  return api<T>(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
}

interface UploadOptions {
  onProgress: (percent: number) => void;
  signal: AbortSignal;
}

/** XMLHttpRequest instead of fetch: fetch still has no upload progress events. */
export function uploadFile<T>(path: string, file: File, { onProgress, signal }: UploadOptions): Promise<T> {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open('POST', `${API_BASE}${path}`);
    authHeaders().forEach((value, key) => xhr.setRequestHeader(key, value));

    xhr.upload.onprogress = (event) => {
      if (event.lengthComputable) onProgress((event.loaded / event.total) * 100);
    };
    xhr.onload = () => {
      const body = xhr.responseText;
      if (xhr.status >= 200 && xhr.status < 300) {
        try {
          resolve(JSON.parse(body) as T);
        } catch {
          // A proxy that drops the body must not leave the upload card waiting forever.
          reject(new ApiError(xhr.status));
        }
        return;
      }
      onUnauthorized(xhr.status);
      reject(new ApiError(xhr.status, parseProblem(xhr.getResponseHeader('Content-Type'), body)));
    };
    xhr.onerror = () => reject(new ApiError(0));
    xhr.onabort = () => reject(new DOMException('Upload cancelled', 'AbortError'));
    signal.addEventListener('abort', () => xhr.abort(), { once: true });

    const form = new FormData();
    form.append('file', file);
    xhr.send(form);
  });
}

export function filenameFromDisposition(header: string | null, fallback: string): string {
  if (!header) return fallback;
  const encoded = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(header);
  if (encoded) {
    try {
      return decodeURIComponent(encoded[1].trim());
    } catch {
      // Malformed percent-encoding: fall through to the plain filename.
    }
  }
  const plain = /filename\s*=\s*"?([^";]+)"?/i.exec(header);
  return plain ? plain[1].trim() : fallback;
}

/** Downloads through fetch so the Authorization header is sent; a plain link could not carry it. */
export async function downloadFile(path: string, fallbackName: string): Promise<void> {
  const response = await send(path);
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filenameFromDisposition(response.headers.get('Content-Disposition'), fallbackName);
  // Firefox ignores clicks on detached links, and Safari reads the blob after click() returns, so the
  // link is attached for the click and the URL is revoked on a later tick.
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
