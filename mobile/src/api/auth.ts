import { AxiosError } from 'axios';

import type { AuthResponse, LoginRequest, RegisterRequest, ResetPasswordRequest, UserDto } from '@/types/api';
import { api } from './client';
import { apiConfig } from './config';

/** API hatasının türünü ekranların anlayacağı biçime çevirir. */
export class ApiError extends Error {
  constructor(
    message: string,
    public kind: 'invalid' | 'conflict' | 'rateLimited' | 'network' | 'unknown',
  ) {
    super(message);
  }
}

function toApiError(e: unknown): ApiError {
  if (e instanceof ApiError) return e;
  if (e instanceof AxiosError) {
    if (!e.response) return new ApiError('Sunucuya ulaşılamadı. İnternet bağlantını kontrol et.', 'network');
    const s = e.response.status;
    const data = e.response.data as { detail?: string; title?: string; message?: string } | undefined;
    const msg = data?.detail ?? data?.message ?? data?.title;
    if (s === 429) return new ApiError('Çok fazla deneme yapıldı. 1 dakika sonra tekrar dene.', 'rateLimited');
    if (s === 401 || s === 400) return new ApiError(msg ?? 'E-posta veya şifre hatalı.', 'invalid');
    if (s === 409) return new ApiError(msg ?? 'Bu e-posta adresiyle kayıtlı bir hesap var.', 'conflict');
    return new ApiError(msg ?? 'Beklenmeyen bir hata oluştu.', 'unknown');
  }
  return new ApiError('Beklenmeyen bir hata oluştu.', 'unknown');
}

const call = async <T>(fn: () => Promise<T>) => {
  try {
    return await fn();
  } catch (e) {
    throw toApiError(e);
  }
};

// ---------------------------------------------------------------------------
// Örnek (mock) uygulama — backend bağlanana kadar. Kurallar backend ile aynı:
// dakikada 10 deneme, hatalı şifre "E-posta veya şifre hatalı.", kod 6 hane.
// Örnek hesap: herhangi bir e-posta + "yanlis" dışındaki geçerli şifre.
// E-postası "admin" ile başlayan hesap Yönetici rolündedir; "Yönetici girişi"nden panele girer (Bölüm 7).
// ---------------------------------------------------------------------------
const wait = (ms = 700) => new Promise((r) => setTimeout(r, ms));
let attempts: number[] = [];
const MOCK_CODE = '482913';

function mockAuth(email: string, fullName = 'Dilara Ertuğrul'): AuthResponse {
  const user: UserDto = {
    id: 'mock-user',
    email,
    fullName,
    role: email.trim().toLowerCase().startsWith('admin') ? 'Admin' : 'Student',
    preferredVoice: 'tr-TR-EmelNeural',
    playbackSpeed: 1.25,
    createdAt: new Date().toISOString(),
  };
  return {
    accessToken: 'mock-access',
    accessTokenExpiresAt: new Date(Date.now() + 30 * 60_000).toISOString(),
    refreshToken: 'mock-refresh',
    user,
  };
}

function rateLimit() {
  const now = Date.now();
  attempts = attempts.filter((t) => now - t < 60_000);
  attempts.push(now);
  if (attempts.length > 10) throw new ApiError('Çok fazla deneme yapıldı. 1 dakika sonra tekrar dene.', 'rateLimited');
}

const mock = {
  async login(req: LoginRequest) {
    await wait();
    rateLimit();
    if (req.password.toLowerCase().includes('yanlis')) throw new ApiError('E-posta veya şifre hatalı.', 'invalid');
    return mockAuth(req.email);
  },
  async register(req: RegisterRequest) {
    await wait();
    if (req.email.startsWith('var@')) throw new ApiError('Bu e-posta adresiyle kayıtlı bir hesap var.', 'conflict');
    return mockAuth(req.email, req.fullName);
  },
  async forgotPassword(_email: string) {
    await wait();
  },
  async resetPassword(req: ResetPasswordRequest) {
    await wait();
    if (req.code !== MOCK_CODE) throw new ApiError('Kod hatalı ya da süresi dolmuş.', 'invalid');
  },
  async logout(_refreshToken: string, _deviceToken?: string | null) {},
};

// ---------------------------------------------------------------------------
// Gerçek API — src/SesliAsistan.API/Controllers/AuthController.cs
// ---------------------------------------------------------------------------
const real = {
  login: (req: LoginRequest) => call(async () => (await api.post<AuthResponse>('/auth/login', req)).data),
  register: (req: RegisterRequest) => call(async () => (await api.post<AuthResponse>('/auth/register', req)).data),
  forgotPassword: (email: string) => call(async () => void (await api.post('/auth/forgot-password', { email }))),
  resetPassword: (req: ResetPasswordRequest) => call(async () => void (await api.post('/auth/reset-password', req))),
  logout: (refreshToken: string, deviceToken?: string | null) => call(async () => void (await api.post('/auth/logout', { refreshToken, deviceToken: deviceToken ?? null }))),
};

export const authApi = apiConfig.useMock ? mock : real;
export const MOCK_RESET_CODE = MOCK_CODE;
