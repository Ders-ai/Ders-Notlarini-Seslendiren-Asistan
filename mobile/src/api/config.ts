/**
 * API ayarları. Değerler .env dosyasından gelir (bkz. .env.example).
 * Varsayılan olarak gerçek API kullanılır. Backend olmadan örnek verilerle denemek için EXPO_PUBLIC_USE_MOCK=true.
 */
export const apiConfig = {
  baseUrl: process.env.EXPO_PUBLIC_API_URL ?? 'http://10.0.2.2:5180',
  useMock: (process.env.EXPO_PUBLIC_USE_MOCK ?? 'false') === 'true',
  timeoutMs: 15_000,
} as const;
