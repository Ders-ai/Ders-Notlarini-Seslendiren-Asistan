import { timeAgo } from '@/lib/time';

describe('göreli zaman', () => {
  const ago = (min: number) => new Date(Date.now() - min * 60_000).toISOString();
  it('dakika, saat ve gün', () => {
    expect(timeAgo(ago(0))).toBe('şimdi');
    expect(timeAgo(ago(5))).toBe('5 dk');
    expect(timeAgo(ago(120), true)).toBe('2 sa önce');
    expect(timeAgo(ago(60 * 24))).toBe('Dün');
    expect(timeAgo(ago(60 * 24 * 3))).toBe('3 gün');
  });
});
