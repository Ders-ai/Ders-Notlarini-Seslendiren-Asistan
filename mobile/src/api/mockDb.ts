import type { DocumentDetailDto, DocumentListItemDto, DocumentStatus, SectionNodeDto } from '@/types/api';

/**
 * Backend bağlanana kadar belgeleri bellekte tutan örnek veritabanı.
 * Uygulama yeniden başlayınca sıfırlanır.
 */
const id = () => Math.random().toString(36).slice(2, 10);
const daysAgo = (d: number) => new Date(Date.now() - d * 86_400_000).toISOString();

const node = (title: string, level: number, orderIndex: number, children: SectionNodeDto[] = []): SectionNodeDto => ({
  id: id(),
  title,
  level,
  orderIndex,
  children,
});

const treeVeriYapilari = (): SectionNodeDto[] => [
  node('1. Diziler ve Bağlı Listeler', 1, 0, [node('1.1 Tek Yönlü Bağlı Liste', 2, 0), node('1.2 Çift Yönlü Bağlı Liste', 2, 1)]),
  node('2. Yığın ve Kuyruk', 1, 1, [node('2.1 Yığın (Stack)', 2, 0), node('2.2 Kuyruk (Queue)', 2, 1)]),
  node('3. Ağaçlar', 1, 2, [
    node('3.1 Ağaç Terminolojisi', 2, 0),
    node('3.2 İkili Arama Ağaçları', 2, 1),
    node('3.3 Ağaç Dolaşımları', 2, 2),
    node('3.4 AVL Ağaçları', 2, 3),
  ]),
  node('4. Yığın Ağacı (Heap)', 1, 3),
];

const treeGeneric = (): SectionNodeDto[] => [
  node('1. Giriş', 1, 0, [node('1.1 Temel Kavramlar', 2, 0), node('1.2 Tarihçe', 2, 1)]),
  node('2. Ana Konular', 1, 1, [node('2.1 Birinci Konu', 2, 0), node('2.2 İkinci Konu', 2, 1), node('2.3 Örnekler', 2, 2)]),
  node('3. Özet ve Sorular', 1, 2),
];

type Doc = DocumentDetailDto;

let docs: Doc[] = [
  {
    id: 'vy5',
    title: 'Veri Yapıları – Hafta 5',
    originalFileName: 'Veri_Yapilari_Hafta5.pdf',
    fileType: 'PDF',
    fileSizeBytes: 4_200_000,
    status: 'Ready',
    errorMessage: null,
    pageCount: 24,
    characterCount: 52_000,
    createdAt: daysAgo(3),
    processedAt: daysAgo(3),
    sections: treeVeriYapilari(),
  },
  {
    id: 'os7',
    title: 'İşletim Sistemleri – Ders 7',
    originalFileName: 'Isletim_Sistemleri_Ders7.docx',
    fileType: 'DOCX',
    fileSizeBytes: 1_800_000,
    status: 'Processing',
    errorMessage: null,
    pageCount: 18,
    characterCount: null,
    createdAt: daysAgo(0),
    processedAt: null,
    sections: [],
  },
  {
    id: 'ola',
    title: 'Olasılık ve İstatistik',
    originalFileName: 'Olasilik_Istatistik.pdf',
    fileType: 'PDF',
    fileSizeBytes: 6_100_000,
    status: 'Failed',
    errorMessage: "Bu PDF'te okunabilir metin bulunamadı.",
    pageCount: 31,
    characterCount: 0,
    createdAt: daysAgo(1),
    processedAt: daysAgo(1),
    sections: [],
  },
];

// İşlenmekte olan belgeler birkaç saniye sonra hazır olur.
function scheduleReady(docId: string, ms = 8000) {
  setTimeout(() => {
    docs = docs.map((d) =>
      d.id === docId && d.status !== 'Ready'
        ? { ...d, status: 'Ready' as DocumentStatus, processedAt: new Date().toISOString(), sections: d.title.startsWith('Veri') ? treeVeriYapilari() : treeGeneric() }
        : d,
    );
  }, ms);
}
scheduleReady('os7', 12_000);

const toListItem = ({ id: i, title, fileType, fileSizeBytes, status, createdAt }: Doc): DocumentListItemDto => ({
  id: i,
  title,
  fileType,
  fileSizeBytes,
  status,
  createdAt,
});

export const mockDb = {
  list: () => [...docs].sort((a, b) => b.createdAt.localeCompare(a.createdAt)).map(toListItem),
  get: (docId: string) => docs.find((d) => d.id === docId) ?? null,
  add(fileName: string, size: number) {
    const ext = fileName.split('.').pop()?.toUpperCase() ?? 'PDF';
    const doc: Doc = {
      id: id(),
      title: fileName.replace(/\.[^.]+$/, '').replace(/[_-]+/g, ' '),
      originalFileName: fileName,
      fileType: ext,
      fileSizeBytes: size,
      status: 'Processing',
      errorMessage: null,
      pageCount: null,
      characterCount: null,
      createdAt: new Date().toISOString(),
      processedAt: null,
      sections: [],
    };
    docs = [doc, ...docs];
    scheduleReady(doc.id);
    return doc;
  },
  remove(docId: string) {
    docs = docs.filter((d) => d.id !== docId);
  },
  reprocess(docId: string) {
    docs = docs.map((d) => (d.id === docId ? { ...d, status: 'Processing' as DocumentStatus, errorMessage: null } : d));
    scheduleReady(docId);
  },
};
