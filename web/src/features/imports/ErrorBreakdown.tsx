import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatNumber } from '../../lib/format';
import { errorCodeLabel } from './errorLabels';
import { useImportSummary } from './useImport';

export function ErrorBreakdown({ importId }: { importId: string }) {
  const query = useImportSummary(importId);
  const rows = [...(query.data?.errorBreakdown ?? [])].sort((a, b) => b.count - a.count);
  const max = rows[0]?.count ?? 1;

  return (
    <Card className="section">
      <h2>Hata nedenleri</h2>
      {query.isPending ? (
        <div className="breakdown">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} height={20} />
          ))}
        </div>
      ) : query.isError ? (
        <Alert
          tone="danger"
          title="Hata dağılımı alınamadı."
          action={
            <Button size="sm" onClick={() => void query.refetch()}>
              Yeniden dene
            </Button>
          }
        />
      ) : (
        <ul className="breakdown">
          {rows.map(({ code, count }) => (
            <li key={code} className="breakdown__row">
              <span className="breakdown__label" title={code}>
                {errorCodeLabel(code)}
              </span>
              <span className="breakdown__track" aria-hidden="true">
                <span
                  className={`breakdown__bar${code.startsWith('DUPLICATE_') ? ' is-duplicate' : ''}`}
                  style={{ width: `${(count / max) * 100}%` }}
                />
              </span>
              <span className="breakdown__count num">{formatNumber(count)}</span>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
