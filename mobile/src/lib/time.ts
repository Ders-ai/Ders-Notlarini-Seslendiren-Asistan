/** "5 dk", "2 sa önce", "Dün", "3 gün" gibi kısa göreli zaman. */
export function timeAgo(iso: string, suffix = false): string {
  const m = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 60_000));
  const s = suffix ? ' önce' : '';
  if (m < 1) return 'şimdi';
  if (m < 60) return `${m} dk${s}`;
  const h = Math.round(m / 60);
  if (h < 24) return `${h} sa${s}`;
  const d = Math.round(h / 24);
  if (d === 1) return 'Dün';
  if (d < 7) return `${d} gün${s}`;
  return new Date(iso).toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' });
}

export const isToday = (iso: string) => new Date(iso).toDateString() === new Date().toDateString();
