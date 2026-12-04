import { Canvas, createPicture, Picture, Skia } from '@shopify/react-native-skia';
import { useIsFocused } from 'expo-router';
import { useEffect, useMemo } from 'react';
import { AppState } from 'react-native';
import { useDerivedValue, useFrameCallback, useSharedValue, type SharedValue } from 'react-native-reanimated';

import { palette } from '@/theme';

export type VoiceCloudMode = 'calm' | 'speak';

type Props = {
  size?: number;
  dots?: number;
  dark?: boolean;
  /** calm: yavaş dönüp nefes alır · speak: konuşuyormuş gibi dalgalanır. */
  mode?: VoiceCloudMode;
  /** 0–1 arası anlık ses düzeyi (oynatıcı bağlanınca verilecek). Verilmezse mode'a göre taklit edilir. */
  level?: SharedValue<number>;
};

/**
 * Ses bulutu — küre şeklinde, kendi ekseninde dönen nokta bulutu (Figma "Bölüm 9 · Ses bulutu").
 * Skia + Reanimated ile UI iş parçacığında çizilir; JS tarafını yormaz.
 */
export function VoiceCloud({ size = 200, dots = 260, dark = false, mode = 'calm', level }: Props) {
  // Noktalar bir kez üretilir: küre içinde rastgele (x, y, z), sabit tohumla her seferinde aynı.
  const base = useMemo(() => {
    let seed = 7;
    const rnd = () => ((seed = (seed * 16807) % 2147483647) - 1) / 2147483646;
    const out: number[] = [];
    for (let i = 0; i < dots; i++) {
      const u = rnd() * 2 - 1;
      const t = rnd() * Math.PI * 2;
      const r = Math.cbrt(rnd());
      const s = Math.sqrt(1 - u * u);
      out.push(r * s * Math.cos(t), r * u, r * s * Math.sin(t), rnd(), rnd() * Math.PI * 2);
    }
    return out;
  }, [dots]);

  const colors = useMemo(
    () => (dark ? [palette.zemin, palette.vurgu, palette.nar] : [palette.vurgu, palette.nar, palette.ana]).map((c) => Skia.Color(c)),
    [dark],
  );

  const time = useSharedValue(0);
  const speaking = useSharedValue(mode === 'speak' ? 1 : 0);
  useEffect(() => {
    speaking.value = mode === 'speak' ? 1 : 0;
  }, [mode, speaking]);

  const frame = useFrameCallback((f) => {
    time.value += (f.timeSincePreviousFrame ?? 16) / 1000;
  });

  // Ekran görünmüyorken (başka sekme / üstte başka sayfa / uygulama arka planda) animasyon durur;
  // böylece diğer ekranlardaki kaydırma için kare kaybı olmaz.
  const focused = useIsFocused();
  useEffect(() => {
    frame.setActive(focused && AppState.currentState === 'active');
    const sub = AppState.addEventListener('change', (st) => frame.setActive(focused && st === 'active'));
    return () => sub.remove();
  }, [focused, frame]);

  const picture = useDerivedValue(() => {
    const t = time.value;
    const sp = speaking.value;
    // Ses düzeyi: dışarıdan gelirse onu, yoksa konuşma ritmini taklit eden dalga.
    const lvl = level ? level.value : sp * (0.45 + 0.35 * Math.sin(t * 7.3) * Math.sin(t * 2.1) + 0.2 * Math.sin(t * 13.7));
    const rot = t * (0.25 + sp * 0.35);
    const cosR = Math.cos(rot);
    const sinR = Math.sin(rot);
    const breathe = 1 + 0.03 * Math.sin(t * 1.4);
    const R = size * 0.44 * breathe;
    const c = size / 2;
    const paint = Skia.Paint();
    paint.setAntiAlias(true);

    return createPicture((canvas) => {
      for (let i = 0; i < base.length; i += 5) {
        const x0 = base[i], y0 = base[i + 1], z0 = base[i + 2], rnd = base[i + 3], ph = base[i + 4];
        // Konuşurken her nokta merkezden dışa doğru kendi fazında titrer.
        const pulse = 1 + lvl * 0.18 * Math.sin(t * 9 + ph);
        const x = (x0 * cosR - z0 * sinR) * pulse;
        const z = (x0 * sinR + z0 * cosR) * pulse;
        const y = y0 * pulse;
        const depth = (z + 1) / 2;
        const ci = depth > 0.62 ? 1 : rnd < 0.5 ? 0 : 2;
        paint.setColor(colors[ci]);
        paint.setAlphaf(Math.max(0.15, Math.min(1, 0.3 + depth * 0.7)));
        const persp = 0.85 + depth * 0.3;
        canvas.drawCircle(c + x * R * persp, c + y * R * persp, (0.7 + depth * 2.8) * (size / 200), paint);
      }
    });
  });

  return (
    <Canvas style={{ width: size, height: size }} accessibilityElementsHidden importantForAccessibility="no-hide-descendants">
      <Picture picture={picture} />
    </Canvas>
  );
}
