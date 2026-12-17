import { IconChevronDown, IconChevronUp } from '@tabler/icons-react-native';
import { memo, useEffect, useRef } from 'react';
import { Pressable, ScrollView, StyleSheet, useWindowDimensions, View, type ScrollViewInstance } from 'react-native';

import { Card, Text } from '@/components/ui';
import { useSettingsStore } from '@/store/settings';
import { spacing, typography, useTheme } from '@/theme';

type Props = {
  sentences: string[];
  index: number;
  highlight: boolean;
  expanded: boolean;
  /** Büyük hâlin yüksekliği (ekranda kalan alana göre). */
  expandedHeight: number;
  onToggle: () => void;
};

const LINES = 4;

/**
 * Okunan metin. Yalnızca dokununca büyür ya da küçülür; cümle değişince boyutu değişmez.
 * Küçük: okunan cümle (en fazla 4 satır) ve sonrakinin ilk satırı. Büyük: bölümün tamamı, okunan cümleye kayar.
 */
export const Transcript = memo(function Transcript({ sentences, index, highlight, expanded, expandedHeight, onToggle }: Props) {
  const { colors } = useTheme();
  const { fontScale, width } = useWindowDimensions();
  const userScale = useSettingsStore((s) => s.fontScale);
  // Text bileşeniyle aynı ölçek: küçük hâlin yüksekliği yazı boyutuna göre sabit kalır.
  const scale = userScale * (width < 360 ? 0.9 : 1) * Math.min(fontScale, 1.6);
  const bodyHeight = Math.ceil(typography.body.lineHeight * LINES * scale) + 8;
  const captionHeight = Math.ceil(typography.caption.lineHeight * scale);

  const scroll = useRef<ScrollViewInstance>(null);
  const tops = useRef<Record<number, number>>({});
  const current = useRef(index);
  current.current = index;
  const follow = (animated: boolean) => {
    const y = tops.current[current.current];
    if (y != null) scroll.current?.scrollTo({ y: Math.max(0, y - 48), animated });
  };
  useEffect(() => {
    if (expanded) follow(true);
  }, [index, expanded]);

  const mark = highlight ? { backgroundColor: colors.border } : undefined;
  const a11y = { accessibilityRole: 'button', accessibilityLabel: expanded ? 'Metni küçült' : 'Metni büyüt', accessibilityState: { expanded } } as const;

  if (expanded) {
    return (
      <Card padded={false} style={[styles.card, { height: expandedHeight }]}>
        <ScrollView ref={scroll} nestedScrollEnabled overScrollMode="never" contentContainerStyle={styles.pad}>
          <Pressable {...a11y} onPress={onToggle}>
            {sentences.map((s, i) => (
              <View
                key={i}
                onLayout={(e) => {
                  tops.current[i] = e.nativeEvent.layout.y;
                  if (i === current.current) follow(false);
                }}
                style={[styles.line, i === index && mark]}
              >
                <Text variant="body" tone={i === index ? 'default' : 'secondary'}>
                  {s}
                </Text>
              </View>
            ))}
          </Pressable>
        </ScrollView>
        <View style={styles.hint} pointerEvents="none">
          <IconChevronUp size={16} color={colors.textSecondary} />
        </View>
      </Card>
    );
  }

  return (
    <Pressable {...a11y} accessibilityHint={sentences[index]} onPress={onToggle} style={styles.card}>
      <Card>
        <View style={[styles.line, { height: bodyHeight }, mark]}>
          <Text variant="body" numberOfLines={LINES}>
            {sentences[index] ?? ''}
          </Text>
        </View>
        <View style={{ height: captionHeight, marginTop: spacing.sm }}>
          <Text variant="caption" tone="secondary" numberOfLines={1}>
            {sentences[index + 1] ?? ''}
          </Text>
        </View>
        <View style={styles.hint} pointerEvents="none">
          <IconChevronDown size={16} color={colors.textSecondary} />
        </View>
      </Card>
    </Pressable>
  );
});

const styles = StyleSheet.create({
  card: { alignSelf: 'stretch' },
  pad: { padding: spacing.lg, paddingBottom: spacing.xxl },
  line: { borderRadius: 10, paddingHorizontal: spacing.sm, paddingVertical: 4, marginHorizontal: -spacing.sm, overflow: 'hidden' },
  hint: { position: 'absolute', bottom: 2, left: 0, right: 0, alignItems: 'center' },
});
