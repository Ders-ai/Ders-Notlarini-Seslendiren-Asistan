/** Backend'deki FluentValidation kurallarının (AuthValidators.cs) mobil karşılığı. */

export const isEmail = (v: string) => /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(v.trim());

export type PasswordRule = { key: string; label: string; test: (v: string) => boolean };

export const passwordRules: PasswordRule[] = [
  { key: 'len', label: 'En az 8 karakter', test: (v) => v.length >= 8 },
  { key: 'upper', label: 'Bir büyük harf', test: (v) => /[A-ZÇĞİÖŞÜ]/.test(v) },
  { key: 'lower', label: 'Bir küçük harf', test: (v) => /[a-zçğıöşü]/.test(v) },
  { key: 'digit', label: 'Bir rakam', test: (v) => /[0-9]/.test(v) },
];

export const isStrongPassword = (v: string) => passwordRules.every((r) => r.test(v));

/** 0–4 arası şifre gücü (yeni şifre ekranındaki 4 parçalı çubuk). */
export const passwordScore = (v: string) => passwordRules.filter((r) => r.test(v)).length;

export const isResetCode = (v: string) => /^[0-9]{6}$/.test(v);
