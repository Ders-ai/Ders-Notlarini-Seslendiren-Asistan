import type { TextStyle } from 'react-native';

/** Yüklenen yazı tipi adları (app/_layout.tsx içinde useFonts ile yüklenir). */
export const fonts = {
  serif: 'Fraunces_600SemiBold',
  serifMedium: 'Fraunces_500Medium',
  regular: 'Manrope_400Regular',
  medium: 'Manrope_500Medium',
  semibold: 'Manrope_600SemiBold',
  bold: 'Manrope_700Bold',
} as const;

/** Figma'daki 270 px çizimler 390 px ekrana göre ölçeklenmiş değerlerdir. */
export const typography = {
  // Fraunces büyük boyda hafif sıkı aralıkla daha zarif durur; küçük başlıkta 500 kalınlık daha yumuşak.
  h1: { fontFamily: fonts.serif, fontSize: 32, lineHeight: 38, letterSpacing: -0.6 },
  h2: { fontFamily: fonts.serif, fontSize: 24, lineHeight: 30, letterSpacing: -0.35 },
  h3: { fontFamily: fonts.serifMedium, fontSize: 20, lineHeight: 26, letterSpacing: -0.2 },
  body: { fontFamily: fonts.regular, fontSize: 16, lineHeight: 24 },
  bodyStrong: { fontFamily: fonts.semibold, fontSize: 16, lineHeight: 24 },
  label: { fontFamily: fonts.semibold, fontSize: 15, lineHeight: 20, letterSpacing: 0.1 },
  // Küçük yazıda 500 kalınlık ve çok hafif açık aralık okunurluğu artırır.
  caption: { fontFamily: fonts.medium, fontSize: 13, lineHeight: 18, letterSpacing: 0.1 },
  overline: { fontFamily: fonts.bold, fontSize: 11, lineHeight: 16, letterSpacing: 1.6 },
} satisfies Record<string, TextStyle>;

export type TypographyVariant = keyof typeof typography;
