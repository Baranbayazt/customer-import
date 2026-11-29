import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { renderWithProviders } from '../../test/render';
import { ImportsPage } from './ImportsPage';

describe('ImportsPage', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => vi.unstubAllGlobals());

  it('says a page past the end is empty instead of claiming nothing was uploaded', async () => {
    fetchMock.mockResolvedValue(Response.json({ items: [], page: 99, pageSize: 20, totalItems: 32, totalPages: 2 }));

    renderWithProviders(<ImportsPage />, undefined, ['/?page=99']);

    expect(await screen.findByText('Bu sayfada aktarım yok')).toBeInTheDocument();
    expect(screen.queryByText('Henüz dosya yüklenmedi')).toBeNull();
    expect(screen.getByRole('button', { name: 'İlk sayfaya dön' })).toBeInTheDocument();
  });

  it('marks the old rows as loading while a new filter is fetched', async () => {
    fetchMock.mockResolvedValueOnce(Response.json({ items: [], page: 1, pageSize: 20, totalItems: 0, totalPages: 0 }));
    fetchMock.mockResolvedValueOnce(
      Response.json({
        items: [{ id: 'a', referenceNo: 'IMP-1', fileName: 'a.csv', status: 'Failed', totalRows: 1, processedRows: 1, successRows: 0, invalidRows: 1, duplicateRows: 0, createdAt: '2026-11-29T10:00:00Z', startedAt: null, completedAt: null }],
        page: 1, pageSize: 20, totalItems: 1, totalPages: 1,
      }),
    );
    fetchMock.mockReturnValue(new Promise(() => {}));
    const user = userEvent.setup();
    renderWithProviders(<ImportsPage />, undefined, ['/?status=Failed']);
    expect(await screen.findByText('a.csv')).toBeInTheDocument();

    await user.selectOptions(screen.getByRole('combobox'), 'Completed');

    expect(screen.getByRole('table', { name: 'Aktarım geçmişi' })).toHaveAttribute('aria-busy', 'true');
  });
});
