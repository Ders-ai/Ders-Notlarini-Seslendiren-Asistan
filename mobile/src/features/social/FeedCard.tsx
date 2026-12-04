import { IconDots, IconFileText, IconHeadphones, IconPlus, IconStack2, IconTarget } from '@tabler/icons-react-native';
import { memo, useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { contentLabel, type FeedItemDto } from '@/api/social';
import { Avatar, Card, IconBox, Text } from '@/components/ui';
import { timeAgo } from '@/lib/time';
import { palette, radius, spacing, useTheme } from '@/theme';

type Props = { item: FeedItemDto; onListen: (item: FeedItemDto) => void; onAdd: (item: FeedItemDto) => Promise<void>; onMore: (item: FeedItemDto) => void };

/** 5.2 · Akış kartı. "Kütüphaneme ekle" içeriğin bir kopyasını kullanıcının kitaplığına ekler. */
export const FeedCard = memo(function FeedCard({ item, onListen, onAdd, onMore }: Props) {
  const { colors } = useTheme();
  const [state, setState] = useState<'idle' | 'busy' | 'done'>('idle');
  const Icon = item.contentType === 1 ? IconFileText : item.contentType === 2 ? IconStack2 : IconTarget;
  const meta =
    item.contentType === 1
      ? [item.subject, item.level, item.durationMin ? `${item.durationMin} dk` : null].filter(Boolean).join(' · ')
      : [item.subject, `${item.itemCount} ${item.contentType === 2 ? 'kart' : 'soru'}`].filter(Boolean).join(' · ');

  return (
    <Card style={{ gap: spacing.md }}>
      <View style={styles.top}>
        <Avatar name={item.owner.displayName} size={40} />
        <View style={{ flex: 1 }}>
          <Text variant="label">{item.owner.displayName}</Text>
          <Text variant="caption" tone="secondary">
            {timeAgo(item.createdAt, true)} · {contentLabel(item.contentType)}
          </Text>
        </View>
        <Pressable accessibilityRole="button" accessibilityLabel="Diğer seçenekler" hitSlop={10} onPress={() => onMore(item)} style={styles.more}>
          <IconDots size={20} color={colors.textSecondary} />
        </Pressable>
      </View>

      <View style={[styles.content, { backgroundColor: colors.background }]}>
        <IconBox size={44} tone={item.contentType === 1 ? 'accent' : 'muted'}>
          <Icon size={20} strokeWidth={1.75} color={item.contentType === 1 ? palette.nar : colors.text} />
        </IconBox>
        <View style={{ flex: 1 }}>
          <Text variant="label" numberOfLines={2}>
            {item.title}
          </Text>
          <Text variant="caption" tone="secondary">
            {meta}
          </Text>
        </View>
      </View>

      <View style={styles.actions}>
        <Pressable accessibilityRole="button" onPress={() => onListen(item)} style={[styles.action, { borderColor: colors.border }]}>
          <IconHeadphones size={18} strokeWidth={1.75} color={colors.text} />
          <Text variant="label" numberOfLines={1}>
            Dinle
          </Text>
        </Pressable>
        <Pressable
          accessibilityRole="button"
          accessibilityState={{ disabled: state !== 'idle' }}
          disabled={state !== 'idle'}
          onPress={async () => {
            setState('busy');
            try {
              await onAdd(item);
              setState('done');
            } catch {
              setState('idle');
            }
          }}
          style={[styles.action, { backgroundColor: state === 'done' ? colors.border : colors.primary, borderColor: 'transparent' }]}
        >
          {state === 'busy' ? (
            <ActivityIndicator color={colors.onPrimary} />
          ) : (
            <>
              {state === 'idle' ? <IconPlus size={18} strokeWidth={2} color={colors.onPrimary} /> : null}
              <Text variant="label" numberOfLines={1} adjustsFontSizeToFit minimumFontScale={0.85} style={{ flexShrink: 1, color: state === 'done' ? colors.text : colors.onPrimary }}>
                {state === 'done' ? 'Kitaplığında' : 'Kitaplığa ekle'}
              </Text>
            </>
          )}
        </Pressable>
      </View>
    </Card>
  );
});

const styles = StyleSheet.create({
  top: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  more: { width: 36, height: 36, alignItems: 'center', justifyContent: 'center' },
  content: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, padding: spacing.md, borderRadius: radius.input },
  actions: { flexDirection: 'row', gap: spacing.sm },
  action: { flex: 1, paddingHorizontal: spacing.sm, flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: spacing.xs, height: 46, borderRadius: radius.button, borderWidth: 1 },
});
