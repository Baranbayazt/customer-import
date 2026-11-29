import { useEffect, useRef, useState, type DragEvent, type KeyboardEvent, type Ref } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { FileText, RotateCw, Upload } from 'lucide-react';
import { Link } from 'react-router';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { ProgressBar } from '../../components/ui/ProgressBar';
import type { ApiError } from '../../lib/api';
import { formatBytes, formatPercent } from '../../lib/format';
import { uploadErrorMessage } from './upload';
import { cancelUpload, dismissUpload, startUpload, useUploadState } from './uploadStore';
import './UploadCard.css';

export function UploadCard() {
  const state = useUploadState();
  const [dragging, setDragging] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);
  const resultRef = useRef<HTMLDivElement>(null);
  const queryClient = useQueryClient();

  // The result replaces the focused drop zone: move focus to it, so keyboard and screen reader users
  // land on the outcome instead of the page body.
  useEffect(() => {
    if (state.kind === 'accepted' || state.kind === 'failed') resultRef.current?.focus();
  }, [state.kind]);

  function start(file: File) {
    void startUpload(file, () => void queryClient.invalidateQueries({ queryKey: ['imports', 'list'] }));
  }

  function onDrop(event: DragEvent) {
    event.preventDefault();
    setDragging(false);
    const file = event.dataTransfer.files[0];
    if (file) start(file);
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
        <UploadProgress file={state.file} progress={state.progress} onCancel={cancelUpload} />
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
          if (file) start(file);
        }}
      />

      {state.kind === 'accepted' && (
        <Alert
          ref={resultRef}
          tabIndex={-1}
          tone="success"
          title={`${state.job.fileName} kuyruğa alındı.`}
          action={
            <Button size="sm" variant="ghost" onClick={dismissUpload}>
              Kapat
            </Button>
          }
        >
          <Link to={`/imports/${state.job.id}`}>
            <span className="mono">{state.job.referenceNo}</span> ayrıntısını aç
          </Link>
        </Alert>
      )}

      {state.kind === 'failed' && <UploadFailure ref={resultRef} state={state} onRetry={() => start(state.file)} />}
    </Card>
  );
}

function UploadProgress({ file, progress, onCancel }: { file: File; progress: number; onCancel: () => void }) {
  const sent = progress >= 100;
  return (
    <div className="upload-progress">
      <div className="upload-progress__row">
        <FileText className="upload-progress__icon" aria-hidden="true" />
        <div className="upload-progress__text">
          <p className="upload-progress__name">{file.name}</p>
          <p className="muted num">
            {formatBytes(file.size)} · {sent ? 'Sunucu dosyayı denetliyor…' : `${formatPercent(progress)} yüklendi`}
          </p>
        </div>
        {/* Once every byte is sent the server keeps the file, so cancelling here would only mislead. */}
        {!sent && (
          <Button size="sm" onClick={onCancel}>
            İptal
          </Button>
        )}
      </div>
      <ProgressBar value={sent ? null : progress} label="Yükleme ilerlemesi" />
    </div>
  );
}

function UploadFailure({
  state,
  onRetry,
  ref,
}: {
  state: { file: File; error: ApiError };
  onRetry: () => void;
  ref: Ref<HTMLDivElement>;
}) {
  const { message, items, retryable } = uploadErrorMessage(state.error);
  return (
    <Alert
      ref={ref}
      tabIndex={-1}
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
