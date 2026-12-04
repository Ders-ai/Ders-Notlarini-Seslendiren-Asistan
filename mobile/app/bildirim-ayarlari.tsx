import { IconBell, IconChevronLeft, IconClock, IconFlag, IconInfoCircle, IconTarget, IconUserCheck, IconUserPlus, IconUsersGroup } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { Platform, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { IconButton, Notice, Text, Toggle } from '@/components/ui';
import { Row, Section } from '@/features/settings/Rows';
import { useSettingsStore, type NotificationPrefs } from '@/store/settings';
import { spacing, useTheme } from '@/theme';

/** 6.3 · Bildirim ayarları (türe göre aç/kapat). Tercihler cihazda tutulur; backend uç noktası gelince eşitlenecek. */
export default function NotificationSettingsScreen() {
  const { colors } = useTheme();
  const prefs = useSettingsStore((s) => s.notifications);
  const set = useSettingsStore((s) => s.setNotification);

  const T = ({ k, label }: { k: keyof NotificationPrefs; label: string }) => (
    <Toggle value={prefs[k]} onValueChange={(v) => set(k, v)} accessibilityLabel={label} />
  );

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="h3" style={{ flex: 1 }}>
          Bildirim ayarları
        </Text>
      </View>
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body}>
        <Text tone="secondary">Hangi durumlarda bildirim almak istediğini seç.</Text>
        <Section title="SOSYAL">
          <Row icon={IconUserPlus} title="Arkadaşlık istekleri" right={<T k="friendRequests" label="Arkadaşlık istekleri" />} />
          <Row icon={IconUserCheck} title="İsteğin kabul edildiğinde" right={<T k="requestAccepted" label="İsteğin kabul edildiğinde" />} />
          <Row icon={IconUsersGroup} title="Gruba yeni paylaşım" right={<T k="groupShares" label="Gruba yeni paylaşım" />} last />
        </Section>
        <Section title="ÇALIŞMA">
          <Row icon={IconTarget} title="Test hazır olduğunda" right={<T k="quizReady" label="Test hazır olduğunda" />} />
          <Row icon={IconClock} title="Tekrar zamanı" sub="8. hafta · aralıklı tekrar" right={<T k="reviewReminder" label="Tekrar zamanı" />} last />
        </Section>
        <Section title="HESAP">
          <Row icon={IconFlag} title="Şikâyet sonuçları" right={<T k="reportResults" label="Şikâyet sonuçları" />} last />
        </Section>
        {Platform.OS === 'ios' ? (
          <Notice icon={<IconInfoCircle size={18} color={colors.textSecondary} />}>iPhone'da bildirimler uygulama içinde gösterilir.</Notice>
        ) : (
          <Notice icon={<IconBell size={18} color={colors.textSecondary} />}>Bildirimleri tamamen kapatmak için telefonun Ayarlar › Uygulamalar › DersAI bölümünü kullan.</Notice>
        )}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.xl },
});
