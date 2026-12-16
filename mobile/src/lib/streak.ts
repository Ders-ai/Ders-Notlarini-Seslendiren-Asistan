import * as SecureStore from 'expo-secure-store';

/**
 * Çalışma serisi: üst üste kaç gün çalışıldığı. Backend'de karşılığı olmadığı için cihazda tutulur.
 * Dinleme, kart tekrarı ya da test çözme o günü "çalışılmış" sayar.
 */
const KEY = 'dersai.activityDays';
const dayKey = (d = new Date()) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

async function read(): Promise<string[]> {
  try {
    const raw = await SecureStore.getItemAsync(KEY);
    return raw ? (JSON.parse(raw) as string[]) : [];
  } catch {
    return [];
  }
}

/** Bugünü çalışılmış gün olarak işaretler (aynı gün tekrar çağrılması zararsız). */
export async function recordActivity() {
  const days = await read();
  const today = dayKey();
  if (days.includes(today)) return;
  await SecureStore.setItemAsync(KEY, JSON.stringify([...days, today].slice(-120))).catch(() => undefined);
}

/** Bugün ya da dün biten kesintisiz gün sayısı; bugün henüz çalışılmadıysa seri dünden sayılır. */
export function countStreak(days: string[], now = new Date()): number {
  const set = new Set(days);
  const d = new Date(now);
  if (!set.has(dayKey(d))) d.setDate(d.getDate() - 1);
  let n = 0;
  while (set.has(dayKey(d))) {
    n++;
    d.setDate(d.getDate() - 1);
  }
  return n;
}

export async function currentStreak() {
  const days = await read();
  return { days: countStreak(days), today: days.includes(dayKey()) };
}
