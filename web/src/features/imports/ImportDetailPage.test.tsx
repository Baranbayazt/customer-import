import { screen, within } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Route, Routes } from 'react-router';
import { formatDateTime } from '../../lib/format';
import { createTestClient, renderWithProviders } from '../../test/render';
import { ImportDetailPage } from './ImportDetailPage';
import type { ImportDetail } from './types';

const job = (patch: Partial<ImportDetail> = {}): ImportDetail => ({
  id: 'j1',
  referenceNo: 'IMP-20261129-000001',
  fileName: 'kasim.csv',
  fileSizeBytes: 2048,
  status: 'PartiallyCompleted',
  totalRows: 2000,
  processedRows: 2000,
  successRows: 1725,
  invalidRows: 186,
  duplicateRows: 89,
  progressPercent: 100,
  createdAt: '2026-11-29T10:00:00Z',
  startedAt: '2026-11-29T10:00:01Z',
  completedAt: '2026-11-29T10:00:03Z',
  failureReason: null,
  uploadedBy: null,
  ...patch,
});

function problem(status: number) {
  return new Response(JSON.stringify({ status }), { status, headers: { 'Content-Type': 'application/problem+json' } });
}

describe('ImportDetailPage', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => vi.unstubAllGlobals());

  function serve(detail: ImportDetail | number) {
    fetchMock.mockImplementation(async (input) => {
      const url = String(input);
      if (url.includes('/summary')) {
        return Response.json({
          status: 'PartiallyCompleted',
          durationSeconds: 2,
          rowsPerSecond: 1000,
          errorBreakdown: [
            { code: 'INVALID_EMAIL', count: 40 },
            { code: 'DUPLICATE_NATIONAL_ID_IN_FILE', count: 89 },
          ],
        });
      }
      if (url.includes('/errors')) return Response.json({ items: [], nextAfterRow: null, hasMore: false });
      return typeof detail === 'number' ? problem(detail) : Response.json(detail);
    });
  }

  function open() {
    renderWithProviders(
      <Routes>
        <Route path="/imports/:id" element={<ImportDetailPage />} />
      </Routes>,
      undefined,
      ['/imports/j1'],
    );
  }

  it('shows the counters in Turkish number format and the error reasons, largest first', async () => {
    serve(job());
    open();

    expect(await screen.findByText('IMP-20261129-000001')).toBeInTheDocument();
    expect(screen.getAllByText('2.000').length).toBeGreaterThan(0);
    expect(screen.getByText('1.725')).toBeInTheDocument();
    const reasons = await screen.findAllByRole('listitem');
    expect(within(reasons[0]).getByText('89')).toBeInTheDocument();
    expect(within(reasons[1]).getByText('40')).toBeInTheDocument();
  });

  it('shows when the job started and ended and how fast it ran (FR-017, FR-023)', async () => {
    serve(job({ startedAt: '2026-11-29T10:00:01Z', completedAt: '2026-11-29T10:05:00Z' }));
    open();

    expect(await screen.findByText('1.000 satır/sn')).toBeInTheDocument();
    expect(screen.getByText('Başlangıç').nextElementSibling).toHaveTextContent(formatDateTime('2026-11-29T10:00:01Z'));
    expect(screen.getByText('Bitiş').nextElementSibling).toHaveTextContent(formatDateTime('2026-11-29T10:05:00Z'));
  });

  it('shows the throughput of a clean job too, not only when there were errors', async () => {
    serve(job({ status: 'Completed', successRows: 2000, invalidRows: 0, duplicateRows: 0 }));
    open();

    expect(await screen.findByText('1.000 satır/sn')).toBeInTheDocument();
  });

  it('leaves the end time open and asks no summary while a job is running', async () => {
    serve(job({ status: 'Processing', processedRows: 500, completedAt: null }));
    open();

    expect(await screen.findByText('IMP-20261129-000001')).toBeInTheDocument();
    expect(screen.getByText('Bitiş').nextElementSibling).toHaveTextContent('—');
    expect(screen.queryByText(/satır\/sn/)).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([input]) => String(input).includes('/summary'))).toBe(false);
  });

  it('names the uploader when the server tells (admins only)', async () => {
    serve(job({ uploadedBy: 'user1' }));
    open();

    expect(await screen.findByText('IMP-20261129-000001')).toBeInTheDocument();
    expect(screen.getByText('Yükleyen: user1')).toBeInTheDocument();
  });

  it('does not mention an uploader when the server sends none (operators)', async () => {
    serve(job());
    open();

    expect(await screen.findByText('IMP-20261129-000001')).toBeInTheDocument();
    expect(screen.queryByText(/Yükleyen/)).not.toBeInTheDocument();
  });

  it('explains why a job stopped early', async () => {
    serve(job({ processedRows: 500, failureReason: '502. satırda tırnak işareti satır sonunu aşıyor.' }));
    open();

    expect(await screen.findByText('Dosyanın tamamı işlenmedi.')).toBeInTheDocument();
    expect(screen.getByText(/502\. satırda/)).toBeInTheDocument();
  });

  it('says a completed job without errors had none', async () => {
    serve(job({ status: 'Completed', successRows: 2000, invalidRows: 0, duplicateRows: 0 }));
    open();

    expect(await screen.findByText('Bu dosyada hatalı kayıt yok')).toBeInTheDocument();
  });

  it('shows a not-found state, never data, for another user job', async () => {
    serve(404);
    open();

    expect(await screen.findByText('Aktarım bulunamadı')).toBeInTheDocument();
    expect(screen.queryByText('kasim.csv')).toBeNull();
  });

  it('offers a retry when the job cannot be loaded', async () => {
    serve(500);
    open();

    expect(await screen.findByText('Aktarım bilgisi alınamadı.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Yeniden dene' })).toBeInTheDocument();
  });

  it('keeps the loaded job on screen when a later refresh fails', async () => {
    serve(job({ status: 'Processing', processedRows: 500, completedAt: null }));
    const client = createTestClient();
    renderWithProviders(
      <Routes>
        <Route path="/imports/:id" element={<ImportDetailPage />} />
      </Routes>,
      client,
      ['/imports/j1'],
    );
    expect(await screen.findByText('IMP-20261129-000001')).toBeInTheDocument();

    serve(503);
    await client.refetchQueries();

    expect(await screen.findByText(/Güncel bilgi alınamadı/)).toBeInTheDocument();
    expect(screen.getByText('IMP-20261129-000001')).toBeInTheDocument();
  });
});
