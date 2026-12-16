import { countStreak } from '../src/lib/streak';

jest.mock('expo-secure-store', () => ({ getItemAsync: jest.fn(), setItemAsync: jest.fn() }));

const d = (s: string) => new Date(`${s}T12:00:00`);

describe('countStreak', () => {
  it('bugün dahil kesintisiz günleri sayar', () => {
    expect(countStreak(['2026-12-13', '2026-12-14', '2026-12-15'], d('2026-12-15'))).toBe(3);
  });
  it('bugün çalışılmadıysa seri dünden sayılır', () => {
    expect(countStreak(['2026-12-13', '2026-12-14'], d('2026-12-15'))).toBe(2);
  });
  it('bir gün atlanınca seri sıfırlanır', () => {
    expect(countStreak(['2026-12-12', '2026-12-13'], d('2026-12-15'))).toBe(0);
  });
  it('ay geçişini doğru sayar', () => {
    expect(countStreak(['2026-11-30', '2026-12-01'], d('2026-12-01'))).toBe(2);
  });
});
