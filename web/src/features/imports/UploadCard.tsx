import { useRef, useState, type DragEvent, type KeyboardEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { FileText, RotateCw, Upload } from 'lucide-react';
import { Link } from 'react-router';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { ProgressBar } from '../../components/ui/ProgressBar';
import { ApiError, uploadFile } from '../../lib/api';
import { formatBytes, formatPercent } from '../../lib/format';
import type { AcceptedImport } from './types';
import { checkFile, uploadErrorMessage } from './upload';
import './UploadCard.css';

type UploadState =
  | { kind: 'idle' }
  | { kind: 'uploading'; file: File; progress: number }
  | { kind: 'accepted'; job: AcceptedImport }
  | { kind: 'failed'; file: File; error: ApiError };

export function UploadCard() {
  const [state, setState] = useState<UploadState>({ kind: 'idle' });
  const [dragging, setDragging] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);
  const abortRef = useRef<AbortController | null>(null);
  const queryClient = useQueryClient();

  // No abort on unmount: leaving the page must not silently cancel an upload. The request finishes in
  // the background and the history list is refreshed when it does; only "İptal" cancels it.

  async function start(file: File) {
    const rejected = checkFile(file);
    if (rejected) {
      setState({ kind: 'failed', file, error: rejected });
      return;
    }
    const controller = new AbortController();
    abortRef.current = controller;
    setState({ kind: 'uploading', file, progress: 0 });
    try {
      const job = await uploadFile<AcceptedImport>('/imports', file, {
        signal: controller.signal,
        onProgress: (progress) => setState({ kind: 'uploading', file, progress }),
      });
      setState({ kind: 'accepted', job });
      void queryClient.invalidateQueries({ queryKey: ['imports', 'list'] });
    } catch (error) {
      setState(error instanceof ApiError ? { kind: 'failed', file, error } : { kind: 'idle' });
    }
  }

  function onDrop(event: DragEvent) {
    event.preventDefault();
    setDragging(false);
    const file = event.dataTransfer.files[0];
    if (file) void start(file);
  }

  function onKeyDown(event: KeyboardEvent) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      inputRef.current?.click();
    }
  }

  return (
    <Card className="upload">
      {state.kind === 'uploading' ? (
        <UploadProgress file={state.file} progress={state.progress} onCancel={() => abortRef.current?.abort()} />
      ) : (
        <div
          className={`dropzone${dragging ? ' is-dragging' : ''}`}
          role="button"
          tabIndex={0}
          aria-describedby="upload-hint"
          onClick={() => inputRef.current?.click()}
          onKeyDown={onKeyDown}
          onDragOver={(event) => {
            event.preventDefault();
            setDragging(true);
          }}
          onDragLeave={(event) => {
            if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setDragging(false);
          }}
          onDrop={onDrop}
        >
          <span className="dropzone__icon" aria-hidden="true">
            <Upload />
          </span>
          <p className="dropzone__title">
            CSV dosyasını buraya sürükleyin ya da <span className="dropzone__link">dosya seçin</span>
          </p>
          <p id="upload-hint" className="dropzone__hint">
            En fazla 1.000.000 satır · 300 MB · UTF-8
          </p>
        </div>
      )}

      <input
        ref={inputRef}
        type="file"
        accept=".csv,text/csv"
        className="visually-hidden"
        tabIndex={-1}
        aria-label="CSV dosyası seç"
        onChange={(event) => {
          const file = event.target.files?.[0];
          event.target.value = '';
          if (file) void start(file);
        }}
      />

      {state.kind === 'accepted' && (
        <Alert
          tone="success"
          title={`${state.job.fileName} kuyruğa alındı.`}
          action={
            <Button size="sm" variant="ghost" onClick={() => setState({ kind: 'idle' })}>
              Kapat
            </Button>
          }
        >
          <Link to={`/imports/${state.job.id}`}>
            <span className="mono">{state.job.referenceNo}</span> ayrıntısını aç
          </Link>
        </Alert>
      )}

      {state.kind === 'failed' && <UploadFailure state={state} onRetry={() => void start(state.file)} />}
    </Card>
  );
}

function UploadProgress({ file, progress, onCancel }: { file: File; progress: number; onCancel: () => void }) {
  const sent = progress >= 100;
  return (
    <div className="upload-progress" aria-live="polite">
      <div className="upload-progress__row">
        <FileText className="upload-progress__icon" aria-hidden="true" />
        <div className="upload-progress__text">
          <p className="upload-progress__name">{file.name}</p>
          <p className="muted num">
            {formatBytes(file.size)} · {sent ? 'Sunucu dosyayı denetliyor…' : `${formatPercent(progress)} yüklendi`}
          </p>
        </div>
        <Button size="sm" onClick={onCancel}>
          İptal
        </Button>
      </div>
      <ProgressBar value={sent ? null : progress} label="Yükleme ilerlemesi" />
    </div>
  );
}

function UploadFailure({ state, onRetry }: { state: { file: File; error: ApiError }; onRetry: () => void }) {
  const { message, items, retryable } = uploadErrorMessage(state.error);
  return (
    <Alert
      tone="danger"
      title={message}
      action={
        retryable && (
          <Button size="sm" onClick={onRetry}>
            <RotateCw aria-hidden="true" />
            Yeniden dene
          </Button>
        )
      }
    >
      {items && items.length > 0 && (
        <ul className="upload-columns">
          {items.map((column) => (
            <li key={column} className="mono">
              {column}
            </li>
          ))}
        </ul>
      )}
      <p className="muted upload-file">{state.file.name}</p>
    </Alert>
  );
}
