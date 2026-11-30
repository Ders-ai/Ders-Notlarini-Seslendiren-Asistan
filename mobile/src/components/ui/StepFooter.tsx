import { View } from 'react-native';

import { spacing } from '@/theme';
import { Text } from './Text';

/** Çok adımlı akışların altındaki "1 / 3" göstergesi. */
export function StepFooter({ step, total }: { step: number; total: number }) {
  return (
    <View style={{ flex: 1, justifyContent: 'flex-end', alignItems: 'center', paddingBottom: spacing.lg, minHeight: spacing.xxl }}>
      <Text variant="caption" tone="secondary" accessibilityLabel={`Adım ${step} / ${total}`}>
        {step} / {total}
      </Text>
    </View>
  );
}
