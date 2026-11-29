import { useState } from 'react';
import { Download } from 'lucide-react';
import { Alert } from '../../components/ui/Alert';
import { Badge } from '../../components/ui/Badge';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { Skeleton } from '../../components/ui/Skeleton';
import { Table } from '../../components/ui/Table';
import { downloadFile } from '../../lib/api';
import { formatNumber } from '../../lib/format';
import { errorTypeLabel } from './errorLabels';
import type { ErrorType, ImportDetail } from './types';
import { useImportErrors } from './useImportErrors';

const FILTERS: { value: ErrorType | null; label: string }[] = [
  { value: null, label: 'Tümü' },
  { value: 'Validation', label: 'Doğrulama' },
  { value: 'Duplicate', label: 'Mükerrer' },
];

export function ErrorTable({ job }: { job: ImportDetail }) {
  const [errorType, setErrorType] = useState<ErrorType | null>(null);
  const [expanded, setExpanded] = useState<ReadonlySet<number>>(new Set());
  const query = useImportErrors(job.id, errorType);
  const rows = query.data?.pages.flatMap((page) => page.items) ?? [];
  const total =
    errorType === 'Validation' ? job.invalidRows : errorType === 'Duplicate' ? job.duplicateRows : job.invalidRows + job.duplicateRows;

  function toggle(rowNumber: number) {
    setExpanded((current) => {
      const next = new Set(current);
      if (!next.delete(rowNumber)) next.add(rowNumber);
      return next;
    });
  }

  return (
    <Card className="section section--flush">
      <div className="error-toolbar">
        <h2>Hatalı kayıtlar</h2>
        <div className="segmented" role="group" aria-label="Hata türü">
          {FILTERS.map((filter) => (
            <button
              key={filter.label}
              type="button"
              aria-pressed={errorType === filter.value}
              onClick={() => setErrorType(filter.value)}
            >
              {filter.label}
            </button>
          ))}
        </div>
        <DownloadButton job={job} />
      </div>

      {query.isError && rows.length === 0 ? (
        <div className="card-body">
          <Alert
            tone="danger"
            title="Hatalı kayıtlar alınamadı."
            action={
              <Button size="sm" onClick={() => void query.refetch()}>
                Yeniden dene
              </Button>
            }
          />
        </div>
      ) : !query.isPending && rows.length === 0 ? (
        <p className="error-empty muted">Bu türde hatalı kayıt yok.</p>
      ) : (
        <Table className="error-table" aria-label="Hatalı kayıtlar" aria-busy={query.isPending}>
          <thead>
            <tr>
              <th className="is-numeric">Satır</th>
              <th>Tür</th>
              <th>Neden</th>
              <th>Ham satır</th>
            </tr>
          </thead>
          <tbody>
            {query.isPending
              ? Array.from({ length: 5 }, (_, index) => (
                  <tr key={index}>
                    <td><Skeleton width={48} /></td>
                    <td><Skeleton width={72} height={22} /></td>
                    <td><Skeleton width={240} /></td>
                    <td><Skeleton width={260} /></td>
                  </tr>
                ))
              : rows.map((row) => (
                  <tr key={row.rowNumber}>
                    <td className="is-numeric">{formatNumber(row.rowNumber)}</td>
                    <td>
                      <Badge tone={row.errorType === 'Duplicate' ? 'warning' : 'danger'}>{errorTypeLabel(row.errorType)}</Badge>
                    </td>
                    <td className="error-table__reason">{row.errorMessage}</td>
                    <td>
                      <button
                        type="button"
                        className="raw-line mono"
                        aria-expanded={expanded.has(row.rowNumber)}
                        title={expanded.has(row.rowNumber) ? 'Daralt' : 'Tamamını göster'}
                        onClick={() => toggle(row.rowNumber)}
                      >
                        {row.rawLine}
                      </button>
                    </td>
                  </tr>
                ))}
          </tbody>
        </Table>
      )}

      {query.isFetchNextPageError && (
        <div className="card-body">
          <Alert tone="danger" title="Sonraki kayıtlar alınamadı. Yeniden denemek için “Daha fazla yükle”ye basın." />
        </div>
      )}

      {rows.length > 0 && (
        <div className="error-footer">
          <span className="muted num">
            {formatNumber(rows.length)} / {formatNumber(total)} kayıt gösteriliyor
          </span>
          {query.hasNextPage && (
            <Button size="sm" disabled={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
              {query.isFetchingNextPage ? 'Yükleniyor…' : 'Daha fazla yükle'}
            </Button>
          )}
        </div>
      )}
    </Card>
  );
}

function DownloadButton({ job }: { job: ImportDetail }) {
  const [state, setState] = useState<'idle' | 'busy' | 'failed'>('idle');

  async function download() {
    setState('busy');
    try {
      await downloadFile(`/imports/${encodeURIComponent(job.id)}/errors/export`, `${job.referenceNo}-hatalar.csv`);
      setState('idle');
    } catch {
      setState('failed');
    }
  }

  return (
    <div className="download">
      {state === 'failed' && (
        <span className="download__error" role="alert">
          İndirilemedi
        </span>
      )}
      <Button size="sm" disabled={state === 'busy'} onClick={() => void download()}>
        <Download aria-hidden="true" />
        {state === 'busy' ? 'Hazırlanıyor…' : 'CSV indir'}
      </Button>
    </div>
  );
}
