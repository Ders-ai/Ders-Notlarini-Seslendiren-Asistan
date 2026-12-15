import { IconChevronRight, IconSearch } from '@tabler/icons-react-native';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { useAdminUsers, type AdminUser } from '@/api/admin';
import { Avatar, Chip, Input, Text } from '@/components/ui';
import { AdminHeader } from '@/features/admin/AdminHeader';
import { useDebounced } from '@/lib/useDebounced';
import { palette, radius, spacing, useTheme } from '@/theme';

type F = 'all' | 'reported' | 'suspended';

/** 7.6 · Kullanıcılar. Kullanıcıya dokununca askıya alma / askıyı kaldırma açılır. */
export default function AdminUsers() {
  const { colors } = useTheme();
  const q = useAdminUsers();
  const [f, setF] = useState<F>('all');
  const [term, setTerm] = useState('');
  const t = useDebounced(term, 250).trim().toLocaleLowerCase('tr-TR');
  const all = q.data ?? [];
  const list = all
    .filter((u) => (f === 'all' ? true : f === 'reported' ? u.reports > 0 : u.suspended))
    .filter((u) => !t || `${u.fullName} ${u.email ?? ''}`.toLocaleLowerCase('tr-TR').includes(t));
  const active = all.filter((u) => !u.suspended).length;
  const suspended = all.length - active;

  const Status = ({ u }: { u: AdminUser }) => {
    const [bg, fg, label] = u.suspended ? [colors.dangerSoft, palette.nar, 'Askıda'] : u.role === 'Admin' ? [colors.primary, colors.onPrimary, 'Yönetici'] : [colors.border, colors.text, 'Aktif'];
    return (
      <View style={[styles.status, { backgroundColor: bg }]}>
        <Text variant="caption" style={{ color: fg, fontSize: 11 }}>
          {label}
        </Text>
      </View>
    );
  };

  const sub = (u: AdminUser) =>
    u.suspended ? `${u.reports} şikâyet` : u.note ? u.note : u.role === 'Admin' ? `Kayıt: ${new Date(u.createdAt).toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' })}` : `${u.documents} belge · ${u.shares} paylaşım`;

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      <AdminHeader title="Kullanıcılar" sub={q.data ? `${active} aktif · ${suspended} askıda` : undefined} />
      <ScrollView overScrollMode="never" contentContainerStyle={styles.body} keyboardShouldPersistTaps="handled" refreshControl={<RefreshControl refreshing={q.isRefetching} onRefresh={() => void q.refetch()} tintColor={palette.nar} colors={[palette.nar]} />}>
        <Input value={term} onChangeText={setTerm} placeholder="Ad veya e-posta ile ara" icon={<IconSearch size={18} color={colors.textSecondary} />} autoCapitalize="none" />
        <View style={styles.chips}>
          <Chip label="Tümü" active={f === 'all'} onPress={() => setF('all')} />
          <Chip label="Şikâyetli" active={f === 'reported'} onPress={() => setF('reported')} />
          <Chip label="Askıda" active={f === 'suspended'} onPress={() => setF('suspended')} />
        </View>
        {q.isLoading ? <ActivityIndicator color={palette.nar} /> : null}
        {list.map((u) => (
          <Pressable
            key={u.id}
            accessibilityRole="button"
            disabled={u.role === 'Admin'}
            onPress={() => router.push({ pathname: '/yonetim/askiya-al', params: { userId: u.id } })}
            style={styles.row}
          >
            <Avatar name={u.fullName} />
            <View style={{ flex: 1 }}>
              <View style={styles.nameRow}>
                <Text variant="label" numberOfLines={1} style={{ flexShrink: 1 }}>
                  {u.fullName}
                </Text>
                <Status u={u} />
              </View>
              <Text variant="caption" tone={u.suspended ? 'accent' : 'secondary'}>
                {sub(u)}
              </Text>
            </View>
            {u.role !== 'Admin' ? <IconChevronRight size={18} color={colors.textSecondary} /> : null}
          </Pressable>
        ))}
        {!q.isLoading && list.length === 0 ? (
          <Text tone="secondary" align="center">
            Kullanıcı bulunamadı.
          </Text>
        ) : (
          <Text variant="caption" tone="secondary" align="center">
            Kullanıcıya dokununca askıya alma ve geçmişi açılır.
          </Text>
        )}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  body: { paddingHorizontal: spacing.xl, paddingBottom: spacing.xxl, gap: spacing.md },
  chips: { flexDirection: 'row', gap: spacing.sm },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: 64 },
  nameRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  status: { paddingHorizontal: 8, height: 20, borderRadius: radius.chip, justifyContent: 'center' },
});
