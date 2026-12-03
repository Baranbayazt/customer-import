import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithProviders } from '../../test/render';
import { ErrorTable } from './ErrorTable';
import type { ImportDetail } from './types';

const job: ImportDetail = {
  id: 'j1',
  referenceNo: 'IMP-1',
  fileName: 'a.csv',
  fileSizeBytes: 10,
  status: 'PartiallyCompleted',
  totalRows: 300,
  processedRows: 300,
  successRows: 100,
  invalidRows: 200,
  duplicateRows: 0,
  progressPercent: 100,
  createdAt: '2026-11-29T10:00:00Z',
  startedAt: null,
  completedAt: null,
  failureReason: null,
  uploadedBy: null,
};

describe('ErrorTable', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => vi.unstubAllGlobals());

  it('says so when loading more rows fails', async () => {
    const items = Array.from({ length: 100 }, (_, i) => ({
      rowNumber: i + 2,
      errorType: 'Validation',
      errorCodes: ['INVALID_EMAIL'],
      errorMessage: 'E-posta adresi geçersiz.',
      rawLine: 'x',
    }));
    fetchMock
      .mockResolvedValueOnce(Response.json({ items, nextAfterRow: 101, hasMore: true }))
      .mockResolvedValue(new Response('{}', { status: 500, headers: { 'Content-Type': 'application/problem+json' } }));
    const user = userEvent.setup();
    renderWithProviders(<ErrorTable job={job} />);

    await user.click(await screen.findByRole('button', { name: /Daha fazla/ }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Sonraki kayıtlar alınamadı');
  });
});
