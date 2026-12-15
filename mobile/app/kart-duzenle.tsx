import { IconPlus, IconTrash, IconVolume, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { Alert, Pressable, StyleSheet, TextInput, View } from 'react-native';

import { studyApi, useDeck, useUpdateCard } from '@/api/study';
import { Button, Card, IconBox, IconButton, Input, Screen, Text, Toggle } from '@/components/ui';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

/** 4.4 · Kartı düzenle (PUT flashcards/{id}) · sil (DELETE flashcards/{id}) · ekle (POST flashcard-decks/{id}/cards). Düzeltilen karttan "Düzenlemeniz önerilir" etiketi kalkar. */
export default function EditCardScreen() {
  const { deckId, cardId } = useLocalSearchParams<{ deckId: string; cardId: string }>();
  const { colors } = useTheme();
  const qc = useQueryClient();
  const deck = useDeck(deckId);
  const update = useUpdateCard(deckId);
  const card = deck.data?.cards.find((c) => c.id === cardId);
  const [front, setFront] = useState('');
  const [back, setBack] = useState('');
  const [regen, setRegen] = useState(true);

  useEffect(() => {
    if (card) {
      setFront(card.front);
      setBack(card.back);
    }
  }, [card]);

  const save = () => update.mutate({ cardId, front: front.trim(), back: back.trim() }, { onSuccess: () => router.back() });
  const refresh = () => {
    qc.invalidateQueries({ queryKey: ['deck', deckId] });
    qc.invalidateQueries({ queryKey: ['decks'] });
    qc.invalidateQueries({ queryKey: ['due'] });
    qc.invalidateQueries({ queryKey: ['deckStats', deckId] });
  };
  const fail = (title: string) => (e: unknown) => Alert.alert(title, e instanceof Error ? e.message : '');

  return (
    <Screen edges={['top', 'left', 'right', 'bottom']}>
      <View style={styles.header}>
        <IconButton label="Kapat" onPress={() => router.back()}>
          <IconX size={20} strokeWidth={1.75} color={colors.text} />
        </IconButton>
        <Text variant="label">Kartı düzenle</Text>
        <Pressable accessibilityRole="button" onPress={save} disabled={!front.trim() || !back.trim() || update.isPending} hitSlop={10}>
          <Text variant="label" tone="accent" style={{ opacity: front.trim() && back.trim() ? 1 : 0.4 }}>
            {update.isPending ? 'Kaydediliyor…' : 'Kaydet'}
          </Text>
        </Pressable>
      </View>

      <Input label="Ön yüz · kavram" value={front} onChangeText={setFront} />
      <View style={{ gap: spacing.xs }}>
        <Text variant="caption" tone="secondary">
          Arka yüz · tanım
        </Text>
        <TextInput
          value={back}
          onChangeText={setBack}
          multiline
          placeholder="Tanımı yaz"
          placeholderTextColor={colors.textSecondary}
          style={[styles.area, { backgroundColor: colors.surface, borderColor: palette.nar, color: colors.text }]}
        />
      </View>
      <Text variant="caption" tone="secondary">
        Düzelttiğin karttan "Düzenlemeniz önerilir" etiketi kalkar.
      </Text>

      <Card style={styles.row}>
        <IconBox size={44}>
          <IconVolume size={20} strokeWidth={1.75} color={palette.nar} />
        </IconBox>
        <View style={{ flex: 1 }}>
          <Text variant="label">Sesi yeniden oluştur</Text>
          <Text variant="caption" tone="secondary">
            Kaydettiğinde otomatik
          </Text>
        </View>
        <Toggle value={regen} onValueChange={setRegen} accessibilityLabel="Sesi yeniden oluştur" />
      </Card>

      <View style={{ flex: 1, minHeight: spacing.xl }} />
      <Button
        title="Kartı sil"
        variant="secondary"
        icon={<IconTrash size={18} color={palette.nar} />}
        onPress={() =>
          Alert.alert('Kartı sil', 'Bu kart desteden kalıcı olarak silinecek.', [
            { text: 'Vazgeç', style: 'cancel' },
            {
              text: 'Sil',
              style: 'destructive',
              onPress: () =>
                studyApi
                  .deleteCard(deckId, cardId)
                  .then(() => (refresh(), router.back()))
                  .catch(fail('Kart silinemedi')),
            },
          ])
        }
      />
      <Button
        title="Yeni kart ekle"
        variant="ghost"
        icon={<IconPlus size={18} color={colors.text} />}
        onPress={() =>
          studyApi
            .addCard(deckId, 'Yeni kavram', 'Tanımı buraya yaz.')
            // Eklenen kart hemen düzenlenmek üzere açılır.
            .then((c) => (refresh(), router.replace({ pathname: '/kart-duzenle', params: { deckId, cardId: c.id } })))
            .catch(fail('Kart eklenemedi'))
        }
      />
    </Screen>
  );
}

const styles = StyleSheet.create({
  header: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  area: { minHeight: 150, borderWidth: 1.5, borderRadius: radius.input, padding: spacing.lg, fontFamily: fonts.regular, fontSize: 16, lineHeight: 24, textAlignVertical: 'top' },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
});
