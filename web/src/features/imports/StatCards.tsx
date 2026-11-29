import { formatNumber } from '../../lib/format';
import type { ImportDetail } from './types';

const shareFormat = new Intl.NumberFormat('tr-TR', { style: 'percent', maximumFractionDigits: 1 });

export function StatCards({ job }: { job: ImportDetail }) {
  const share = (value: number) => (job.processedRows ? shareFormat.format(value / job.processedRows) : '—');
  const stats = [
    { key: 'total', label: 'Toplam', value: job.totalRows, note: 'satır' },
    { key: 'success', label: 'Başarılı', value: job.successRows, note: share(job.successRows) },
    { key: 'invalid', label: 'Hatalı', value: job.invalidRows, note: share(job.invalidRows) },
    { key: 'duplicate', label: 'Mükerrer', value: job.duplicateRows, note: share(job.duplicateRows) },
  ];

  return (
    <dl className="stat-grid">
      {stats.map((stat) => (
        <div key={stat.key} className={`stat stat--${stat.key}`}>
          <dt>{stat.label}</dt>
          <dd className="stat__value num">{formatNumber(stat.value)}</dd>
          <dd className="stat__note num">{stat.note}</dd>
        </div>
      ))}
    </dl>
  );
}
