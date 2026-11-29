import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { api } from '../../lib/api';
import { POLL_INTERVAL_MS, isActive } from './status';
import type { ImportPage, ImportStatus } from './types';

export const PAGE_SIZE = 20;

export function useImports(page: number, status: ImportStatus | null) {
  return useQuery({
    queryKey: ['imports', 'list', { page, status }],
    queryFn: ({ signal }) => {
      const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
      if (status) params.set('status', status);
      return api<ImportPage>(`/imports?${params}`, { signal });
    },
    placeholderData: keepPreviousData,
    refetchInterval: (query) =>
      query.state.data?.items.some((job) => isActive(job.status)) ? POLL_INTERVAL_MS : false,
    refetchIntervalInBackground: false,
  });
}
