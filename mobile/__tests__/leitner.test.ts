import { LEITNER_DAYS, MAX_BOX } from '../src/api/study';

jest.mock('../src/api/client', () => ({ api: {} }));
jest.mock('../src/api/config', () => ({ apiConfig: { useMock: true, baseUrl: '', timeoutMs: 1 } }));

describe('Leitner (örnek veri)', () => {
  it('aralıklar backend LeitnerScheduler ile aynı', () => {
    expect(LEITNER_DAYS).toEqual([0, 1, 2, 4, 8, 16]);
    expect(MAX_BOX).toBe(5);
  });

  it('Biliyorum bir üst kutuya, Tekrar et 1. kutuya taşır', async () => {
    const { studyApi } = require('../src/api/study');
    const due = await studyApi.due(undefined, 50);
    expect(due.length).toBeGreaterThan(0);
    const card = due[0];
    const up = await studyApi.review(card.cardId, true);
    expect(up.newBox).toBe(Math.min(card.box + 1, MAX_BOX));
    expect(up.intervalDays).toBe(LEITNER_DAYS[up.newBox]);
    const down = await studyApi.review(card.cardId, false);
    expect(down.newBox).toBe(1);
    const after = await studyApi.due(undefined, 50);
    expect(after.some((c: { cardId: string }) => c.cardId === card.cardId)).toBe(false);
  });
});
