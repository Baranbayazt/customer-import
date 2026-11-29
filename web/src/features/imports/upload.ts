import { ApiError } from '../../lib/api';

export const MAX_FILE_BYTES = 300 * 1024 * 1024;

/** Fast client-side feedback; the server repeats every check and stays the authority. */
export function checkFile(file: File): ApiError | null {
  if (!file.name.toLowerCase().endsWith('.csv')) return new ApiError(400, { code: 'FILE_NOT_CSV' });
  if (file.size === 0) return new ApiError(400, { code: 'FILE_EMPTY' });
  if (file.size > MAX_FILE_BYTES) return new ApiError(413, { code: 'FILE_TOO_LARGE' });
  return null;
}

export interface UploadErrorMessage {
  message: string;
  items?: string[];
  retryable: boolean;
}

const RULE_MESSAGES: Record<string, string> = {
  FILE_MISSING: 'Dosya seçilmedi.',
  FILE_EMPTY: 'Dosya boş ya da yalnız başlık satırı içeriyor.',
  FILE_NOT_CSV: 'Yalnız UTF-8 kodlu .csv dosyaları kabul edilir.',
  TOO_MANY_ROWS: 'Dosya 1.000.000 satırı aşıyor. Dosyayı bölüp parça parça yükleyin.',
  FILE_TOO_LARGE: 'Dosya 300 MB sınırını aşıyor.',
};

export function uploadErrorMessage(error: ApiError): UploadErrorMessage {
  if (error.code === 'HEADER_INVALID') {
    // Without a list the problem is the header line itself (an open quote); the server says which.
    return error.missingColumns.length > 0
      ? { message: 'Zorunlu sütunlar eksik:', items: error.missingColumns, retryable: false }
      : { message: error.detail ?? 'Başlık satırı okunamadı.', retryable: false };
  }
  if (error.status >= 200 && error.status < 300) {
    // Accepted, but the answer was lost on the way (a proxy dropped the body): a retry would import it twice.
    return { message: 'Dosya alındı ama sunucunun yanıtı okunamadı. Geçmişte görünüyorsa tekrar yüklemeyin.', retryable: false };
  }
  if (error.status === 401) {
    return { message: 'Oturumunuz sona erdi; dosya yüklenmedi. Giriş yapıp yeniden yükleyin.', retryable: true };
  }
  const rule = error.code && RULE_MESSAGES[error.code];
  if (rule) return { message: rule, retryable: false };
  if (error.status === 0) return { message: 'Yükleme tamamlanamadı.', retryable: true };
  return { message: 'Sunucu dosyayı şu an kabul edemedi.', retryable: true };
}
