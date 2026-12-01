/**
 * DersAI renk paleti — Figma "Bölüm 0 · Tasarım sistemi".
 * Uygulamada bu 6 renk ve kart yüzeyleri için beyaz dışında renk kullanılmaz.
 */
export const palette = {
  zemin: '#F5F1EF',
  kart: '#EBE0DB',
  vurgu: '#E7D9D3',
  nar: '#C03D2B',
  ana: '#382B29',
  metin2: '#5E5552',
  beyaz: '#FFFFFF',
} as const;

export type ThemeColors = {
  /** Ekran arka planı */
  background: string;
  /** Kart ve alan yüzeyi */
  surface: string;
  /** İçeriğin üstünde yüzen yüzeyler (alt menü, mini oynatıcı): koyu modda saydam olmayan karşılığı */
  surfaceSolid: string;
  /** İkon kutusu, seçim çubuğu, etiket */
  muted: string;
  /** Çizgi, boş ilerleme, seçili sekme zemini */
  border: string;
  /** Oynat, ilerleme, seçili ikon, hata, silme */
  accent: string;
  /** Başlık ve ana metin */
  text: string;
  /** İkincil metin, pasif ikon */
  textSecondary: string;
  /** Ana (birincil) buton zemini */
  primary: string;
  /** Ana buton üzerindeki metin */
  onPrimary: string;
  /** Alttan açılan pencerelerin arkasındaki karartma */
  overlay: string;
  /** Öne çıkan kart ("Devam et", "Bugün tekrar zamanı", davet kodu): açıkta Ana, koyuda Kart */
  inverse: string;
  /** Öne çıkan kart üzerindeki metin */
  onInverse: string;
  /** Öne çıkan kart üzerindeki ikincil metin */
  onInverseSecondary: string;
  /** Uyarı zemini (açık şikâyet, askıda etiketi) */
  dangerSoft: string;
};

export const lightColors: ThemeColors = {
  background: palette.zemin,
  surface: palette.beyaz,
  surfaceSolid: palette.beyaz,
  muted: palette.kart,
  border: palette.vurgu,
  accent: palette.nar,
  text: palette.ana,
  textSecondary: palette.metin2,
  primary: palette.ana,
  onPrimary: palette.zemin,
  overlay: 'rgba(56,43,41,0.55)',
  inverse: palette.ana,
  onInverse: palette.zemin,
  onInverseSecondary: palette.vurgu,
  dangerSoft: palette.vurgu,
};

/**
 * Bölüm 8 · Karanlık mod. Aynı 6 renk: zemin Ana, metin Zemin, vurgu Nar.
 * Kart #5E5552 %45, kenar çizgisi ve boş ilerleme Vurgu %20 (Figma 8.1–8.4).
 */
export const darkColors: ThemeColors = {
  background: palette.ana,
  surface: 'rgba(94,85,82,0.45)',
  // Ana üzerinde %45 Metin2'nin düz karşılığı
  surfaceSolid: '#493E3B',
  muted: 'rgba(231,217,211,0.12)',
  border: 'rgba(231,217,211,0.2)',
  accent: palette.nar,
  text: palette.zemin,
  textSecondary: palette.vurgu,
  primary: palette.zemin,
  onPrimary: palette.ana,
  overlay: 'rgba(0,0,0,0.6)',
  inverse: palette.kart,
  onInverse: palette.ana,
  onInverseSecondary: palette.metin2,
  dangerSoft: 'rgba(192,61,43,0.25)',
};
