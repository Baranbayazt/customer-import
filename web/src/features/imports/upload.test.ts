import { describe, expect, it } from 'vitest';
import { ApiError } from '../../lib/api';
import { MAX_FILE_BYTES, checkFile, uploadErrorMessage } from './upload';

function fileOf(name: string, size: number) {
  const file = new File(['x'], name, { type: 'text/csv' });
  Object.defineProperty(file, 'size', { value: size });
  return file;
}

describe('checkFile', () => {
  it('accepts a .csv file within limits, case-insensitively', () => {
    expect(checkFile(fileOf('Kasim.CSV', 10))).toBeNull();
  });

  it.each([
    ['notlar.txt', 10, 'FILE_NOT_CSV'],
    ['bos.csv', 0, 'FILE_EMPTY'],
    ['buyuk.csv', MAX_FILE_BYTES + 1, 'FILE_TOO_LARGE'],
  ])('%s is rejected with %s', (name, size, code) => {
    expect(checkFile(fileOf(name, size))?.code).toBe(code);
  });
});

describe('uploadErrorMessage', () => {
  it('lists missing columns for HEADER_INVALID', () => {
    const error = new ApiError(400, { code: 'HEADER_INVALID', missingColumns: ['National ID', 'Email'] });
    expect(uploadErrorMessage(error)).toEqual({
      message: 'Zorunlu sütunlar eksik:',
      items: ['National ID', 'Email'],
      retryable: false,
    });
  });

  it.each([
    ['FILE_TOO_LARGE', 413, /300 MB/],
    ['TOO_MANY_ROWS', 400, /1\.000\.000/],
    ['FILE_NOT_CSV', 400, /\.csv/],
    ['FILE_EMPTY', 400, /boş/],
  ])('%s explains the rule', (code, status, pattern) => {
    const result = uploadErrorMessage(new ApiError(status, { code }));
    expect(result.message).toMatch(pattern);
    expect(result.message).not.toContain(code);
    expect(result.retryable).toBe(false);
  });

  it('offers a retry for network and server failures', () => {
    expect(uploadErrorMessage(new ApiError(0))).toMatchObject({ message: 'Yükleme tamamlanamadı.', retryable: true });
    expect(uploadErrorMessage(new ApiError(503)).retryable).toBe(true);
  });

describe('uploadErrorMessage for a header problem without missing columns', () => {
  it('shows the server reason instead of an empty list', () => {
    const error = new ApiError(400, { code: 'HEADER_INVALID', detail: 'Başlık satırında kapanmayan bir tırnak var.' });

    expect(uploadErrorMessage(error)).toEqual({ message: 'Başlık satırında kapanmayan bir tırnak var.', retryable: false });
  });
});

  it('does not offer a retry when the server accepted the file but its answer was lost', () => {
    expect(uploadErrorMessage(new ApiError(202))).toEqual({
      message: 'Dosya alındı ama sunucunun yanıtı okunamadı. Geçmişte görünüyorsa tekrar yüklemeyin.',
      retryable: false,
    });
  });

  it('says the file was not uploaded when the session ended during the upload', () => {
    expect(uploadErrorMessage(new ApiError(401))).toEqual({
      message: 'Oturumunuz sona erdi; dosya yüklenmedi. Giriş yapıp yeniden yükleyin.',
      retryable: true,
    });
  });
});
