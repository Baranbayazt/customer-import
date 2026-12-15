import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Route, Routes, useLocation } from 'react-router';
import { formatDateTime } from '../../lib/format';
import { renderWithProviders } from '../../test/render';
import { ImportsTable } from './ImportsTable';
import type { ImportJob } from './types';

const base: ImportJob = {
  id: 'a',
  referenceNo: 'IMP-1',
  fileName: 'a.csv',
  status: 'Completed',
  totalRows: 2000,
  processedRows: 2000,
  successRows: 1500,
  invalidRows: 500,
  duplicateRows: 0,
  createdAt: '2026-11-29T10:00:00Z',
  startedAt: null,
  completedAt: null,
  uploadedBy: null,
};

function Where() {
  return <p data-testid="where">{useLocation().pathname}</p>;
}

describe('ImportsTable', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it('shows queue position, live progress and the final count by status', () => {
    renderWithProviders(
      <ImportsTable
        jobs={[
          { ...base, id: 'p', referenceNo: 'IMP-P', status: 'Pending' },
          { ...base, id: 'r', referenceNo: 'IMP-R', status: 'Processing', processedRows: 500 },
          base,
        ]}
      />,
    );

    expect(screen.getByText('Sırada')).toBeInTheDocument();
    expect(screen.getByRole('progressbar', { name: 'IMP-R ilerlemesi' })).toHaveAttribute('aria-valuenow', '25');
    expect(screen.getByText('1.500')).toBeInTheDocument();
  });

  it('opens the detail page when a row is clicked', async () => {
    const user = userEvent.setup();
    renderWithProviders(
      <Routes>
        <Route path="/" element={<ImportsTable jobs={[base]} />} />
        <Route path="*" element={<Where />} />
      </Routes>,
    );

    await user.click(screen.getByText('a.csv'));

    expect(screen.getByTestId('where')).toHaveTextContent('/imports/a');
  });

  it('shows who uploaded each file when the server tells (admins only)', () => {
    renderWithProviders(
      <ImportsTable
        jobs={[
          { ...base, id: 'x', uploadedBy: 'user1' },
          { ...base, id: 'y', referenceNo: 'IMP-2', uploadedBy: 'admin' },
        ]}
      />,
    );

    expect(screen.getByRole('columnheader', { name: 'Yükleyen' })).toBeInTheDocument();
    expect(screen.getByText('user1')).toBeInTheDocument();
    expect(screen.getByText('admin')).toBeInTheDocument();
  });

  it('has no uploader column when the server does not send one (operators)', () => {
    renderWithProviders(<ImportsTable jobs={[base]} />);

    expect(screen.queryByRole('columnheader', { name: 'Yükleyen' })).not.toBeInTheDocument();
  });

  it('shows start and end times and every counter of a finished job (US5)', () => {
    // Pin "now" near the job: past a week the created column falls back to the same absolute
    // format as the start column and the two cells would read alike.
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-11-29T12:00:00Z'));
    renderWithProviders(
      <ImportsTable
        jobs={[
          {
            ...base,
            startedAt: '2026-11-29T10:00:01Z',
            completedAt: '2026-11-29T10:05:00Z',
            successRows: 1500,
            invalidRows: 400,
            duplicateRows: 100,
          },
        ]}
      />,
    );

    expect(screen.getByRole('columnheader', { name: 'Başlangıç' })).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'Bitiş' })).toBeInTheDocument();
    expect(screen.getByText(formatDateTime('2026-11-29T10:00:01Z'))).toBeInTheDocument();
    expect(screen.getByText(formatDateTime('2026-11-29T10:05:00Z'))).toBeInTheDocument();
    expect(screen.getByText('400 hatalı · 100 mükerrer')).toBeInTheDocument();
  });

  it('marks times that have not happened yet with a dash', () => {
    renderWithProviders(<ImportsTable jobs={[{ ...base, status: 'Pending' }]} />);

    expect(screen.getAllByText('—')).toHaveLength(2);
  });

  it('keeps the layout with placeholder rows while loading', () => {
    renderWithProviders(<ImportsTable />);

    expect(screen.getByRole('table', { name: 'Aktarım geçmişi' })).toHaveAttribute('aria-busy', 'true');
  });
});
