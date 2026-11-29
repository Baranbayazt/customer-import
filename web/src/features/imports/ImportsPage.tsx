import { ChevronLeft, ChevronRight, Inbox, SearchX } from 'lucide-react';
import { useSearchParams } from 'react-router';
import { Alert } from '../../components/ui/Alert';
import { Button } from '../../components/ui/Button';
import { Card } from '../../components/ui/Card';
import { EmptyState } from '../../components/ui/EmptyState';
import { formatNumber } from '../../lib/format';
import { ImportsTable } from './ImportsTable';
import { STATUSES, STATUS_META } from './status';
import type { ImportStatus } from './types';
import { parsePage } from './paging';
import { UploadCard } from './UploadCard';
import { useImports } from './useImports';
import './ImportsPage.css';

function parseStatus(value: string | null): ImportStatus | null {
  return STATUSES.find((status) => status === value) ?? null;
}

export function ImportsPage() {
  const [params, setParams] = useSearchParams();
  const page = parsePage(params.get('page'));
  const status = parseStatus(params.get('status'));
  const query = useImports(page, status);

  function update(next: { page?: number; status?: ImportStatus | null }) {
    const merged = new URLSearchParams(params);
    const set = (key: string, value: string | null) => (value ? merged.set(key, value) : merged.delete(key));
    if ('status' in next) {
      set('status', next.status ?? null);
      merged.delete('page');
    }
    if (next.page) set('page', next.page > 1 ? String(next.page) : null);
    setParams(merged);
  }

  const data = query.data;

  return (
    <div className="stack">
      <header className="page-header">
        <h1>Aktarımlar</h1>
        <p className="muted">Müşteri dosyanızı yükleyin; ilerlemeyi ve hatalı kayıtları buradan izleyin.</p>
      </header>

      <UploadCard />

      <Card>
        <div className="card-header">
          <div className="card-header__title">
            <h2>Geçmiş</h2>
            {data && data.totalItems > 0 && <span className="muted num">{formatNumber(data.totalItems)} aktarım</span>}
          </div>
          <label className="status-filter">
            <span className="muted">Durum</span>
            <select
              className="select"
              value={status ?? ''}
              onChange={(event) => update({ status: parseStatus(event.target.value) })}
            >
              <option value="">Tümü</option>
              {STATUSES.map((value) => (
                <option key={value} value={value}>
                  {STATUS_META[value].label}
                </option>
              ))}
            </select>
          </label>
        </div>

        {query.isError && !data ? (
          <div className="card-body">
            <Alert
              tone="danger"
              title="Geçmiş yüklenemedi."
              action={
                <Button size="sm" onClick={() => void query.refetch()}>
                  Yeniden dene
                </Button>
              }
            />
          </div>
        ) : data && data.items.length === 0 ? (
          data.totalItems > 0 ? (
            <EmptyState icon={<SearchX />} title="Bu sayfada aktarım yok">
              <Button size="sm" onClick={() => update({ page: 1 })}>
                İlk sayfaya dön
              </Button>
            </EmptyState>
          ) : status ? (
            <EmptyState icon={<SearchX />} title="Bu durumda aktarım yok">
              <Button size="sm" onClick={() => update({ status: null })}>
                Süzgeci temizle
              </Button>
            </EmptyState>
          ) : (
            <EmptyState icon={<Inbox />} title="Henüz dosya yüklenmedi">
              İlk CSV dosyanızı yukarıdaki alana bırakın; aktarım burada görünür.
            </EmptyState>
          )
        ) : (
          <ImportsTable jobs={data?.items} stale={query.isPlaceholderData} />
        )}

        {data && data.totalPages > 1 && (
          <nav className="pager" aria-label="Sayfalama">
            <Button size="sm" variant="ghost" aria-label="Önceki sayfa" disabled={page <= 1} onClick={() => update({ page: page - 1 })}>
              <ChevronLeft aria-hidden="true" />
            </Button>
            <span className="num">
              {page} / {data.totalPages}
            </span>
            <Button
              size="sm"
              variant="ghost"
              aria-label="Sonraki sayfa"
              disabled={page >= data.totalPages}
              onClick={() => update({ page: page + 1 })}
            >
              <ChevronRight aria-hidden="true" />
            </Button>
          </nav>
        )}
      </Card>
    </div>
  );
}
