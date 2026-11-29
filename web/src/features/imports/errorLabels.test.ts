import { describe, expect, it } from 'vitest';
import { errorCodeLabel, errorTypeLabel } from './errorLabels';

describe('errorCodeLabel', () => {
  it.each([
    ['INVALID_NATIONAL_ID_CHECKSUM', 'TCKN kontrol hanesi hatalı'],
    ['DUPLICATE_NATIONAL_ID_IN_FILE', 'Dosya içinde mükerrer TCKN'],
    ['DUPLICATE_NATIONAL_ID_EXISTING', 'Sistemde kayıtlı TCKN'],
    ['INVALID_NATIONAL_ID_FORMAT', 'TCKN biçimi hatalı'],
    ['INVALID_EMAIL', 'Geçersiz e-posta'],
    ['MALFORMED_ROW', 'Satır yapısı bozuk'],
  ])('%s -> %s', (code, label) => {
    expect(errorCodeLabel(code)).toBe(label);
  });

  it('never shows a raw code for an unknown value', () => {
    expect(errorCodeLabel('SOMETHING_NEW')).toBe('Diğer');
  });
});

describe('errorTypeLabel', () => {
  it('translates error types', () => {
    expect(errorTypeLabel('Validation')).toBe('Doğrulama');
    expect(errorTypeLabel('Duplicate')).toBe('Mükerrer');
  });
});
