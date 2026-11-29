import { CircleCheck, CircleX, Clock, Contrast, LoaderCircle, type LucideIcon } from 'lucide-react';
import type { Tone } from '../../components/ui/Badge';
import type { ImportStatus } from './types';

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
