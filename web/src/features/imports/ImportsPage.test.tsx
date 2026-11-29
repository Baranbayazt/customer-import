import { screen } from '@testing-library/react';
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
});
