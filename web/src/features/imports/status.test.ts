import { describe, expect, it } from 'vitest';
import { failureNotice } from './status';
import type { ImportDetail } from './types';

const job = (patch: Partial<ImportDetail>): ImportDetail => ({
  id: '1',
  referenceNo: 'IMP-1',
  fileName: 'a.csv',
  fileSizeBytes: 10,
  status: 'Completed',
  totalRows: 10,
  processedRows: 10,
  successRows: 10,
  invalidRows: 0,
  duplicateRows: 0,
  progressPercent: 100,
  createdAt: '2026-11-29T10:00:00Z',
  startedAt: null,
  completedAt: null,
  failureReason: null,
  uploadedBy: null,
  ...patch,
});

describe('failureNotice', () => {
  it('is empty for a normal result', () => {
    expect(failureNotice(job({}))).toBeNull();
    expect(failureNotice(job({ status: 'PartiallyCompleted', successRows: 8, invalidRows: 2 }))).toBeNull();
  });

  it('tells a partial result that stopped early that the rest of the file was not read', () => {
    const reason = '6001. satırda kapanmayan bir tırnak var; dosyanın bu satırdan sonrası okunamadı.';
    const notice = failureNotice(job({ status: 'PartiallyCompleted', processedRows: 6, successRows: 6, failureReason: reason }));

    expect(notice).toEqual({ tone: 'info', title: 'Dosyanın tamamı işlenmedi.', text: reason });
  });

  it('does not call a fully read file without valid rows interrupted', () => {
    const notice = failureNotice(
      job({ status: 'Failed', successRows: 0, duplicateRows: 10, failureReason: 'Dosyadaki satırların hiçbiri aktarılamadı.' }),
    );

    expect(notice?.title).toBe('Hiçbir satır aktarılamadı.');
    expect(notice?.tone).toBe('danger');
  });

  it('calls a failed job that stopped early interrupted and falls back to a generic reason', () => {
    const notice = failureNotice(job({ status: 'Failed', processedRows: 3, successRows: 0, invalidRows: 3 }));

    expect(notice).toEqual({ tone: 'danger', title: 'Aktarım yarıda kaldı.', text: 'İşlem beklenmeyen bir nedenle durdu.' });
  });
});
