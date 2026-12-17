import { estimateSeconds, MAX_SENTENCE, mmss, splitSentences } from '@/lib/sentences';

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
  it('noktasız slayt metnini okunabilir parçalara böler, kelime kaybetmez', () => {
    const slayt = Array.from({ length: 120 }, (_, i) => `Üretim Araçlarının Verilerini ${i} Kaydetmek IIoT Destekli\nÖngörü Analitiği ve Bakım`).join('\n');
    for (const metin of [slayt, slayt.replace(/\n/g, ' '), 'a'.repeat(5000)]) {
      const s = splitSentences(metin);
      expect(Math.max(...s.map((x) => x.length))).toBeLessThanOrEqual(MAX_SENTENCE);
      expect(s.join('').replace(/\s/g, '')).toBe(metin.replace(/\s/g, ''));
    }
  });
  it('sayfa sonunda kırılan normal cümleyi bölmez', () => {
    expect(splitSentences('Veri yapıları Ankara\nÜniversitesi notlarında\nanlatılır. Sonraki cümle.')).toEqual(['Veri yapıları Ankara Üniversitesi notlarında anlatılır.', 'Sonraki cümle.']);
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
