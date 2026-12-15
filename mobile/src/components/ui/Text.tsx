import { Text as RNText, useWindowDimensions, type TextProps as RNTextProps } from 'react-native';

import { useSettingsStore } from '@/store/settings';
import { typography, useTheme, type TypographyVariant } from '@/theme';

export type TextProps = RNTextProps & {
  variant?: TypographyVariant;
  tone?: 'default' | 'secondary' | 'accent' | 'inverse';
  align?: 'left' | 'center' | 'right';
};

/** Uygulamadaki tüm metinler. Ayarlardaki "Yazı boyutu" (6.2) burada uygulanır; sistem yazı boyutu da ayrıca geçerlidir. */
export function Text({ variant = 'body', tone = 'default', align, style, ...rest }: TextProps) {
  const { colors } = useTheme();
  const userScale = useSettingsStore((s) => s.fontScale);
  // 360 dp'den dar telefonlarda başlıklar satıra sığsın diye yazılar biraz küçülür.
  const { width } = useWindowDimensions();
  const scale = userScale * (width < 360 ? 0.9 : 1);
  const color =
    tone === 'secondary' ? colors.textSecondary : tone === 'accent' ? colors.accent : tone === 'inverse' ? colors.onPrimary : colors.text;
  const base = typography[variant] as { fontSize: number; lineHeight: number; letterSpacing?: number };
  const scaled = scale === 1 ? null : { fontSize: base.fontSize * scale, lineHeight: base.lineHeight * scale, letterSpacing: (base.letterSpacing ?? 0) * scale };
  return <RNText maxFontSizeMultiplier={1.6} {...rest} style={[typography[variant], scaled, { color, textAlign: align }, style]} />;
}
