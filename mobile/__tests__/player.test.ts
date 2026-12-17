/** Oynatıcı: ilk parça hazır olunca çalar, hazır olmayan parçayı bekler, cihaz sesinde uzun metin hata vermez. */
import type { AudioPlan } from '@/lib/timing';

const mockAudio = { play: jest.fn(), pause: jest.fn(), replace: jest.fn(), setPlaybackRate: jest.fn(), seekTo: jest.fn(() => Promise.resolve()), addListener: jest.fn() };
jest.mock('expo-audio', () => ({ createAudioPlayer: jest.fn(() => mockAudio), setAudioModeAsync: jest.fn(() => Promise.resolve()) }));
jest.mock('expo-speech', () => ({ speak: jest.fn(), stop: jest.fn(() => Promise.resolve()) }));
jest.mock('@/lib/streak', () => ({ recordActivity: jest.fn(() => Promise.resolve()) }));
jest.mock('@/api/learning', () => ({
  VOICES: [{ id: 'emel' }, { id: 'ahmet' }],
  learningApi: { audioPlan: jest.fn(), saveProgress: jest.fn(() => Promise.resolve()) },
}));

import * as Speech from 'expo-speech';
import { createAudioPlayer } from 'expo-audio';
import { learningApi } from '@/api/learning';
import { speakText } from '@/lib/speak';
import { buildPlan, estimateTiming } from '@/lib/timing';
import { usePlayerStore } from '@/store/player';

const planOf = (uris: string[]): AudioPlan => buildPlan(uris.map((uri, i) => ({ uri, durationMs: 10_000, timing: estimateTiming([`Cümle ${i}.`], 10_000) })));
const status = (s: object) => mockAudio.addListener.mock.calls[0]![1]({ isLoaded: true, currentTime: 0, didJustFinish: false, ...s });
const audioPlan = learningApi.audioPlan as jest.Mock;

beforeEach(() => jest.useFakeTimers());
afterEach(() => {
  usePlayerStore.getState().stop();
  jest.useRealTimers();
});

it('ilk parçayla başlar, hazır olmayan parçayı bekleyip kendiliğinden sürdürür', async () => {
  audioPlan.mockResolvedValueOnce(planOf(['a.mp3', '']));
  const s = usePlayerStore.getState;
  s().load('d', 'b', 'Bölüm', 'Cümle 0. Cümle 1.');
  await jest.advanceTimersByTimeAsync(1000);
  expect(createAudioPlayer).toHaveBeenCalledWith({ uri: 'a.mp3' }, expect.anything());
  expect(s().playing).toBe(true);
  expect(mockAudio.play).toHaveBeenCalled();

  status({});
  status({ currentTime: 10, didJustFinish: true });
  expect(s()).toMatchObject({ playing: true, buffering: true });

  mockAudio.play.mockClear();
  audioPlan.mock.calls[0]![4].onUpdate(planOf(['a.mp3', 'b.mp3']));
  expect(mockAudio.replace).toHaveBeenCalledWith({ uri: 'b.mp3' });
  expect(mockAudio.play).toHaveBeenCalled();
  expect(s()).toMatchObject({ playing: true, buffering: false });

  status({});
  status({ currentTime: 10, didJustFinish: true });
  expect(s().playing).toBe(false);
  expect(s().elapsed).toBe(20);
});

it('kalan parça üretilemezse durur, oynata basınca yeniden ister', async () => {
  audioPlan.mockResolvedValue(planOf(['a.mp3', '']));
  const s = usePlayerStore.getState;
  s().load('d', 'c', 'Bölüm', 'Cümle 0. Cümle 1.');
  await jest.advanceTimersByTimeAsync(1000);
  status({});
  status({ currentTime: 10, didJustFinish: true });
  audioPlan.mock.calls.at(-1)![4].onUpdate(null);
  expect(s()).toMatchObject({ playing: false, buffering: false });
  const n = audioPlan.mock.calls.length;
  s().play();
  expect(audioPlan.mock.calls.length).toBe(n + 1);
  expect(s().preparing).toBe(true);
});

it('cihaz sesine düşünce noktasız uzun metni sınırın altında parçalarla okur', async () => {
  audioPlan.mockResolvedValue(null);
  usePlayerStore.getState().load('d', 'e', 'Slayt', 'Üretim Araçlarının Verilerini Kaydetmek '.repeat(300));
  await jest.advanceTimersByTimeAsync(1000);
  expect((Speech.speak as jest.Mock).mock.calls.at(-1)![0].length).toBeLessThanOrEqual(400);
  (Speech.speak as jest.Mock).mockClear();
  speakText('Üretim Araçlarının Verilerini Kaydetmek '.repeat(300), {});
  const calls = (Speech.speak as jest.Mock).mock.calls;
  expect(calls.length).toBeGreaterThan(2);
  calls.forEach(([t]) => expect(t.length).toBeLessThan(4000));
});

it('ileri/geri tuşları tam 10 saniye sarar, parça sınırını geçer, baştan geriye gitmez', async () => {
  audioPlan.mockResolvedValue(buildPlan([
    { uri: 'a.mp3', durationMs: 60_000, timing: estimateTiming(['Çok uzun tek cümle'], 60_000) },
    { uri: 'b.mp3', durationMs: 60_000, timing: estimateTiming(['İkinci'], 60_000) },
  ]));
  const s = usePlayerStore.getState;
  s().load('d', 'f', 'Bölüm', 'Metin.');
  await jest.advanceTimersByTimeAsync(1000);
  status({});
  status({ currentTime: 45 });
  mockAudio.seekTo.mockClear();
  s().skip(-10);
  expect(mockAudio.seekTo).toHaveBeenLastCalledWith(35);
  expect(s().elapsed).toBe(35);
  s().skip(10);
  s().skip(10);
  expect(s()).toMatchObject({ elapsed: 55, index: 0, playing: true });
  mockAudio.replace.mockClear();
  s().skip(10);
  expect(mockAudio.replace).toHaveBeenCalledWith({ uri: 'b.mp3' });
  expect(s()).toMatchObject({ elapsed: 65, index: 1 });
  status({});
  expect(mockAudio.seekTo).toHaveBeenLastCalledWith(5);
  s().skip(-10);
  expect(mockAudio.replace).toHaveBeenLastCalledWith({ uri: 'a.mp3' });
  status({});
  status({ currentTime: 3 });
  s().skip(-10);
  expect(s().elapsed).toBe(0);
});
