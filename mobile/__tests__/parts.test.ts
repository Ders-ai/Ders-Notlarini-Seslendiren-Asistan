import { splitByParts } from '../src/lib/timing';

describe('splitByParts', () => {
  const s = ['Birinci cümle burada.', 'İkinci cümle burada.', 'Üçüncü cümle burada.', 'Dördüncü cümle burada.'];

  it('tek parçada tüm cümleleri verir', () => {
    expect(splitByParts(s, [200])).toEqual([s]);
  });

  it('eşit parçalarda cümleleri ikiye böler', () => {
    const out = splitByParts(s, [44, 44]);
    expect(out[0]).toEqual(s.slice(0, 2));
    expect(out[1]).toEqual(s.slice(2));
  });

  it('hiçbir cümleyi kaybetmez ve sırayı korur', () => {
    const out = splitByParts(s, [10, 60, 20]);
    expect(out.flat()).toEqual(s);
    expect(out).toHaveLength(3);
  });
});
