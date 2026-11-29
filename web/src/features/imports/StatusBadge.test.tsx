import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { StatusBadge } from './StatusBadge';
import { isActive } from './status';
import type { ImportStatus } from './types';

describe('StatusBadge', () => {
  it.each<[ImportStatus, string, string]>([
    ['Pending', 'Bekliyor', 'neutral'],
    ['Processing', 'İşleniyor', 'accent'],
    ['Completed', 'Tamamlandı', 'success'],
    ['PartiallyCompleted', 'Kısmen tamamlandı', 'warning'],
    ['Failed', 'Başarısız', 'danger'],
  ])('%s shows "%s" with the %s tone and an icon', (status, text, tone) => {
    render(<StatusBadge status={status} />);
    const badge = screen.getByText(text).closest('.badge');
    expect(badge).toHaveClass(`badge--${tone}`);
    expect(badge?.querySelector('svg')).not.toBeNull();
  });

  it('treats only Pending and Processing as active', () => {
    expect(['Pending', 'Processing', 'Completed', 'PartiallyCompleted', 'Failed'].filter((s) => isActive(s as ImportStatus))).toEqual([
      'Pending',
      'Processing',
    ]);
  });
});
