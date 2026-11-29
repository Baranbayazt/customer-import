import { ArrowLeft, CircleCheck, SearchX } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { EmptyState } from '../../components/ui/EmptyState';
import { ProgressBar } from '../../components/ui/ProgressBar';
import { Skeleton } from '../../components/ui/Skeleton';
import { ApiError } from '../../lib/api';
import { formatBytes, formatDateTime, formatDuration, formatNumber, formatPercent } from '../../lib/format';
import { ErrorBreakdown } from './ErrorBreakdown';
import { ErrorTable } from './ErrorTable';
import { StatCards } from './StatCards';
import { STATUS_META, isActive } from './status';
import { StatusBadge } from './StatusBadge';
import type { ImportDetail } from './types';
import { useImport } from './useImport';
import './ImportDetailPage.css';

export function ImportDetailPage() {
  const { id = '' } = useParams();
  const query = useImport(id);

  if (query.isPending) return <DetailSkeleton />;

  if (query.isError) {
    if (query.error instanceof ApiError && query.error.status === 404) {
      return (
        <Card>
          <EmptyState icon={<SearchX />} title="Aktarım bulunamadı">
            Bağlantı hatalı olabilir ya da bu aktarım size ait değil.
            <div>
              <Link to="/" className="button button--secondary button--sm">
                Aktarımlara dön
              </Link>
            </div>
          </EmptyState>
        </Card>
      );
    }
    return (
      <Alert
        tone="danger"
        title="Aktarım bilgisi alınamadı."
        action={
          <Button size="sm" onClick={() => void query.refetch()}>
            Yeniden dene
          </Button>
        }
      />
    );
  }

  const job = query.data;
  const finished = !isActive(job.status);
  const errorCount = job.invalidRows + job.duplicateRows;

  return (
    <div className="stack">
      <DetailHeader job={job} />

      {job.status === 'Failed' && (
        <Alert tone="danger" title="Aktarım yarıda kaldı.">
          {job.failureReason ?? 'İşlem beklenmeyen bir nedenle durdu.'}
        </Alert>
      )}

      <Card className="detail-progress">
        <JobProgress job={job} />
        <StatCards job={job} />
      </Card>

      {finished && errorCount > 0 && (
        <>
          <ErrorBreakdown importId={job.id} />
          <ErrorTable job={job} />
        </>
      )}

      {job.status === 'Completed' && errorCount === 0 && (
        <Card>
          <EmptyState tone="success" icon={<CircleCheck />} title="Bu dosyada hatalı kayıt yok">
            {formatNumber(job.successRows)} kaydın tamamı aktarıldı.
          </EmptyState>
        </Card>
      )}

      {!finished && (
        <p className="muted detail-note">Hata nedenleri ve hatalı kayıtlar işlem bitince burada listelenir.</p>
      )}
    </div>
  );
}

function DetailHeader({ job }: { job: ImportDetail }) {
  const end = job.completedAt ? new Date(job.completedAt) : new Date();
  const elapsed = job.startedAt ? (end.getTime() - new Date(job.startedAt).getTime()) / 1000 : null;

  return (
    <header className="detail-header">
      <Link to="/" className="back-link">
        <ArrowLeft aria-hidden="true" />
        Aktarımlar
      </Link>
      <div className="detail-header__title">
        <h1 className="mono">{job.referenceNo}</h1>
        <StatusBadge status={job.status} />
      </div>
      <p className="detail-header__meta muted">
        <span className="detail-header__file" title={job.fileName}>
          {job.fileName}
        </span>
        <span>{formatBytes(job.fileSizeBytes)}</span>
        <time dateTime={job.createdAt}>{formatDateTime(job.createdAt)}</time>
        {elapsed !== null && <span className="num">{formatDuration(elapsed)}</span>}
      </p>
    </header>
  );
}

function JobProgress({ job }: { job: ImportDetail }) {
  const pending = job.status === 'Pending';
  const { tone } = STATUS_META[job.status];
  // The server reports 100 for every final state; a failed job should show how far it really got.
  const percent = job.totalRows ? (job.processedRows / job.totalRows) * 100 : job.progressPercent;

  return (
    <div className="job-progress">
      <div className="job-progress__labels">
        <span className="num">
          {pending ? (
            'Sırada, işlem birazdan başlayacak'
          ) : (
            <>
              <strong>{formatNumber(job.processedRows)}</strong>
              <span className="muted"> / {formatNumber(job.totalRows)} satır işlendi</span>
            </>
          )}
        </span>
        {!pending && <span className="job-progress__percent num">{formatPercent(percent)}</span>}
      </div>
      <ProgressBar
        value={pending ? null : percent}
        tone={tone === 'neutral' ? 'accent' : tone}
        label="Aktarım ilerlemesi"
      />
    </div>
  );
}

function DetailSkeleton() {
  return (
    <div className="stack" aria-busy="true" aria-label="Yükleniyor">
      <div className="detail-header">
        <Skeleton width={90} />
        <Skeleton width={260} height={28} />
        <Skeleton width={320} />
      </div>
      <Card className="detail-progress">
        <Skeleton height={8} />
        <div className="stat-grid">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} height={76} />
          ))}
        </div>
      </Card>
    </div>
  );
}
