import { useQuery } from '@tanstack/react-query';
import { api } from '../../lib/api';
import { POLL_INTERVAL_MS, isActive } from './status';
import type { ImportDetail, ImportSummary } from './types';

export function useImport(id: string) {
  return useQuery({
    queryKey: ['imports', id],
    queryFn: ({ signal }) => api<ImportDetail>(`/imports/${encodeURIComponent(id)}`, { signal }),
    refetchInterval: (query) => {
      const status = query.state.data?.status;
      return status && isActive(status) ? POLL_INTERVAL_MS : false;
    },
    refetchIntervalInBackground: false,
  });
}

/** The server answers 409 until the job is final, so only finished jobs render a consumer of this. */
export function useImportSummary(id: string) {
  return useQuery({
    queryKey: ['imports', id, 'summary'],
    queryFn: ({ signal }) => api<ImportSummary>(`/imports/${encodeURIComponent(id)}/summary`, { signal }),
    staleTime: Infinity,
  });
}
