import { IconBan, IconCircleCheck, IconSearch, IconTrash, IconX } from '@tabler/icons-react-native';
import { useState } from 'react';
import { ActivityIndicator, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useAudit, type AuditEntry } from '@/api/admin';
import { IconBox, Input, Text } from '@/components/ui';
import { AdminHeader } from '@/features/admin/AdminHeader';
import { timeAgo } from '@/lib/time';
import { palette, spacing, useTheme } from '@/theme';

const ICON = { 1: IconTrash, 2: IconX, 3: IconBan, 4: IconCircleCheck } as const;

function when(iso: string) {
  const d = new Date(iso);
  const hm = d.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
  const t = timeAgo(iso);
  if (d.toDateString() === new Date().toDateString()) return `Bugün ${hm}`;
  if (t === 'Dün') return `Dün ${hm}`;
  return d.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' });
}

/** 7.5 · Denetim kaydı (admin_actions). Yalnızca görüntülenebilir; kayıtlar silinemez ve düzenlenemez. */
export default function AuditScreen() {
  const { colors } = useTheme();
  const q = useAudit();
  const [term, setTerm] = useState('');
  const t = term.trim().toLocaleLowerCase('tr-TR');
  const list = (q.data ?? []).filter((e: AuditEntry) => !t || `${e.title} ${e.detail} ${e.admin} ${e.reason ?? ''}`.toLocaleLowerCase('tr-TR').includes(t));

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <AdminHeader title="Denetim kaydı" sub="Yalnızca görüntülenebilir" />
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled" refreshControl={<RefreshControl refreshing={q.isRefetching} onRefresh={() => void q.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}>
        <Input value={term} onChangeText={setTerm} placeholder="Kullanıcı, içerik veya yönetici ara" icon={<IconSearch size={18} color={colors.textSecondary} />} autoCapitalize="none" />
        {q.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
        {list.map((e, i) => {
          const Icon = ICON[e.action];
          const bad = e.action === 1 || e.action === 3;
          return (
            <View key={e.id} style={styles.item}>
              <View style={styles.rail}>
                <IconBox size={40} tone={bad ? 'accent' : 'muted'}>
                  <Icon size={18} strokeWidth={1.75} color={bad ? palette.nar : colors.text} />
                </IconBox>
                {i < list.length - 1 ? <View style={[styles.line, { backgroundColor: colors.border }]} /> : null}
              </View>
              <View style={{ flex: 1, paddingBottom: spacing.lg, gap: 2 }}>
                <Text variant="label">{e.title}</Text>
                <Text variant="caption">{e.detail}</Text>
                {e.reason ? (
                  <Text variant="caption" tone="secondary">
                    Gerekçe: {e.reason}
                  </Text>
                ) : null}
                <Text variant="caption" tone="secondary">
                  {e.admin} · {when(e.createdAt)}
                </Text>
              </View>
            </View>
          );
        })}
        {!q.isLoading && list.length === 0 ? (
          <Text tone="secondary" align="center">
            Kayıt bulunamadı.
          </Text>
        ) : null}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.md },
  item: { flexDirection: 'row', gap: spacing.md },
  rail: { alignItems: 'center' },
  line: { flex: 1, width: 2, marginTop: 4 },
});
