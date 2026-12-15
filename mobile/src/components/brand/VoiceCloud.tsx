import { Canvas, createPicture, Picture, Skia, TileMode } from '@shopify/react-native-skia';
import { useIsFocused } from 'expo-router';
import { useEffect, useMemo } from 'react';
import { AppState } from 'react-native';
import { useDerivedValue, useFrameCallback, useSharedValue, withTiming, type SharedValue } from 'react-native-reanimated';

import { palette, useTheme } from '@/theme';

export type VoiceCloudMode = 'calm' | 'speak';

type Props = {
  size?: number;
  dots?: number;
  dark?: boolean;
  /** calm: yavaş dönüp nefes alır · speak: konuşuyormuş gibi dalgalanır. */
  mode?: VoiceCloudMode;
  /** 0–1 arası anlık ses düzeyi. Verilmezse mode'a göre konuşma ritmi taklit edilir. */
  level?: SharedValue<number>;
};

/** Derinliğe göre renk basamakları (arkadan öne). Kare başına renk üretmemek için önceden hesaplanır. */
const STEPS = 8;
function ramp(from: string, to: string, n: number): string[] {
  const h = (s: string) => [1, 3, 5].map((i) => parseInt(s.slice(i, i + 2), 16));
  const a = h(from);
  const b = h(to);
  return Array.from({ length: n }, (_, k) => {
    const t = Math.pow(k / (n - 1), 1.4);
    return `#${a.map((v, i) => Math.round(v + (b[i]! - v) * t).toString(16).padStart(2, '0')).join('')}`;
  });
}

/**
 * Ses bulutu — eğik eksende dönen, noktalardan oluşan küre (Figma "Bölüm 9 · Ses bulutu").
 * Noktaların çoğu küre yüzeyine eşit aralıkla (Fibonacci) dizilir, böylece şekil net bir küre olarak okunur;
 * bir kısmı içeride kalıp hacim verir. Arkadaki noktalar küçük ve soluk, öndekiler büyük ve nar rengindedir.
 * Konuşurken merkezden dışa yayılan bir ses dalgası küreyi nefes alır gibi açıp kapatır; arkada yumuşak bir hale vardır.
 * Skia + Reanimated ile UI iş parçacığında çizilir; ekran görünmezken durur.
 */
export function VoiceCloud({ size = 200, dots = 380, dark: darkProp, mode = 'calm', level }: Props) {
  // Koyu modda renkler kendiliğinden koyu temaya göre seçilir (istenirse dark ile zorlanabilir).
  const theme = useTheme();
  const dark = darkProp ?? theme.dark;
  // [x, y, z, renk tohumu, faz, yarıçap] — sabit tohumla her açılışta aynı küre.
  const base = useMemo(() => {
    let seed = 11;
    const rnd = () => ((seed = (seed * 16807) % 2147483647) - 1) / 2147483646;
    const out: number[] = [];
    const shell = Math.round(dots * 0.78);
    const golden = Math.PI * (3 - Math.sqrt(5));
    for (let i = 0; i < shell; i++) {
      const y = 1 - (2 * (i + 0.5)) / shell;
      const r = Math.sqrt(1 - y * y);
      const th = golden * i;
      out.push(r * Math.cos(th), y, r * Math.sin(th), rnd(), rnd() * Math.PI * 2, 1);
    }
    for (let i = shell; i < dots; i++) {
      const u = rnd() * 2 - 1;
      const th = rnd() * Math.PI * 2;
      const rr = 0.35 + 0.5 * Math.cbrt(rnd());
      const s = Math.sqrt(1 - u * u);
      out.push(rr * s * Math.cos(th), rr * u, rr * s * Math.sin(th), rnd(), rnd() * Math.PI * 2, rr);
    }
    return out;
  }, [dots]);

  // Ana renk: arka (soluk) → ön (nar). Vurgu noktaları: koyu temada Zemin, açık temada Ana.
  const colors = useMemo(() => {
    const back = dark ? palette.metin2 : palette.vurgu;
    return {
      main: ramp(back, palette.nar, STEPS).map((c) => Skia.Color(c)),
      accent: ramp(back, dark ? palette.zemin : palette.ana, STEPS).map((c) => Skia.Color(c)),
    };
  }, [dark]);

  const halo = useMemo(
    () =>
      Skia.Shader.MakeRadialGradient(
        { x: size / 2, y: size / 2 },
        size * 0.5,
        [Skia.Color(dark ? 'rgba(192,61,43,0.26)' : 'rgba(192,61,43,0.14)'), Skia.Color('rgba(192,61,43,0)')],
        [0, 1],
        TileMode.Clamp,
      ),
    [size, dark],
  );

  const time = useSharedValue(0);
  const speaking = useSharedValue(mode === 'speak' ? 1 : 0);
  useEffect(() => {
    // Sakin ↔ konuşma geçişi yumuşak olsun.
    speaking.value = withTiming(mode === 'speak' ? 1 : 0, { duration: 450 });
  }, [mode, speaking]);

  const frame = useFrameCallback((f) => {
    time.value += (f.timeSincePreviousFrame ?? 16) / 1000;
  });

  const focused = useIsFocused();
  useEffect(() => {
    frame.setActive(focused && AppState.currentState === 'active');
    const sub = AppState.addEventListener('change', (st) => frame.setActive(focused && st === 'active'));
    return () => sub.remove();
  }, [focused, frame]);

  const picture = useDerivedValue(() => {
    const t = time.value;
    const sp = speaking.value;
    const lvl = level ? level.value : sp * (0.55 + 0.3 * Math.sin(t * 5.1) * Math.sin(t * 1.7) + 0.15 * Math.sin(t * 11.3));
    const rot = t * (0.22 + sp * 0.25);
    const cosR = Math.cos(rot);
    const sinR = Math.sin(rot);
    const tilt = 0.42; // ekseni hafif eğik: küre üç boyutlu okunur
    const cosT = Math.cos(tilt);
    const sinT = Math.sin(tilt);
    const R = size * 0.4 * (1 + 0.025 * Math.sin(t * 1.3) + lvl * 0.03);
    const c = size / 2;
    const unit = size / 200;
    const paint = Skia.Paint();
    paint.setAntiAlias(true);
    const glow = Skia.Paint();
    glow.setShader(halo);
    glow.setAlphaf(0.75 + lvl * 0.25);

    return createPicture((canvas) => {
      canvas.drawCircle(c, c, size * 0.5, glow);
      // İki geçiş: önce arka yarı, sonra ön yarı (öndeki noktalar arkadakilerin üstünde kalsın).
      for (let pass = 0; pass < 2; pass++) {
        for (let i = 0; i < base.length; i += 6) {
          const x0 = base[i]!, y0 = base[i + 1]!, z0 = base[i + 2]!, seedC = base[i + 3]!, ph = base[i + 4]!, rr = base[i + 5]!;
          const lat = Math.atan2(y0, Math.sqrt(x0 * x0 + z0 * z0));
          // Merkezden dışa ilerleyen ses dalgası + küçük titreşim.
          const wave = 1 + lvl * 0.1 * Math.sin(t * 7 - rr * 6 + lat * 2.5) + lvl * 0.04 * Math.sin(t * 13 + ph);
          const x1 = x0 * cosR - z0 * sinR;
          const z1 = x0 * sinR + z0 * cosR;
          const y2 = y0 * cosT - z1 * sinT;
          const z2 = y0 * sinT + z1 * cosT;
          const depth = Math.max(0, Math.min(1, (z2 * wave + 1) / 2));
          if ((pass === 0) !== (depth < 0.5)) continue;
          const step = Math.min(STEPS - 1, Math.floor(depth * STEPS));
          paint.setColor(seedC < 0.12 ? colors.accent[step]! : colors.main[step]!);
          paint.setAlphaf(0.18 + 0.82 * Math.pow(depth, 1.3));
          const persp = 0.82 + depth * 0.36;
          const rad = (0.55 + depth * 2.4) * unit * (rr > 0.99 ? 1 : 0.8);
          canvas.drawCircle(c + x1 * wave * R * persp, c + y2 * wave * R * persp, rad, paint);
        }
      }
    });
  });

  return (
    <Canvas style={{ width: size, height: size }} accessibilityElementsHidden importantForAccessibility="no-hide-descendants">
      <Picture picture={picture} />
    </Canvas>
  );
}
