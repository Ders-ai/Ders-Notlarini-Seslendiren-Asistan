import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { splitSentences } from '@/lib/sentences';
import { api } from './client';
import { apiConfig } from './config';
import { mockSectionText } from './mockContent';

/**
 * FG-6 Bilgi kartları ve testler. Tipler backend'deki LearningDtos.cs (feature/hafta-6-backend) ile aynıdır.
 * Not: backend enum'ları sayı olarak döndürüyor (JsonStringEnumConverter yok) — QuizStatus: 0 Pending, 1 Ready, 2 Failed.
 */
export type FlashcardDto = { id: string; front: string; back: string; orderIndex: number; needsReview?: boolean };
export type FlashcardDeckDto = { id: string; documentId: string; sectionId: string | null; title: string; privacy: number; createdAt: string; cards: FlashcardDto[]; copiedFrom?: string };
export type FlashcardDeckListItemDto = { id: string; documentId: string; title: string; cardCount: number; privacy: number; createdAt: string; subject?: string; known?: number; reviewSuggested?: number; copiedFrom?: string };
export type QuizStatus = 0 | 1 | 2;
export type QuizQuestionDto = { id: string; questionText: string; options: string[]; orderIndex: number };
export type QuizDetailDto = { id: string; documentId: string; sectionId: string | null; title: string; status: QuizStatus; privacy: number; createdAt: string; questions: QuizQuestionDto[] };
export type QuestionResultDto = { questionId: string; isCorrect: boolean; correctOptionIndex: number; explanation: string | null };
export type QuizAttemptResultDto = { attemptId: string; correctCount: number; totalCount: number; score: number; results: QuestionResultDto[] };
export type QuizAttemptHistoryDto = { attemptId: string; quizId: string; quizTitle: string; correctCount: number; totalQuestions: number; score: number; completedAt: string };
export type QuizListItem = { id: string; title: string; subject: string; questionCount: number; status: QuizStatus; lastScore: number | null; attempts: number; copiedFrom?: string };

export const DAILY_QUIZ_LIMIT = 10;

// ------------------------------------------------------------------ örnek veri
const uid = () => Math.random().toString(36).slice(2, 10);
const wait = (ms = 450) => new Promise((r) => setTimeout(r, ms));
const ago = (d: number) => new Date(Date.now() - d * 86_400_000).toISOString();

const bstCards: FlashcardDto[] = [
  { front: 'İkili arama ağacı', back: 'Her düğümün en fazla iki çocuğa sahip olduğu; sol alt ağaçta küçük, sağda büyük değerlerin tutulduğu yapıdır.' },
  { front: 'Kök', back: 'Ağacın en üstündeki, ebeveyni olmayan düğümdür.' },
  { front: 'Yaprak', back: 'Çocuğu olmayan düğümdür.' },
  { front: 'Inorder dolaşım', back: 'Sol alt ağaç, kök ve sağ alt ağaç sırasıyla gezilir; ikili arama ağacında değerleri sıralı verir.' },
  { front: 'AVL ağacı', back: '' },
  { front: 'Arama karmaşıklığı', back: 'Dengeli ağaçta ortalama O(log n), en kötü durumda O(n).' },
].map((c, i) => ({ ...c, id: uid(), orderIndex: i, needsReview: c.back === '' }));

const decks: FlashcardDeckDto[] = [
  { id: 'd-bst', documentId: 'vy5', sectionId: null, title: 'İkili Arama Ağaçları', privacy: 0, createdAt: ago(2), cards: bstCards },
  {
    id: 'd-norm',
    documentId: 'x',
    sectionId: null,
    title: 'Normalizasyon – 3. Bölüm',
    privacy: 1,
    createdAt: ago(5),
    copiedFrom: 'Yunus D.',
    cards: ['1NF', '2NF', '3NF', 'BCNF'].map((f, i) => ({ id: uid(), front: f, back: `${f} kuralının tanımı.`, orderIndex: i, needsReview: i === 3 })),
  },
];
const knownMap: Record<string, Set<string>> = { 'd-bst': new Set(bstCards.slice(0, 4).map((c) => c.id)) };

type MockQuiz = QuizDetailDto & { correct: number[]; explanations: string[]; subject: string };
const quizzes: MockQuiz[] = [];
const history: Record<string, QuizAttemptHistoryDto[]> = {};
let quizzesToday = 3;

function makeQuiz(documentId: string, sectionTitle: string, subject: string, count = 10, status: QuizStatus = 1): MockQuiz {
  const s = splitSentences(mockSectionText(sectionTitle));
  const bank = [
    { q: 'İkili arama ağacında aramanın ortalama karmaşıklığı nedir?', o: ['O(1)', 'O(log n)', 'O(n)', 'O(n log n)'], c: 1, e: 'Metinde: "Dengeli bir ağaçta arama, ekleme ve silme ortalama O(log n) sürer."' },
    { q: 'Dengeli ağaçlarda yükseklik nasıl korunur?', o: ['Silme ile', 'Döndürme ile', 'Kopyalama ile', 'Sıralama ile'], c: 1, e: 'Metinde: "Denge bozulursa döndürme işlemleriyle yeniden sağlanır."' },
    { q: 'Sol alt ağaçtaki değerler düğüme göre nasıldır?', o: ['Büyüktür', 'Eşittir', 'Küçüktür', 'Rastgeledir'], c: 2, e: 'Metinde: "Sol alt ağaçtaki değerler düğümden küçüktür."' },
    { q: 'Çocuğu olmayan düğüme ne denir?', o: ['Kök', 'Yaprak', 'Dal', 'Ebeveyn'], c: 1, e: 'Metinde: "Çocuğu olmayan düğümlere yaprak adı verilir."' },
    { q: 'İkili arama ağacında hangi dolaşım değerleri sıralı verir?', o: ['Preorder', 'Postorder', 'Inorder', 'Level-order'], c: 2, e: 'Metinde: "İkili arama ağacında inorder dolaşım değerleri küçükten büyüğe sıralı verir."' },
  ];
  const qs = Array.from({ length: count }, (_, i) => bank[i % bank.length]);
  return {
    id: uid(),
    documentId,
    sectionId: null,
    title: sectionTitle.replace(/^[\d.]+\s*/, '') || s[0]?.slice(0, 30) || 'Test',
    subject,
    status,
    privacy: 0,
    createdAt: new Date().toISOString(),
    questions: qs.map((x, i) => ({ id: uid(), questionText: x.q, options: x.o, orderIndex: i })),
    correct: qs.map((x) => x.c),
    explanations: qs.map((x) => x.e),
  };
}
const q1 = makeQuiz('vy5', '3.2 İkili Arama Ağaçları', 'Veri Yapıları');
quizzes.push(q1, { ...makeQuiz('os7', 'Süreç Senkronizasyonu', 'İşletim Sistemleri'), title: 'Süreç Senkronizasyonu' });
history[q1.id] = [
  { attemptId: uid(), quizId: q1.id, quizTitle: q1.title, correctCount: 6, totalQuestions: 10, score: 60, completedAt: ago(19) },
  { attemptId: uid(), quizId: q1.id, quizTitle: q1.title, correctCount: 7, totalQuestions: 10, score: 70, completedAt: ago(6) },
  { attemptId: uid(), quizId: q1.id, quizTitle: q1.title, correctCount: 8, totalQuestions: 10, score: 80, completedAt: ago(2) },
];

const toDeckItem = (d: FlashcardDeckDto): FlashcardDeckListItemDto => ({
  id: d.id,
  documentId: d.documentId,
  title: d.title,
  cardCount: d.cards.length,
  privacy: d.privacy,
  createdAt: d.createdAt,
  subject: d.documentId === 'vy5' ? 'Veri Yapıları' : 'Veritabanı',
  known: knownMap[d.id]?.size ?? 0,
  reviewSuggested: d.cards.filter((c) => c.needsReview).length,
  copiedFrom: d.copiedFrom,
});

const mock = {
  async decks() {
    await wait();
    return decks.map(toDeckItem);
  },
  async deck(id: string) {
    await wait(250);
    const d = decks.find((x) => x.id === id);
    if (!d) throw new Error('Deste bulunamadı.');
    return d;
  },
  async createDeck(documentId: string, sectionId: string, sectionTitle: string) {
    await wait(1200);
    const s = splitSentences(mockSectionText(sectionTitle));
    const cards = s.slice(0, Math.max(5, Math.min(20, s.length))).map((sent, i) => {
      const words = sent.split(' ');
      const front = words.slice(0, Math.min(4, words.length)).join(' ').replace(/[,.:;]$/, '');
      return { id: uid(), front, back: sent, orderIndex: i, needsReview: i === s.length - 1 };
    });
    const d: FlashcardDeckDto = { id: uid(), documentId, sectionId, title: sectionTitle.replace(/^[\d.]+\s*/, ''), privacy: 0, createdAt: new Date().toISOString(), cards };
    decks.unshift(d);
    return d;
  },
  async updateCard(deckId: string, cardId: string, front: string, back: string) {
    await wait(350);
    const d = decks.find((x) => x.id === deckId);
    const c = d?.cards.find((x) => x.id === cardId);
    if (c) Object.assign(c, { front, back, needsReview: false });
    return c!;
  },
  async deleteCard(deckId: string, cardId: string) {
    await wait(300);
    const d = decks.find((x) => x.id === deckId);
    if (d) d.cards = d.cards.filter((c) => c.id !== cardId);
  },
  async addCard(deckId: string, front: string, back: string) {
    await wait(300);
    const d = decks.find((x) => x.id === deckId);
    d?.cards.push({ id: uid(), front, back, orderIndex: d.cards.length });
  },
  async markKnown(deckId: string, cardId: string) {
    (knownMap[deckId] ??= new Set()).add(cardId);
  },
  async quizzes(): Promise<QuizListItem[]> {
    await wait();
    return quizzes.map((q) => {
      const h = history[q.id] ?? [];
      return { id: q.id, title: q.title, subject: q.subject, questionCount: q.questions.length, status: q.status, lastScore: h.at(-1)?.score ?? null, attempts: h.length, copiedFrom: undefined };
    });
  },
  quotaUsed: () => quizzesToday,
  async createQuiz(documentId: string, _sectionId: string | null, sectionTitle: string, subject: string) {
    await wait(600);
    if (quizzesToday >= DAILY_QUIZ_LIMIT) throw new Error('Bugünlük test oluşturma hakkın doldu (10 / 10).');
    quizzesToday++;
    const q = makeQuiz(documentId, sectionTitle, subject, 10, 0);
    quizzes.unshift(q);
    // Groq ile üretim birkaç saniye sürer; kayıt "Pending" başlar.
    setTimeout(() => (q.status = 1), 6000);
    return q;
  },
  async quiz(id: string): Promise<QuizDetailDto> {
    await wait(250);
    const q = quizzes.find((x) => x.id === id);
    if (!q) throw new Error('Test bulunamadı.');
    // Doğru cevaplar istemciye gönderilmez.
    const { correct: _c, explanations: _e, subject: _s, ...pub } = q;
    return pub;
  },
  async submit(id: string, answers: { questionId: string; selectedOptionIndex: number }[]): Promise<QuizAttemptResultDto> {
    await wait(700);
    const q = quizzes.find((x) => x.id === id)!;
    const results = q.questions.map((qq, i) => {
      const a = answers.find((x) => x.questionId === qq.id);
      return { questionId: qq.id, isCorrect: a?.selectedOptionIndex === q.correct[i], correctOptionIndex: q.correct[i], explanation: q.explanations[i] };
    });
    const correctCount = results.filter((r) => r.isCorrect).length;
    const score = Math.round((correctCount / results.length) * 100);
    const attempt = { attemptId: uid(), quizId: id, quizTitle: q.title, correctCount, totalQuestions: results.length, score, completedAt: new Date().toISOString() };
    (history[id] ??= []).push(attempt);
    return { attemptId: attempt.attemptId, correctCount, totalCount: results.length, score, results };
  },
  async history(id: string) {
    await wait(300);
    return [...(history[id] ?? [])].reverse();
  },
};

// ------------------------------------------------------------------ gerçek API (FlashcardsController, QuizzesController)
const real = {
  ...mock,
  decks: async () => (await api.get<FlashcardDeckListItemDto[]>('/flashcard-decks')).data,
  deck: async (id: string) => (await api.get<FlashcardDeckDto>(`/flashcard-decks/${id}`)).data,
  createDeck: async (documentId: string, sectionId: string, sectionTitle?: string) =>
    (await api.post<FlashcardDeckDto>(`/documents/${documentId}/sections/${sectionId}/flashcards`, { title: sectionTitle ?? null })).data,
  updateCard: async (_deckId: string, cardId: string, front: string, back: string) => (await api.put<FlashcardDto>(`/flashcards/${cardId}`, { front, back })).data,
  // 202 Accepted: test "Pending" döner, sorular arka planda üretilir; ekran GET /quizzes/{id} ile izler.
  createQuiz: async (documentId: string, sectionId: string | null, sectionTitle: string) =>
    (await api.post<QuizDetailDto>(`/documents/${documentId}/quizzes`, { sectionId, questionCount: 10, title: sectionTitle })).data,
  quiz: async (id: string) => (await api.get<QuizDetailDto>(`/quizzes/${id}`)).data,
  submit: async (id: string, answers: { questionId: string; selectedOptionIndex: number }[]) => (await api.post<QuizAttemptResultDto>(`/quizzes/${id}/attempts`, { answers })).data,
  history: async (id: string) => (await api.get<QuizAttemptHistoryDto[]>(`/quizzes/${id}/attempts`)).data,
};

export const studyApi = apiConfig.useMock ? mock : real;

// ------------------------------------------------------------------ kancalar
export const useDecks = () => useQuery({ queryKey: ['decks'], queryFn: studyApi.decks });
export const useDeck = (id: string) => useQuery({ queryKey: ['deck', id], queryFn: () => studyApi.deck(id) });
export const useQuizzes = () => useQuery({ queryKey: ['quizzes'], queryFn: studyApi.quizzes });
export const useQuiz = (id: string) =>
  useQuery({ queryKey: ['quiz', id], queryFn: () => studyApi.quiz(id), refetchInterval: (q) => (q.state.data?.status === 0 ? 3000 : false) });
export const useQuizHistory = (id: string) => useQuery({ queryKey: ['quizHistory', id], queryFn: () => studyApi.history(id) });

export function useUpdateCard(deckId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { cardId: string; front: string; back: string }) => studyApi.updateCard(deckId, v.cardId, v.front, v.back),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['deck', deckId] });
      qc.invalidateQueries({ queryKey: ['decks'] });
    },
  });
}
