import { IconBell, IconChevronLeft, IconClock, IconFlag, IconInfoCircle, IconTarget, IconUserPlus, IconUsersGroup } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useEffect } from 'react';
import { Alert, Platform, ScrollView, StyleSheet, View } from 'react-native';

import { notificationSettingsApi } from '@/api/users';
import { SafeAreaView } from 'react-native-safe-area-context';

import { IconButton, Notice, Text, Toggle } from '@/components/ui';
import { Row, Section } from '@/features/settings/Rows';
import { useSettingsStore, type NotificationPrefs } from '@/store/settings';
import { spacing, useTheme } from '@/theme';

/** 6.3 · Bildirim ayarları (türe göre aç/kapat). Sunucuyla eşitlenir: GET/PUT users/me/notification-settings. */
export default function NotificationSettingsScreen() {
  const { colors } = useTheme();
  const prefs = useSettingsStore((s) => s.notifications);
  const setAll = useSettingsStore((s) => s.setNotifications);

  // Açılışta sunucudaki tercihler alınır (başka cihazdan değişmiş olabilir).
  useEffect(() => {
    notificationSettingsApi
      .get()
      .then((p) => p && setAll(p))
      .catch(() => undefined);
  }, [setAll]);

  // Önce ekranda değişir, sunucu reddederse eski haline döner.
  const set = (k: keyof NotificationPrefs, v: boolean) => {
    const before = prefs;
    const next = { ...prefs, [k]: v };
    setAll(next);
    notificationSettingsApi
      .save(next)
      .then(setAll)
      .catch((e) => {
        setAll(before);
        Alert.alert('Ayar kaydedilemedi', e instanceof Error ? e.message : '');
      });
  };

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
          <Row icon={IconUserPlus} title="Arkadaşlık istekleri" sub="Gelen istekler ve kabul edilen isteklerin" right={<T k="friendRequests" label="Arkadaşlık istekleri" />} />
          <Row icon={IconUsersGroup} title="Gruba yeni paylaşım" right={<T k="groupShares" label="Gruba yeni paylaşım" />} last />
        </Section>
        <Section title="ÇALIŞMA">
          <Row icon={IconTarget} title="Test hazır olduğunda" right={<T k="quizReady" label="Test hazır olduğunda" />} />
          <Row icon={IconClock} title="Tekrar zamanı" sub="Bilgi kartlarının tekrar günü geldiğinde" right={<T k="reviewReminder" label="Tekrar zamanı" />} last />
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
