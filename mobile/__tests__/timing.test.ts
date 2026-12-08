import { buildPlan, estimateTiming, partAt, sentenceAt } from '@/lib/timing';

describe('cümle zamanlaması (Hafta 8 biçimi)', () => {
  const part1 = { uri: 'a.mp3', durationMs: 4000, timing: { durationMs: 4000, sentences: [{ index: 0, text: 'Bir.', startMs: 0, endMs: 1900 }, { index: 1, text: 'İki.', startMs: 1900, endMs: 4000 }] } };
  const part2 = { uri: 'b.mp3', durationMs: 3000, timing: { durationMs: 3000, sentences: [{ index: 0, text: 'Üç.', startMs: 0, endMs: 3000 }] } };

  it('parçaları tek zaman çizgisine dizer', () => {
    const p = buildPlan([part1, part2]);
    expect(p.sentences).toEqual(['Bir.', 'İki.', 'Üç.']);
    expect(p.starts).toEqual([0, 1900, 4000]);
    expect(p.partOffsets).toEqual([0, 4000]);
    expect(p.totalMs).toBe(7000);
  });

  it('konumdaki cümleyi ve parçayı bulur', () => {
    const p = buildPlan([part1, part2]);
    expect(sentenceAt(p.starts, 0)).toBe(0);
    expect(sentenceAt(p.starts, 1899)).toBe(0);
    expect(sentenceAt(p.starts, 1900)).toBe(1);
    expect(sentenceAt(p.starts, 6500)).toBe(2);
    expect(partAt(p.partOffsets, 3999)).toBe(0);
    expect(partAt(p.partOffsets, 4000)).toBe(1);
  });

  it('zamanlama yoksa süreyi harf sayısına göre böler', () => {
    const t = estimateTiming(['Kısa.', 'Bu cümle daha uzundur.'], 2700);
    expect(t.estimated).toBe(true);
    expect(t.sentences[0]!.startMs).toBe(0);
    expect(t.sentences[1]!.endMs).toBe(2700);
    expect(t.sentences[1]!.endMs - t.sentences[1]!.startMs).toBeGreaterThan(t.sentences[0]!.endMs);
  });
});
