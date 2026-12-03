export type ImportStatus = 'Pending' | 'Processing' | 'Completed' | 'PartiallyCompleted' | 'Failed';
export type ErrorType = 'Validation' | 'Duplicate';

export interface ImportJob {
  id: string;
  referenceNo: string;
  fileName: string;
  status: ImportStatus;
  totalRows: number;
  processedRows: number;
  successRows: number;
  invalidRows: number;
  duplicateRows: number;
  createdAt: string;
  startedAt: string | null;
  completedAt: string | null;
  /** Filled for admins only; operators always get null. */
  uploadedBy: string | null;
}

export interface ImportDetail extends ImportJob {
  fileSizeBytes: number;
  progressPercent: number;
  failureReason: string | null;
}

export type AcceptedImport = Pick<ImportDetail, 'id' | 'referenceNo' | 'fileName'>;

export interface ImportPage {
  items: ImportJob[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

export interface ImportSummary {
  status: ImportStatus;
  durationSeconds: number;
  rowsPerSecond: number;
  errorBreakdown: { code: string; count: number }[];
}

export interface ImportRowError {
  rowNumber: number;
  errorType: ErrorType;
  errorCodes: string[];
  errorMessage: string;
  rawLine: string;
}

export interface ImportErrorPage {
  items: ImportRowError[];
  nextAfterRow: number | null;
  hasMore: boolean;
}
