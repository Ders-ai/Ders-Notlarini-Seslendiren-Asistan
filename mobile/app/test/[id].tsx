import { IconCheck, IconChevronLeft, IconShare, IconVolume, IconX } from '@tabler/icons-react-native';
import * as Speech from 'expo-speech';
import { useQueryClient } from '@tanstack/react-query';
import { router, useLocalSearchParams } from 'expo-router';
import { useEffect, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import Svg, { Circle } from 'react-native-svg';

import { studyApi, useQuiz, useQuizQuota, useQuizHistory, type QuizAttemptResultDto, type QuizDetailDto } from '@/api/study';
import { VoiceCloud } from '@/components/brand/VoiceCloud';
import { Button, Card, IconButton, Text } from '@/components/ui';
import { ShareSheet, type ShareTarget } from '@/features/social/ShareSheet';
import { recordActivity } from '@/lib/streak';
import { speakText } from '@/lib/speak';
import { usePlayerStore } from '@/store/player';
import { fonts, palette, radius, spacing, useTheme } from '@/theme';

/** 4.5 Test hazırlanıyor · 4.6 Soru · 4.7 Sonuç. Doğru cevaplar sunucuda puanlanır, soru anında gösterilmez. */
export default function QuizScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { colors } = useTheme();
  const quiz = useQuiz(id);
  const [result, setResult] = useState<QuizAttemptResultDto | null>(null);
  const [round, setRound] = useState(0);

  return (
    <SafeAreaView style={[styles.root, { backgroundColor: colors.background }]}>
      {!quiz.data ? (
        <ActivityIndicator color={palette.nar} style={{ marginTop: 80 }} />
      ) : quiz.data.status === 0 ? (
        <Preparing title={quiz.data.title} />
      ) : quiz.data.status === 2 ? (
        <View style={styles.center}>
          <Text variant="h2">Test oluşturulamadı</Text>
          <Text tone="secondary" align="center">
            Bu bölümden yeterli soru üretilemedi. Başka bir bölüm dene.
          </Text>
          <Button title="Geri dön" onPress={() => router.back()} />
        </View>
      ) : result ? (
        <Result quiz={quiz.data} result={result} onRetry={() => (setResult(null), setRound(round + 1))} />
      ) : (
        <Questions key={round} quiz={quiz.data} onDone={setResult} />
      )}
    </SafeAreaView>
  );
}

function Header({ title, sub, right }: { title: string; sub?: string; right?: React.ReactNode }) {
  const { colors } = useTheme();
  return (
    <View style={styles.header}>
      <IconButton label="Kapat" onPress={() => router.back()}>
        <IconX size={20} strokeWidth={1.75} color={colors.text} />
      </IconButton>
      <View style={{ flex: 1 }}>
        <Text variant="label" align="center" numberOfLines={1}>
          {title}
        </Text>
        {sub ? (
          <Text variant="caption" tone="secondary" align="center">
            {sub}
          </Text>
        ) : null}
      </View>
      {right ?? <View style={{ width: 46 }} />}
    </View>
  );
}

/** 4.5 · Test kaydı Pending olarak oluşturulur, durum birkaç saniyede bir sorgulanır. Günlük sınır 10 test. */
function Preparing({ title }: { title: string }) {
  const quota = useQuizQuota();
  const { colors } = useTheme();
  const steps = [
    { t: 'Bölüm metni okundu', s: 'done' },
    { t: 'Sorular üretiliyor', s: 'active' },
    { t: 'Metne dayanak kontrolü', s: 'todo' },
  ];
  return (
    <>
      <Header title="Test oluştur" sub={title} />
      <ScrollView overScrollMode="never" contentContainerStyle={styles.center}>
        <VoiceCloud size={160} mode="calm" />
        <Text variant="h2" align="center">
          Sorular hazırlanıyor
        </Text>
        <Text tone="secondary" align="center">
          Yapay zekâ bölüm metninden 10 soru üretiyor. Yalnızca metne dayanan sorular gösterilir.
        </Text>
        <Card style={{ alignSelf: 'stretch', gap: spacing.lg }}>
          {steps.map((st) => (
            <View key={st.t} style={styles.step}>
              <View
                style={[
                  styles.stepDot,
                  st.s === 'done' && { backgroundColor: colors.primary, borderColor: colors.primary },
                  st.s === 'active' && { borderColor: palette.nar, borderWidth: 2 },
                  st.s === 'todo' && { borderColor: colors.border },
                ]}
              >
                {st.s === 'done' ? <IconCheck size={14} strokeWidth={2.5} color={colors.onPrimary} /> : null}
                {st.s === 'active' ? <View style={styles.activeDot} /> : null}
              </View>
              <Text tone={st.s === 'todo' ? 'secondary' : 'default'} style={{ flex: 1 }}>
                {st.t}
              </Text>
            </View>
          ))}
        </Card>
        {quota.data ? (
          <Text variant="caption" tone="secondary">
            Bugün {quota.data.used} / {quota.data.limit} test hakkı kullanıldı
          </Text>
        ) : null}
        <Button title="Arka planda devam et" variant="secondary" onPress={() => router.back()} style={{ alignSelf: 'stretch' }} />
      </ScrollView>
    </>
  );
}

/** 4.6 · Test · soru. Tüm cevaplar sonda gönderilir. */
function Questions({ quiz, onDone }: { quiz: QuizDetailDto; onDone: (r: QuizAttemptResultDto) => void }) {
  const { colors } = useTheme();
  const qc = useQueryClient();
  const rate = usePlayerStore((s) => s.rate);
  const [i, setI] = useState(0);
  const [answers, setAnswers] = useState<Record<string, number>>({});
  const [sending, setSending] = useState(false);
  const q = quiz.questions[i];
  const last = i === quiz.questions.length - 1;
  useEffect(() => () => void Speech.stop(), []);

  const submit = async () => {
    setSending(true);
    try {
      const r = await studyApi.submit(
        quiz.id,
        quiz.questions.map((x) => ({ questionId: x.id, selectedOptionIndex: answers[x.id] ?? -1 })),
      );
      void recordActivity();
      qc.invalidateQueries({ queryKey: ['quizzes'] });
      qc.invalidateQueries({ queryKey: ['quizHistory', quiz.id] });
      onDone(r);
    } finally {
      setSending(false);
    }
  };

  return (
    <>
      <Header title={quiz.title} sub={`Soru ${i + 1} / ${quiz.questions.length}`} />
      <View style={styles.segs}>
        {quiz.questions.map((x, k) => (
          <View key={x.id} style={[styles.seg, { backgroundColor: k < i ? colors.primary : k === i ? palette.nar : colors.border }]} />
        ))}
      </View>
      <ScrollView overScrollMode="never" contentContainerStyle={styles.qBody}>
        <View style={styles.qTop}>
          <Text variant="overline" tone="secondary">
            SORU {i + 1}
          </Text>
          <Pressable accessibilityRole="button" onPress={() => speakText(`${q.questionText} ${q.options.map((o, k) => `${'ABCD'[k]}, ${o}`).join('. ')}`, { language: 'tr-TR', rate })} style={styles.listen}>
            <IconVolume size={16} color={palette.nar} />
            <Text variant="caption" tone="accent">
              Soruyu dinle
            </Text>
          </Pressable>
        </View>
        <Text variant="h2">{q.questionText}</Text>
        {q.options.map((o, k) => {
          const sel = answers[q.id] === k;
          return (
            <Pressable
              key={k}
              accessibilityRole="radio"
              accessibilityState={{ selected: sel }}
              onPress={() => setAnswers({ ...answers, [q.id]: k })}
              style={[styles.option, { backgroundColor: colors.surface, borderColor: sel ? palette.nar : colors.border, borderWidth: sel ? 1.5 : 1 }]}
            >
              <View style={[styles.letter, { backgroundColor: sel ? palette.nar : colors.border }]}>
                <Text variant="label" style={{ color: sel ? palette.beyaz : colors.text }}>
                  {'ABCD'[k]}
                </Text>
              </View>
              <Text variant="body" style={{ flex: 1 }}>
                {o}
              </Text>
            </Pressable>
          );
        })}
      </ScrollView>
      <View style={styles.footer}>
        <Button title="Önceki" variant="secondary" icon={<IconChevronLeft size={18} color={colors.text} />} disabled={i === 0} onPress={() => setI(i - 1)} style={{ flex: 1 }} />
        <Button
          title={last ? 'Testi bitir' : 'Sonraki soru'}
          loading={sending}
          disabled={answers[q.id] == null}
          onPress={() => (last ? submit() : setI(i + 1))}
          style={{ flex: 1.4 }}
        />
      </View>
    </>
  );
}

function Ring({ score }: { score: number }) {
  const { colors } = useTheme();
  const R = 66;
  const C = 2 * Math.PI * R;
  return (
    <View style={styles.ring}>
      <Svg width={160} height={160}>
        <Circle cx={80} cy={80} r={R} stroke={colors.border} strokeWidth={14} fill="none" />
        <Circle cx={80} cy={80} r={R} stroke={palette.nar} strokeWidth={14} fill="none" strokeLinecap="round" strokeDasharray={`${(C * score) / 100} ${C}`} rotation={-90} originX={80} originY={80} />
      </Svg>
      <View style={styles.ringText}>
        <Text style={{ fontFamily: fonts.serif, fontSize: 44, lineHeight: 50, color: colors.text }}>{score}</Text>
        <Text variant="caption" tone="secondary">
          / 100
        </Text>
      </View>
    </View>
  );
}

/** 4.7 · Test sonucu — her yanlışta metne dayanan açıklama gösterilir. */
function Result({ quiz, result, onRetry }: { quiz: QuizDetailDto; result: QuizAttemptResultDto; onRetry: () => void }) {
  const { colors } = useTheme();
  const hist = useQuizHistory(quiz.id);
  const prev = hist.data?.[1]?.score;
  const wrong = result.results.filter((r) => !r.isCorrect);
  const [share, setShare] = useState<ShareTarget | null>(null);

  return (
    <>
      <Header
        title="Test sonucu"
        right={
          <IconButton label="Paylaş" onPress={() => setShare({ type: 3, id: quiz.id, title: quiz.title, meta: `Test · ${quiz.questions.length} soru` })}>
            <IconShare size={20} strokeWidth={1.75} color={colors.text} />
          </IconButton>
        }
      />
      <ScrollView overScrollMode="never" contentContainerStyle={styles.resBody}>
        <Ring score={result.score} />
        <Text variant="bodyStrong" align="center">
          {result.totalCount} sorudan {result.correctCount} doğru
        </Text>
        {prev != null ? (
          <Text variant="caption" tone="secondary" align="center">
            Önceki denemene göre {result.score - prev >= 0 ? '+' : ''}
            {result.score - prev} puan
          </Text>
        ) : null}

        <View style={styles.wrongHead}>
          <Text variant="h3">Yanlışların ({wrong.length})</Text>
          <Pressable accessibilityRole="link" onPress={() => router.push({ pathname: '/test/gecmis', params: { id: quiz.id } })} hitSlop={8}>
            <Text variant="label" tone="accent">
              Başarı geçmişi
            </Text>
          </Pressable>
        </View>
        {wrong.length === 0 ? (
          <Card>
            <Text>Hepsi doğru, tebrikler! 🎉</Text>
          </Card>
        ) : null}
        {wrong.map((r) => {
          const q = quiz.questions.find((x) => x.id === r.questionId)!;
          return (
            <Card key={r.questionId} style={{ gap: spacing.sm }}>
              <Text variant="caption" tone="secondary">
                Soru {q.orderIndex + 1}
              </Text>
              <Text variant="label">{q.questionText}</Text>
              <View style={[styles.correct, { backgroundColor: colors.border }]}>
                <IconCheck size={14} color={colors.text} />
                <Text variant="caption">{q.options[r.correctOptionIndex]}</Text>
              </View>
              {r.explanation ? (
                <Text variant="caption" tone="secondary">
                  {r.explanation}
                </Text>
              ) : null}
            </Card>
          );
        })}
      </ScrollView>
      <View style={styles.footer}>
        <Button title="Tekrar çöz" variant="secondary" onPress={onRetry} style={{ flex: 1 }} />
        <Button title="Bitir" onPress={() => router.back()} style={{ flex: 1 }} />
      </View>
      <ShareSheet target={share} onClose={() => setShare(null)} />
    </>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingHorizontal: spacing.xl, paddingVertical: spacing.sm },
  center: { padding: spacing.xl, alignItems: 'center', gap: spacing.lg },
  step: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  stepDot: { width: 26, height: 26, borderRadius: 13, borderWidth: 1.5, alignItems: 'center', justifyContent: 'center' },
  activeDot: { width: 10, height: 10, borderRadius: 5, backgroundColor: palette.nar },
  segs: { flexDirection: 'row', gap: 4, paddingHorizontal: spacing.xl },
  seg: { flex: 1, height: 5, borderRadius: 3 },
  qBody: { padding: spacing.xl, gap: spacing.md },
  qTop: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  listen: { flexDirection: 'row', alignItems: 'center', gap: 4 },
  option: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, padding: spacing.md, borderRadius: radius.card, minHeight: 64 },
  letter: { width: 36, height: 36, borderRadius: 18, alignItems: 'center', justifyContent: 'center' },
  footer: { flexDirection: 'row', gap: spacing.md, paddingHorizontal: spacing.xl, paddingBottom: spacing.xl, paddingTop: spacing.sm },
  ring: { alignSelf: 'center', width: 160, height: 160 },
  ringText: { position: 'absolute', top: 0, left: 0, right: 0, bottom: 0, alignItems: 'center', justifyContent: 'center' },
  resBody: { padding: spacing.xl, gap: spacing.md },
  wrongHead: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', marginTop: spacing.md },
  correct: { flexDirection: 'row', alignItems: 'center', gap: 6, alignSelf: 'flex-start', paddingHorizontal: spacing.md, height: 28, borderRadius: radius.chip },
});
