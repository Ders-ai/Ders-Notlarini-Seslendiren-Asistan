import { IconAlertCircle, IconCircleCheck, IconFileText, IconUpload, IconX } from '@tabler/icons-react-native';
import { useQueryClient } from '@tanstack/react-query';
import * as DocumentPicker from 'expo-document-picker';
import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ALLOWED_TYPES, documentsApi, formatSize, MAX_UPLOAD_BYTES, type PickedFile } from '@/api/documents';
import { Button, IconBox, IconButton, ProgressBar, Sheet, Text } from '@/components/ui';
import { palette, radius, spacing, useTheme } from '@/theme';

type Problem = { title: string; body: string };

/** 2.4 Not yükleme · 2.5 Yükleme hatası. Tür ve boyut istemcide kontrol edilir. */
export function UploadSheet({ visible, onClose }: { visible: boolean; onClose: () => void }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const [file, setFile] = useState<PickedFile | null>(null);
  const [progress, setProgress] = useState(0);
  const [problem, setProblem] = useState<Problem | null>(null);

  const reset = () => {
    setFile(null);
    setProgress(0);
    setProblem(null);
  };
  const close = () => {
    reset();
    onClose();
  };

  const pick = async () => {
    const res = await DocumentPicker.getDocumentAsync({
      type: ['application/pdf', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'],
      copyToCacheDirectory: true,
    });
    if (res.canceled || !res.assets?.[0]) return;
    const a = res.assets[0];
    const f: PickedFile = { uri: a.uri, name: a.name, size: a.size ?? 0, mimeType: a.mimeType };
    const ext = f.name.split('.').pop()?.toLowerCase() ?? '';
    if (!ALLOWED_TYPES.includes(ext)) {
      setProblem({ title: 'Desteklenmeyen dosya', body: 'Yalnızca PDF ve DOCX yükleyebilirsin.' });
      return;
    }
    if (f.size > MAX_UPLOAD_BYTES) {
      setProblem({ title: 'Dosya çok büyük', body: `Seçtiğin dosya ${formatSize(f.size)}. En fazla 20 MB büyüklüğünde dosya yükleyebilirsin.` });
      return;
    }
    setFile(f);
    try {
      const doc = await documentsApi.upload(f, setProgress);
      await qc.invalidateQueries({ queryKey: ['documents'] });
      close();
      router.push({ pathname: '/belge/[id]', params: { id: doc.id } });
    } catch {
      setFile(null);
      setProblem({ title: 'Yükleme yarıda kaldı', body: 'Bağlantı koptu. Tekrar dene.' });
    }
  };

  return (
    <Sheet visible={visible} onClose={close}>
      {problem ? (
        <View style={styles.center}>
          <IconBox size={64} tone="accent">
            <IconAlertCircle size={30} strokeWidth={1.75} color={palette.nar} />
          </IconBox>
          <Text variant="h2" align="center">
            {problem.title}
          </Text>
          <Text tone="secondary" align="center">
            {problem.body}
          </Text>
          <Button title="Başka dosya seç" onPress={() => (reset(), pick())} style={{ alignSelf: 'stretch' }} />
          <Button title="Vazgeç" variant="ghost" onPress={close} style={{ alignSelf: 'stretch' }} />
        </View>
      ) : (
        <>
          <View style={styles.head}>
            <Text variant="h2">Not yükle</Text>
            <IconButton label="Kapat" onPress={close}>
              <IconX size={20} strokeWidth={1.75} color={colors.text} />
            </IconButton>
          </View>

          <Pressable
            accessibilityRole="button"
            accessibilityLabel="Dosya seç"
            disabled={!!file}
            onPress={pick}
            style={[styles.drop, { borderColor: palette.nar, backgroundColor: colors.surface }]}
          >
            <IconUpload size={28} strokeWidth={1.75} color={palette.nar} />
            <Text variant="bodyStrong">Dosya seç</Text>
            <Text variant="caption" tone="secondary">
              PDF veya DOCX · en fazla 20 MB
            </Text>
          </Pressable>

          {file ? (
            <View style={[styles.file, { backgroundColor: colors.surface, borderColor: colors.border }]}>
              <View style={styles.fileRow}>
                <IconBox size={44}>
                  <IconFileText size={20} strokeWidth={1.75} color={colors.textSecondary} />
                </IconBox>
                <View style={{ flex: 1 }}>
                  <Text variant="label" numberOfLines={1}>
                    {file.name}
                  </Text>
                  <Text variant="caption" tone="secondary">
                    {formatSize(file.size)} · yükleniyor %{Math.round(progress * 100)}
                  </Text>
                </View>
              </View>
              <ProgressBar value={progress} />
            </View>
          ) : null}

          <View style={styles.list}>
            {['Metin tabanlı PDF ve Word desteklenir', 'İşleme arka planda sürer, bitince haber veririz'].map((t) => (
              <View key={t} style={styles.li}>
                <IconCircleCheck size={16} strokeWidth={1.75} color={palette.nar} />
                <Text variant="caption" tone="secondary">
                  {t}
                </Text>
              </View>
            ))}
            <View style={styles.li}>
              <IconAlertCircle size={16} strokeWidth={1.75} color={colors.textSecondary} />
              <Text variant="caption" tone="secondary">
                Taranmış (fotoğraf) PDF'ler desteklenmez
              </Text>
            </View>
          </View>
        </>
      )}
    </Sheet>
  );
}

const styles = StyleSheet.create({
  head: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  drop: { borderWidth: 1.5, borderStyle: 'dashed', borderRadius: radius.card, paddingVertical: spacing.xxl, alignItems: 'center', gap: spacing.xs },
  file: { borderWidth: 1, borderRadius: radius.card, padding: spacing.lg, gap: spacing.md },
  fileRow: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  list: { gap: spacing.sm },
  li: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  center: { alignItems: 'center', gap: spacing.md, paddingVertical: spacing.md },
});
