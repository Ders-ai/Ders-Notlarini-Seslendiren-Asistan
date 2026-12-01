import { IconCheck, IconFileText, IconLock, IconStack2, IconTarget, IconUsers, IconUsersGroup, IconWorld } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useState, type ComponentType } from 'react';
import { Alert, Pressable, StyleSheet, View } from 'react-native';

import { Privacy, socialApi, useGroups, type PrivacyLevel, type SharedContentType } from '@/api/social';
import { Button, Chip, IconBox, Sheet, Text } from '@/components/ui';
import { useSettingsStore } from '@/store/settings';
import { palette, radius, spacing, useTheme } from '@/theme';

export type ShareTarget = { type: SharedContentType; id: string; title: string; meta: string };
type IconT = ComponentType<{ size?: number; strokeWidth?: number; color?: string }>;

const OPTIONS: { value: PrivacyLevel; title: string; sub: string; icon: IconT }[] = [
  { value: Privacy.Private, title: 'Özel', sub: 'Yalnızca sen', icon: IconLock },
  { value: Privacy.Friends, title: 'Arkadaşlar', sub: 'Kabul ettiğin arkadaşlar', icon: IconUsers },
  { value: Privacy.Group, title: 'Grup', sub: 'Seçtiğin grubun üyeleri', icon: IconUsersGroup },
  { value: Privacy.Public, title: 'Herkese açık', sub: 'Tüm kullanıcılar', icon: IconWorld },
];

/** 5.1 · Paylaş penceresi. Gizlilik dört seviyedir; "Grup" seçilince grup seçimi zorunludur. */
export function ShareSheet({ target, onClose }: { target: ShareTarget | null; onClose: () => void }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const groups = useGroups();
  const defaultPrivacy = useSettingsStore((s) => s.defaultPrivacy) as PrivacyLevel;
  const [privacy, setPrivacy] = useState<PrivacyLevel>(Privacy.Friends);
  const [groupId, setGroupId] = useState<string | undefined>();
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (target) (setPrivacy(defaultPrivacy), setGroupId(undefined));
  }, [target, defaultPrivacy]);

  const TypeIcon = target?.type === 1 ? IconFileText : target?.type === 3 ? IconTarget : IconStack2;

  const submit = async () => {
    if (!target) return;
    setBusy(true);
    try {
      await socialApi.share(target.type, target.id, privacy, privacy === Privacy.Group ? groupId : undefined);
      qc.invalidateQueries({ queryKey: ['feed'] });
      onClose();
      Alert.alert('Paylaşıldı', privacy === Privacy.Private ? 'İçerik yalnızca sana görünür.' : 'İçerik akışta görünecek.');
    } catch (e) {
      Alert.alert('Paylaşılamadı', e instanceof Error ? e.message : '');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Sheet visible={!!target} onClose={onClose}>
      <Text variant="h2">Paylaş</Text>
      {target ? (
        <View style={[styles.item, { backgroundColor: colors.background }]}>
          <IconBox size={44}>
            <TypeIcon size={20} strokeWidth={1.75} color={colors.text} />
          </IconBox>
          <View style={{ flex: 1 }}>
            <Text variant="label" numberOfLines={1}>
              {target.title}
            </Text>
            <Text variant="caption" tone="secondary">
              {target.meta}
            </Text>
          </View>
        </View>
      ) : null}

      <View accessibilityRole="radiogroup" style={{ gap: spacing.xs }}>
        {OPTIONS.map((o) => {
          const sel = privacy === o.value;
          return (
            <View key={o.value}>
              <Pressable
                accessibilityRole="radio"
                accessibilityState={{ selected: sel }}
                onPress={() => setPrivacy(o.value)}
                style={[styles.row, sel && { backgroundColor: colors.background }]}
              >
                <o.icon size={22} strokeWidth={1.75} color={sel ? palette.nar : colors.textSecondary} />
                <View style={{ flex: 1 }}>
                  <Text variant="label">{o.title}</Text>
                  <Text variant="caption" tone="secondary">
                    {o.sub}
                  </Text>
                </View>
                <View style={[styles.radio, { borderColor: sel ? palette.nar : colors.border }, sel && { backgroundColor: palette.nar }]}>
                  {sel ? <IconCheck size={14} strokeWidth={2.5} color={palette.beyaz} /> : null}
                </View>
              </Pressable>
              {o.value === Privacy.Group && sel ? (
                <View style={styles.groups}>
                  {(groups.data ?? []).map((g) => (
                    <Chip key={g.id} label={g.name} active={groupId === g.id} onPress={() => setGroupId(g.id)} />
                  ))}
                  {groups.data?.length === 0 ? (
                    <Text variant="caption" tone="secondary">
                      Henüz bir grubun yok.
                    </Text>
                  ) : null}
                </View>
              ) : null}
            </View>
          );
        })}
      </View>

      <Button title="Paylaş" loading={busy} disabled={privacy === Privacy.Group && !groupId} onPress={submit} />
    </Sheet>
  );
}

const styles = StyleSheet.create({
  item: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, padding: spacing.md, borderRadius: radius.card },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.md, paddingVertical: spacing.sm, minHeight: 60, borderRadius: radius.input },
  radio: { width: 24, height: 24, borderRadius: 12, borderWidth: 1.5, alignItems: 'center', justifyContent: 'center' },
  groups: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, paddingLeft: 50, paddingBottom: spacing.sm },
});
