/** Örnek bölüm metinleri (backend bağlanınca GET documents/{id}/sections/{sid} kullanılacak). */
const VY: Record<string, string> = {
  '1.1': 'Tek yönlü bağlı liste, her düğümün bir veri alanı ve bir sonraki düğümü gösteren bir işaretçi taşıdığı yapıdır. Dizilerin aksine elemanlar bellekte ardışık durmak zorunda değildir. Başa ekleme sabit zamanda yapılır, ancak bir elemana erişmek için listenin başından başlayıp ilerlemek gerekir.',
  '1.2': 'Çift yönlü bağlı listede her düğüm hem bir önceki hem de bir sonraki düğümü gösterir. Bu sayede liste iki yönde de dolaşılabilir. Bunun bedeli, her düğümde fazladan bir işaretçi tutulmasıdır.',
  '2.1': 'Yığın, son giren ilk çıkar mantığıyla çalışan bir veri yapısıdır. Ekleme işlemine push, çıkarma işlemine pop denir. Fonksiyon çağrıları ve geri alma işlemleri yığın ile yönetilir.',
  '2.2': 'Kuyruk, ilk giren ilk çıkar mantığıyla çalışır. Elemanlar arkadan eklenir ve önden çıkarılır. Yazıcı kuyrukları ve işletim sistemindeki iş sıraları kuyruğa örnektir.',
  '3.1': 'Ağaç, düğümlerden ve bu düğümleri birbirine bağlayan kenarlardan oluşan hiyerarşik bir yapıdır. En üstteki düğüme kök denir. Çocuğu olmayan düğümlere yaprak adı verilir. Bir düğümün kökten uzaklığı o düğümün derinliğidir.',
  '3.2': 'İkili arama ağacı, her düğümün en fazla iki çocuğa sahip olduğu hiyerarşik bir yapıdır. Sol alt ağaçtaki değerler düğümden küçüktür, sağ alt ağaçtakiler ise büyüktür. Bu kural sayesinde arama, her adımda ağacın yarısını eler. Dengeli bir ağaçta arama, ekleme ve silme ortalama O(log n) sürer. Ağaç dengesizleşirse en kötü durumda bu süre O(n) olur. Bu yüzden pratikte AVL ve kırmızı-siyah ağaç gibi kendini dengeleyen yapılar tercih edilir.',
  '3.3': 'Ağaç dolaşımı, ağaçtaki tüm düğümleri belirli bir sırayla ziyaret etmektir. Önce kök sonra alt ağaçlar ziyaret edilirse buna preorder denir. Sol alt ağaç, kök ve sağ alt ağaç sırasına inorder denir. İkili arama ağacında inorder dolaşım değerleri küçükten büyüğe sıralı verir.',
  '3.4': 'AVL ağacı, her düğümde sol ve sağ alt ağaç yükseklikleri arasındaki farkın en fazla bir olduğu ikili arama ağacıdır. Ekleme ve silmeden sonra denge bozulursa döndürme işlemleriyle yeniden sağlanır. Böylece yükseklik her zaman O(log n) kalır.',
};

const GENERIC =
  'Bu bölüm, ders notunun ilgili başlığı altındaki metnin seslendirilmiş halidir. Uygulama metni başlıklara göre ayırır ve her bölümü doğal Türkçe sesle okur. Okunan cümle ekranda vurgulanır. Dilersen bölümün kısa, orta ya da detaylı özetini de dinleyebilirsin.';

export function mockSectionText(title: string): string {
  const key = title.match(/^(\d+\.\d+)/)?.[1];
  return (key && VY[key]) || GENERIC;
}
