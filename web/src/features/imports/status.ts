import { CircleCheck, CircleX, Clock, Contrast, LoaderCircle, type LucideIcon } from 'lucide-react';
import type { Tone } from '../../components/ui/Badge';
import type { ImportDetail, ImportStatus } from './types';

export const STATUS_META: Record<ImportStatus, { label: string; tone: Tone; icon: LucideIcon }> = {
  Pending: { label: 'Bekliyor', tone: 'neutral', icon: Clock },
  Processing: { label: 'İşleniyor', tone: 'accent', icon: LoaderCircle },
  Completed: { label: 'Tamamlandı', tone: 'success', icon: CircleCheck },
  PartiallyCompleted: { label: 'Kısmen tamamlandı', tone: 'warning', icon: Contrast },
  Failed: { label: 'Başarısız', tone: 'danger', icon: CircleX },
};

export const STATUSES = Object.keys(STATUS_META) as ImportStatus[];

export const isActive = (status: ImportStatus) => status === 'Pending' || status === 'Processing';

/** Shared by list and detail: poll every 2 s while work is in flight, otherwise stay quiet. */
export const POLL_INTERVAL_MS = 2000;

export interface FailureNotice {
  tone: 'info' | 'danger';
  title: string;
  text: string;
}

/**
 * A job can stop early (unclosed quote, unreadable file) and still keep the rows it imported, so a
 * reason is shown for any status, not only Failed. A Failed job that read the whole file was not
 * interrupted: none of its rows could be imported.
 */
export function failureNotice(job: ImportDetail): FailureNotice | null {
  if (job.status === 'Failed') {
    const readWholeFile = job.totalRows > 0 && job.processedRows >= job.totalRows;
    return {
      tone: 'danger',
      title: readWholeFile ? 'Hiçbir satır aktarılamadı.' : 'Aktarım yarıda kaldı.',
      text: job.failureReason ?? 'İşlem beklenmeyen bir nedenle durdu.',
    };
  }
  return job.failureReason ? { tone: 'info', title: 'Dosyanın tamamı işlenmedi.', text: job.failureReason } : null;
}
