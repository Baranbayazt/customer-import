import { Badge } from '../../components/ui/Badge';
import { STATUS_META } from './status';
import type { ImportStatus } from './types';

export function StatusBadge({ status }: { status: ImportStatus }) {
  const { label, tone, icon: Icon } = STATUS_META[status];
  return (
    <Badge tone={tone} icon={<Icon aria-hidden="true" className={status === 'Processing' ? 'spin' : undefined} />}>
      {label}
    </Badge>
  );
}
