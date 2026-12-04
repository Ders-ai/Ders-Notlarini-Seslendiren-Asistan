import { estimateSeconds, mmss, splitSentences } from '@/lib/sentences';

describe('cümle bölme', () => {
  it('cümle sonlarından böler', () => {
    expect(splitSentences('Ağaç bir veri yapısıdır. Kökü vardır! Neden önemli? Çünkü hızlıdır.')).toEqual([
      'Ağaç bir veri yapısıdır.',
      'Kökü vardır!',
      'Neden önemli?',
      'Çünkü hızlıdır.',
    ]);
  });
  it('kısaltma ve ondalık sayıda bölmez', () => {
    expect(splitSentences('Örn. bağlı liste vb. yapılar. Değer 3.5 olur.')).toEqual(['Örn. bağlı liste vb. yapılar.', 'Değer 3.5 olur.']);
  });
  it('fazla boşlukları temizler', () => {
    expect(splitSentences('  Bir.\n\n  İki.  ')).toEqual(['Bir.', 'İki.']);
  });
});

describe('süre', () => {
  it('hız arttıkça süre kısalır, en az 1 sn', () => {
    const t = 'a'.repeat(150);
    expect(estimateSeconds(t, 1)).toBe(10);
    expect(estimateSeconds(t, 2)).toBe(5);
    expect(estimateSeconds('a', 1)).toBe(1);
  });
  it('dakika:saniye biçimi', () => {
    expect(mmss(0)).toBe('00:00');
    expect(mmss(75.9)).toBe('01:15');
  });
});
