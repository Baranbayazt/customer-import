import type { ErrorType } from './types';

const CODE_LABELS: Record<string, string> = {
  REQUIRED_CUSTOMER_ID: 'Müşteri no boş',
  CUSTOMER_ID_TOO_LONG: 'Müşteri no çok uzun',
  REQUIRED_FIRST_NAME: 'Ad boş',
  FIRST_NAME_TOO_LONG: 'Ad çok uzun',
  REQUIRED_LAST_NAME: 'Soyad boş',
  LAST_NAME_TOO_LONG: 'Soyad çok uzun',
  REQUIRED_NATIONAL_ID: 'TCKN boş',
  INVALID_NATIONAL_ID_FORMAT: 'TCKN 11 haneli değil',
  INVALID_NATIONAL_ID_CHECKSUM: 'TCKN kontrol hanesi hatalı',
  REQUIRED_EMAIL: 'E-posta boş',
  INVALID_EMAIL: 'Geçersiz e-posta',
  REQUIRED_PHONE: 'Telefon boş',
  INVALID_PHONE: 'Geçersiz telefon',
  REQUIRED_BIRTH_DATE: 'Doğum tarihi boş',
  INVALID_BIRTH_DATE: 'Doğum tarihi okunamadı',
  BIRTH_DATE_OUT_OF_RANGE: 'Doğum tarihi aralık dışında',
  REQUIRED_CREATED_DATE: 'Kayıt tarihi boş',
  INVALID_CREATED_DATE: 'Kayıt tarihi okunamadı',
  CREATED_DATE_IN_FUTURE: 'Kayıt tarihi ileri tarihli',
  CREATED_DATE_BEFORE_BIRTH_DATE: 'Kayıt tarihi doğumdan önce',
  MALFORMED_ROW: 'Satır yapısı bozuk',
  DUPLICATE_NATIONAL_ID_IN_FILE: 'Dosya içinde mükerrer TCKN',
  DUPLICATE_NATIONAL_ID_EXISTING: 'Sistemde kayıtlı TCKN',
};

export const errorCodeLabel = (code: string) => CODE_LABELS[code] ?? 'Diğer';

const TYPE_LABELS: Record<ErrorType, string> = { Validation: 'Doğrulama', Duplicate: 'Mükerrer' };

export const errorTypeLabel = (type: ErrorType) => TYPE_LABELS[type];
