import { isEmail, isResetCode, isStrongPassword, passwordScore } from '@/lib/validation';

describe('şifre kuralları (backend AuthValidators ile aynı)', () => {
  it('8 karakter, büyük harf, küçük harf ve rakam ister', () => {
    expect(isStrongPassword('Deneme123')).toBe(true);
    expect(isStrongPassword('deneme123')).toBe(false); // büyük harf yok
    expect(isStrongPassword('DENEME123')).toBe(false); // küçük harf yok
    expect(isStrongPassword('Denemeee')).toBe(false); // rakam yok
    expect(isStrongPassword('Den1')).toBe(false); // kısa
  });
  it('Türkçe harfleri tanır', () => {
    expect(isStrongPassword('Şifreğü1')).toBe(true);
    expect(passwordScore('ç')).toBe(1);
  });
});

describe('e-posta ve kod', () => {
  it('e-postayı doğrular', () => {
    expect(isEmail('dilara@firat.edu.tr')).toBe(true);
    expect(isEmail(' dilara@firat.edu.tr ')).toBe(true);
    expect(isEmail('dilara@firat')).toBe(false);
    expect(isEmail('dilara firat.edu.tr')).toBe(false);
  });
  it('sıfırlama kodu 6 rakamdır', () => {
    expect(isResetCode('482913')).toBe(true);
    expect(isResetCode('48291')).toBe(false);
    expect(isResetCode('48291a')).toBe(false);
  });
});
