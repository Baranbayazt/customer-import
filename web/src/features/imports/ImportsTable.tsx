import { Link, useNavigate } from 'react-router';
import { ProgressBar } from '../../components/ui/ProgressBar';
import { Skeleton } from '../../components/ui/Skeleton';
import { Table } from '../../components/ui/Table';
import { formatDateTime, formatNumber, formatPercent, formatRelative } from '../../lib/format';
import { StatusBadge } from './StatusBadge';
import type { ImportJob } from './types';

/**
 * `jobs` undefined means the first load: skeleton rows keep the layout from jumping. `stale` marks rows
 * kept from the previous filter or page while the new ones load, so they are not read as the result.
 */
export function ImportsTable({ jobs, stale = false }: { jobs?: ImportJob[]; stale?: boolean }) {
  const navigate = useNavigate();
  // The server names uploaders to admins only, so the column follows the data, not a role check here.
  const showUploader = jobs?.some((job) => job.uploadedBy) ?? false;

  return (
    <Table className={`imports-table${stale ? ' is-stale' : ''}`} aria-label="Aktarım geçmişi" aria-busy={!jobs || stale}>
      <thead>
        <tr>
          <th>İşlem no</th>
          <th>Dosya</th>
          {showUploader && <th>Yükleyen</th>}
          <th>Yüklenme</th>
          <th>Başlangıç</th>
          <th>Bitiş</th>
          <th>Durum</th>
          <th className="is-numeric">İlerleme</th>
        </tr>
      </thead>
      <tbody>
        {jobs
          ? jobs.map((job) => (
              <tr key={job.id} className="is-clickable" onClick={() => navigate(`/imports/${job.id}`)}>
                <td>
                  <Link to={`/imports/${job.id}`} className="mono" onClick={(event) => event.stopPropagation()}>
                    {job.referenceNo}
                  </Link>
                </td>
                <td className="imports-table__file" title={job.fileName}>
                  {job.fileName}
                </td>
                {showUploader && <td className="nowrap">{job.uploadedBy}</td>}
                <td className="muted nowrap">
                  <time dateTime={job.createdAt} title={formatDateTime(job.createdAt)}>
                    {formatRelative(job.createdAt)}
                  </time>
                </td>
                <td className="muted nowrap">
                  <Timestamp iso={job.startedAt} />
                </td>
                <td className="muted nowrap">
                  <Timestamp iso={job.completedAt} />
                </td>
                <td>
                  <StatusBadge status={job.status} />
                </td>
                <td className="is-numeric">
                  <JobProgress job={job} />
                </td>
              </tr>
            ))
          : Array.from({ length: 4 }, (_, index) => (
              <tr key={index}>
                <td><Skeleton width={150} /></td>
                <td><Skeleton width={120} /></td>
                <td><Skeleton width={70} /></td>
                <td><Skeleton width={110} /></td>
                <td><Skeleton width={110} /></td>
                <td><Skeleton width={90} height={22} /></td>
                <td><Skeleton width={110} /></td>
              </tr>
            ))}
      </tbody>
    </Table>
  );
}

function JobProgress({ job }: { job: ImportJob }) {
  if (job.status === 'Pending') return <span className="muted">Sırada</span>;
  if (job.status === 'Processing') {
    const percent = job.totalRows ? (job.processedRows / job.totalRows) * 100 : 0;
    return (
      <span className="inline-progress">
        <ProgressBar value={percent} size="sm" label={`${job.referenceNo} ilerlemesi`} />
        <span>{formatPercent(percent)}</span>
      </span>
    );
  }
  const problems = [
    job.invalidRows > 0 && `${formatNumber(job.invalidRows)} hatalı`,
    job.duplicateRows > 0 && `${formatNumber(job.duplicateRows)} mükerrer`,
  ].filter(Boolean);
  return (
    <span className="final-count">
      <span>
        {formatNumber(job.successRows)}
        <span className="muted"> / {formatNumber(job.totalRows)}</span>
      </span>
      {problems.length > 0 && <span className="final-count__problems muted">{problems.join(' · ')}</span>}
    </span>
  );
}

function Timestamp({ iso }: { iso: string | null }) {
  return iso ? <time dateTime={iso}>{formatDateTime(iso)}</time> : <>—</>;
}
