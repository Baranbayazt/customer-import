import type { ReactNode } from 'react';
import { QueryClientProvider } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createTestClient } from '../../test/render';
import { useImport } from './useImport';

const job = (status: string) => ({ id: 'abc', referenceNo: 'IMP-1', status, totalRows: 10, processedRows: 5 });

describe('useImport polling', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    vi.stubGlobal('fetch', fetchMock);
    fetchMock.mockReset();
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('polls every 2 s while processing and stops once the job is final', async () => {
    fetchMock
      .mockResolvedValueOnce(Response.json(job('Processing')))
      .mockResolvedValueOnce(Response.json(job('Completed')))
      .mockResolvedValue(Response.json(job('Completed')));
    const client = createTestClient();
    const wrapper = ({ children }: { children: ReactNode }) => (
      <QueryClientProvider client={client}>{children}</QueryClientProvider>
    );

    const { result } = renderHook(() => useImport('abc'), { wrapper });
    await waitFor(() => expect(result.current.data?.status).toBe('Processing'));

    await act(() => vi.advanceTimersByTimeAsync(2000));
    await waitFor(() => expect(result.current.data?.status).toBe('Completed'));

    await act(() => vi.advanceTimersByTimeAsync(10000));
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
});
