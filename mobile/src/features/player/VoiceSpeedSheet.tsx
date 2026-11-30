import { IconMicrophone, IconPlayerPlay } from '@tabler/icons-react-native';
import * as Speech from 'expo-speech';
import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { learningApi, SPEEDS, VOICES } from '@/api/learning';
import { Card, IconBox, Sheet, Text, Toggle } from '@/components/ui';
import { usePlayerStore } from '@/store/player';
import { palette, radius, spacing, useTheme } from '@/theme';

const fmt = (r: number) => `${String(r).replace('.', ',')}×`;

/** 3.3 · Ses ve hız seçimi — Emel / Ahmet, 0,5×–2×; istenirse varsayılan olarak kaydedilir (PUT users/me). */
export function VoiceSpeedSheet({ visible, onClose }: { visible: boolean; onClose: () => void }) {
  const { colors } = useTheme();
  const { voiceId, rate, setVoice, setRate } = usePlayerStore();
  const [saveDefault, setSaveDefault] = useState(true);

  const close = () => {
    if (saveDefault) learningApi.updatePreferences(voiceId, rate);
    onClose();
  };

  return (
    <Sheet visible={visible} onClose={close}>
      <Text variant="h2">Ses ve hız</Text>
      <Text variant="overline" tone="secondary">
        SES
      </Text>
      <View style={styles.voices}>
        {VOICES.map((v, i) => {
          const active = v.id === voiceId;
          return (
            <Pressable key={v.id} accessibilityRole="radio" accessibilityState={{ selected: active }} onPress={() => setVoice(v.id)} style={{ flex: 1 }}>
              <Card selected={active} style={styles.voice}>
                <View style={styles.voiceTop}>
                  <IconBox size={40} tone={active ? 'accent' : 'muted'}>
                    <IconMicrophone size={18} strokeWidth={1.75} color={active ? palette.nar : colors.textSecondary} />
                  </IconBox>
                  <View style={[styles.radio, { borderColor: active ? palette.nar : colors.border }]}>{active ? <View style={styles.radioDot} /> : null}</View>
                </View>
                <Text variant="label">{v.name}</Text>
                <Text variant="caption" tone="secondary">
                  {v.gender} · {v.locale}
                </Text>
                <Pressable
                  accessibilityRole="button"
                  hitSlop={8}
                  onPress={() => Speech.speak('Merhaba, ders notlarını ben okuyacağım.', { language: 'tr-TR', pitch: i === 1 ? 0.85 : 1.05, rate })}
                  style={styles.sample}
                >
                  <IconPlayerPlay size={14} color={colors.text} />
                  <Text variant="caption">Örnek dinle</Text>
                </Pressable>
              </Card>
            </Pressable>
          );
        })}
      </View>

      <Text variant="overline" tone="secondary">
        HIZ
      </Text>
      <View style={styles.speeds}>
        {SPEEDS.map((s) => {
          const active = s === rate;
          return (
            <Pressable
              key={s}
              accessibilityRole="radio"
              accessibilityState={{ selected: active }}
              onPress={() => setRate(s)}
              style={[styles.speed, active ? { backgroundColor: colors.primary, borderColor: colors.primary } : { borderColor: colors.border, backgroundColor: colors.surface }]}
            >
              <Text variant="caption" style={{ color: active ? colors.onPrimary : colors.textSecondary }}>
                {fmt(s)}
              </Text>
            </Pressable>
          );
        })}
      </View>

      <View style={styles.row}>
        <Text variant="body">Varsayılan olarak kaydet</Text>
        <Toggle value={saveDefault} onValueChange={setSaveDefault} accessibilityLabel="Varsayılan olarak kaydet" />
      </View>
    </Sheet>
  );
}

const styles = StyleSheet.create({
  voices: { flexDirection: 'row', gap: spacing.md },
  voice: { gap: 2 },
  voiceTop: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'flex-start', marginBottom: spacing.sm },
  radio: { width: 22, height: 22, borderRadius: 11, borderWidth: 1.5, alignItems: 'center', justifyContent: 'center' },
  radioDot: { width: 12, height: 12, borderRadius: 6, backgroundColor: palette.nar },
  sample: { flexDirection: 'row', alignItems: 'center', gap: 4, marginTop: spacing.sm },
  speeds: { flexDirection: 'row', gap: 6 },
  speed: { flex: 1, height: 40, borderRadius: radius.chip, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  row: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
});
