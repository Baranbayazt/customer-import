import { useInfiniteQuery } from '@tanstack/react-query';
import { api } from '../../lib/api';
import type { ErrorType, ImportErrorPage } from './types';

const PAGE_LIMIT = 100;

export function useImportErrors(id: string, errorType: ErrorType | null) {
  return useInfiniteQuery({
    queryKey: ['imports', id, 'errors', errorType],
    queryFn: ({ pageParam, signal }) => {
      const params = new URLSearchParams({ afterRow: String(pageParam), limit: String(PAGE_LIMIT) });
      if (errorType) params.set('errorType', errorType);
      return api<ImportErrorPage>(`/imports/${encodeURIComponent(id)}/errors?${params}`, { signal });
    },
    initialPageParam: 0,
    getNextPageParam: (last) => (last.hasMore ? last.nextAfterRow : undefined),
    staleTime: Infinity,
  });
}
