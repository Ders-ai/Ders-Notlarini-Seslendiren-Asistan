import { IconBell, IconChevronLeft, IconDownload, IconGauge, IconTextSize, IconMicrophone, IconMoon, IconShare, IconShieldCheck, IconTrash } from '@tabler/icons-react-native';
import Constants from 'expo-constants';
import { router } from 'expo-router';
import { useState } from 'react';
import { Alert, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { VOICES } from '@/api/learning';
import type { PrivacyLevel } from '@/api/social';
import { useDownloads } from '@/api/users';
import { IconButton, Segmented, Text } from '@/components/ui';
import { VoiceSpeedSheet } from '@/features/player/VoiceSpeedSheet';
import { PRIVACY_LABEL, PrivacySheet } from '@/features/settings/PrivacySheet';
import { Row, Section } from '@/features/settings/Rows';
import { useAuthStore } from '@/store/auth';
import { usePlayerStore } from '@/store/player';
import { FONT_SCALES, useSettingsStore, type ThemeMode } from '@/store/settings';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

/** 6.2 · Ayarlar. Yönetim Paneli satırı yalnızca JWT'deki rol "Admin" ise görünür. */
export default function SettingsScreen() {
  const { colors } = useTheme();
  const user = useAuthStore((s) => s.user);
  const { voiceId, rate } = usePlayerStore();
  const s = useSettingsStore();
  const dl = useDownloads();
  const [voiceSheet, setVoiceSheet] = useState(false);
  const [privacySheet, setPrivacySheet] = useState(false);
  const usedMb = (dl.data ?? []).filter((d) => d.progress == null).reduce((a, d) => a + d.sizeMb, 0);
  const scaleIndex = FONT_SCALES.indexOf(s.fontScale as (typeof FONT_SCALES)[number]);

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="h3" style={{ flex: 1 }}>
          Ayarlar
        </Text>
      </View>
      <ScrollView contentContainerStyle={styles.body}>
        <Section title="DİNLEME">
          <Row icon={IconMicrophone} title="Varsayılan ses" value={VOICES.find((v) => v.id === voiceId)?.name} onPress={() => setVoiceSheet(true)} />
          <Row icon={IconGauge} title="Varsayılan hız" value={`${rate.toLocaleString('tr-TR')}×`} onPress={() => setVoiceSheet(true)} />
          <Row icon={IconDownload} title="İndirilen sesler" value={`${usedMb} MB`} onPress={() => router.push('/indirilenler')} last />
        </Section>

        <Section title="GÖRÜNÜM">
          <View style={styles.inline}>
            <View style={styles.inlineHead}>
              <IconMoon size={18} strokeWidth={1.75} color={colors.text} />
              <Text variant="label">Tema</Text>
            </View>
            <Segmented<ThemeMode>
              options={[
                { key: 'system', label: 'Sistem' },
                { key: 'light', label: 'Açık' },
                { key: 'dark', label: 'Koyu' },
              ]}
              value={s.themeMode}
              onChange={s.setThemeMode}
            />
          </View>
          <View style={[styles.inline, { borderTopWidth: StyleSheet.hairlineWidth, borderTopColor: colors.border }]}>
            <View style={styles.inlineHead}>
              <IconTextSize size={18} strokeWidth={1.75} color={colors.text} />
              <Text variant="label">Yazı boyutu</Text>
            </View>
            <View style={styles.scale} accessibilityRole="adjustable" accessibilityLabel="Yazı boyutu" accessibilityValue={{ min: 1, max: FONT_SCALES.length, now: scaleIndex + 1 }}
              accessibilityActions={[{ name: 'increment' }, { name: 'decrement' }]}
              onAccessibilityAction={(e) => {
                const i = scaleIndex + (e.nativeEvent.actionName === 'increment' ? 1 : -1);
                if (i >= 0 && i < FONT_SCALES.length) s.setFontScale(FONT_SCALES[i]);
              }}
            >
              <Text style={{ fontFamily: fonts.semibold, fontSize: 14, color: colors.text }}>A</Text>
              <View style={styles.track}>
                <View style={[styles.line, { backgroundColor: colors.border }]} />
                <View style={[styles.line, { backgroundColor: palette.nar, width: `${(scaleIndex / (FONT_SCALES.length - 1)) * 100}%` }]} />
                {FONT_SCALES.map((v, i) => (
                  <Pressable key={v} hitSlop={12} onPress={() => s.setFontScale(v)} style={[styles.stop, { left: `${(i / (FONT_SCALES.length - 1)) * 100}%` }]}>
                    <View style={[styles.knob, { backgroundColor: i <= scaleIndex ? palette.nar : colors.border }, i === scaleIndex && styles.knobActive]} />
                  </Pressable>
                ))}
              </View>
              <Text style={{ fontFamily: fonts.semibold, fontSize: 22, color: colors.text }}>A</Text>
            </View>
          </View>
        </Section>

        <Section title="BİLDİRİM VE GİZLİLİK">
          <Row icon={IconBell} title="Bildirim ayarları" onPress={() => router.push('/bildirim-ayarlari')} />
          <Row icon={IconShare} title="Varsayılan paylaşım" value={PRIVACY_LABEL[s.defaultPrivacy]} onPress={() => setPrivacySheet(true)} last />
        </Section>

        <Section>
          {user?.role === 'Admin' ? (
            <Row
              icon={IconShieldCheck}
              title="Yönetim Paneli"
              right={
                <View style={[styles.badge, { backgroundColor: palette.ana }]}>
                  <Text variant="caption" style={{ color: palette.beyaz, fontSize: 11 }}>
                    Yönetici
                  </Text>
                </View>
              }
              onPress={() => Alert.alert('Yönetim Paneli', 'Bölüm 7 ile gelecek.')}
            />
          ) : null}
          <Row icon={IconTrash} title="Hesabı sil" danger onPress={() => router.push('/hesabi-sil')} last />
        </Section>

        <Text variant="caption" tone="secondary" align="center">
          DersAI {Constants.expoConfig?.version ?? ''}
        </Text>
      </ScrollView>

      <VoiceSpeedSheet visible={voiceSheet} onClose={() => setVoiceSheet(false)} />
      <PrivacySheet
        visible={privacySheet}
        title="Varsayılan paylaşım"
        value={s.defaultPrivacy as PrivacyLevel}
        onSelect={(p) => (s.setDefaultPrivacy(p), setPrivacySheet(false))}
        onClose={() => setPrivacySheet(false)}
      />
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.xl },
  inline: { paddingVertical: spacing.md, gap: spacing.md },
  inlineHead: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  scale: { flexDirection: 'row', alignItems: 'center', gap: spacing.lg, paddingHorizontal: spacing.xs },
  track: { flex: 1, height: 28, justifyContent: 'center' },
  line: { position: 'absolute', left: 0, right: 0, height: 4, borderRadius: 2 },
  stop: { position: 'absolute', width: 24, height: 24, marginLeft: -12, alignItems: 'center', justifyContent: 'center' },
  knob: { width: 10, height: 10, borderRadius: 5 },
  knobActive: { width: 22, height: 22, borderRadius: 11, borderWidth: 3, borderColor: palette.beyaz },
  badge: { paddingHorizontal: 10, height: 24, borderRadius: radius.chip, justifyContent: 'center' },
});
