import { useSyncExternalStore } from 'react';
import { ApiError, uploadFile } from '../../lib/api';
import { session } from '../../lib/auth';
import type { AcceptedImport } from './types';
import { checkFile } from './upload';

export type UploadState =
  | { kind: 'idle' }
  | { kind: 'uploading'; file: File; progress: number }
  | { kind: 'accepted'; job: AcceptedImport }
  | { kind: 'failed'; file: File; error: ApiError };

/**
 * The upload lives outside the upload card: leaving the page must neither cancel it nor hide it.
 * Only "İptal" and an explicit logout stop it.
 */
let state: UploadState = { kind: 'idle' };
let controller: AbortController | null = null;
let owner: string | null = null;
const listeners = new Set<() => void>();

function set(next: UploadState) {
  state = next;
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function useUploadState() {
  return useSyncExternalStore(subscribe, () => state);
}

export async function startUpload(file: File, onAccepted: () => void) {
  const rejected = checkFile(file);
  if (rejected) {
    set({ kind: 'failed', file, error: rejected });
    return;
  }
  const current = new AbortController();
  controller = current;
  owner = session.get()?.username ?? null;
  set({ kind: 'uploading', file, progress: 0 });
  try {
    const job = await uploadFile<AcceptedImport>('/imports', file, {
      signal: current.signal,
      onProgress: (progress) => {
        if (controller === current) set({ kind: 'uploading', file, progress });
      },
    });
    if (controller !== current) return;
    set({ kind: 'accepted', job });
    onAccepted();
  } catch (error) {
    // A cancelled upload has already been given its final state by whoever cancelled it.
    if (current.signal.aborted || controller !== current) return;
    set(error instanceof ApiError ? { kind: 'failed', file, error } : { kind: 'idle' });
  } finally {
    if (controller === current) controller = null;
  }
}

export function cancelUpload() {
  const running = controller;
  controller = null;
  running?.abort();
  set({ kind: 'idle' });
}

export function dismissUpload() {
  set({ kind: 'idle' });
}

session.subscribe(() => {
  const signedIn = session.get();
  if (!signedIn) {
    if (session.isLoggedOut()) {
      cancelUpload();
    } else if (state.kind === 'uploading') {
      // The session expired mid-upload: stop it and keep a visible reason for when the user is back.
      const { file } = state;
      const running = controller;
      controller = null;
      running?.abort();
      set({ kind: 'failed', file, error: new ApiError(401) });
    }
  } else if (owner && signedIn.username !== owner) {
    // Someone else signed in: the previous user's upload state is not theirs to see.
    owner = null;
    set({ kind: 'idle' });
  }
});
