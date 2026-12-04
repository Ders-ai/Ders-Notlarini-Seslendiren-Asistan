import { IconChevronLeft, IconInfoCircle, IconSearch, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { socialApi, useUserSearch, type UserSearchDto } from '@/api/social';
import { Avatar, IconButton, Input, Notice, Text } from '@/components/ui';
import { useDebounced } from '@/lib/useDebounced';
import { palette, radius, spacing, useTheme } from '@/theme';

/** 5.5 · Kullanıcı ara. En az 2 harf, 300 ms gecikmeli arama; e-postalar sonuçlarda gösterilmez. */
export default function UserSearchScreen() {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [q, setQ] = useState('');
  const term = useDebounced(q, 300);
  const res = useUserSearch(term);
  const [sending, setSending] = useState<string | null>(null);

  const send = async (u: UserSearchDto) => {
    setSending(u.id);
    try {
      await socialApi.sendRequest(u.id);
      qc.invalidateQueries({ queryKey: ['userSearch'] });
      qc.invalidateQueries({ queryKey: ['friends'] });
    } finally {
      setSending(null);
    }
  };

  const Action = ({ u }: { u: UserSearchDto }) => {
    if (sending === u.id) return <ActivityIndicator color={palette.nar} />;
    if (u.relation === 'friend') return <Tag text="Arkadaşsınız" />;
    if (u.relation === 'outgoing') return <Tag text="İstek gönderildi" />;
    if (u.relation === 'incoming') return <Tag text="Sana istek gönderdi" />;
    return (
      <Pressable accessibilityRole="button" accessibilityLabel={`${u.fullName} kişisine arkadaşlık isteği gönder`} onPress={() => send(u)} style={[styles.btn, { backgroundColor: colors.primary }]}>
        <Text variant="label" style={{ color: colors.onPrimary }}>
          İstek
        </Text>
      </Pressable>
    );
  };

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <View style={styles.header}>
        <IconButton label="Geri" onPress={() => router.back()}>
          <IconChevronLeft size={22} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="h3" style={{ flex: 1 }}>
          Arkadaş ekle
        </Text>
      </View>
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled">
        <Input
          value={q}
          onChangeText={setQ}
          placeholder="Ad veya e-posta ile ara"
          autoFocus
          autoCapitalize="none"
          autoCorrect={false}
          returnKeyType="search"
          icon={<IconSearch size={18} color={colors.textSecondary} />}
          right={
            q ? (
              <Pressable accessibilityRole="button" accessibilityLabel="Aramayı temizle" hitSlop={10} onPress={() => setQ('')}>
                <IconX size={18} color={colors.textSecondary} />
              </Pressable>
            ) : undefined
          }
        />
        {res.isFetching ? <ActivityIndicator color={palette.nar} /> : null}
        {term.trim().length >= 2 && res.data?.length === 0 && !res.isFetching ? (
          <Text tone="secondary" align="center">
            "{term}" için kimse bulunamadı.
          </Text>
        ) : null}
        {res.data?.map((u) => (
          <View key={u.id} style={styles.row}>
            <Avatar name={u.fullName} />
            <View style={{ flex: 1 }}>
              <Text variant="label">{u.fullName}</Text>
              {u.university || u.mutual ? (
                <Text variant="caption" tone="secondary">
                  {u.university ?? u.mutual}
                </Text>
              ) : null}
            </View>
            <Action u={u} />
          </View>
        ))}
        <Notice icon={<IconInfoCircle size={18} color={colors.textSecondary} />}>Arama sonuçlarında e-posta adresleri gösterilmez.</Notice>
      </ScrollView>
    </SafeAreaView>
  );
}

function Tag({ text }: { text: string }) {
  const { colors } = useTheme();
  return (
    <View style={[styles.tag, { borderColor: colors.border }]}>
      <Text variant="caption" tone="secondary">
        {text}
      </Text>
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  body: { padding: spacing.xl, gap: spacing.lg },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 56 },
  btn: { height: 38, paddingHorizontal: spacing.lg, borderRadius: radius.chip, justifyContent: 'center' },
  tag: { height: 32, paddingHorizontal: spacing.md, borderRadius: radius.chip, borderWidth: 1, justifyContent: 'center' },
});
