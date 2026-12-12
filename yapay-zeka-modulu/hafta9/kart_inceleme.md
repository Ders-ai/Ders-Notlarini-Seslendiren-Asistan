# Bilgi kartı manuel incelemesi (revize istem)

Her kart için son sütuna E (doğru, metne dayanıyor) ya da H (hatalı / bağlam dışı) yazın.

| # | Belge | Ön yüz | Arka yüz | Kaynak alıntı | Doğru mu? (E/H) |
|---|---|---|---|---|---|
| 1 | 1_veri_yapilari | Veri yapıları nedir? | Veri yapıları, verilerin bellekte düzenlenme ve saklanma biçimidir. | Veri yapıları, verilerin bellekte düzenlenme ve saklanma biçimidir. || E |
| 2 | 1_veri_yapilari | Dizide elemanlar nasıl tutulur? | Bir dizide elemanlar bellekte ardışık olarak tutulur. | Bir dizide elemanlar bellekte ardışık olarak tutulur. || E |
| 3 | 1_veri_yapilari | Dizide elemana erişim süresi? | Dizilerde bir elemana indeks ile sabit sürede erişilir. | Dizilerde bir elemana indeks ile sabit sürede erişilir. || E |
| 4 | 1_veri_yapilari | Bağlı listenin temel özelliği nedir? | Bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır. | Bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır. || E |
| 5 | 1_veri_yapilari | Yığın nedir? | Yığın, son giren elemanın ilk çıktığı bir yapıdır. | Yığın, son giren elemanın ilk çıktığı bir yapıdır. || E |
| 6 | 1_veri_yapilari | Kuyruk nedir? | Kuyruk ise ilk giren elemanın ilk çıktığı yapıdır. | Kuyruk ise ilk giren elemanın ilk çıktığı yapıdır. || E |
| 7 | 2_isletim_sistemleri | Süreç nedir? | Çalışmakta olan bir programın bellekteki örneğidir. | Süreç, çalışmakta olan bir programın bellekteki örneğidir. || E |
| 8 | 2_isletim_sistemleri | Süreçlerin sahip olduğu bileşenler | Her sürecin kendine ait bir adres alanı, program sayacı ve yazmaç değerleri vardır. | Her sürecin kendine ait bir adres alanı, program sayacı ve yazmaç değerleri vardır. || E |
| 9 | 2_isletim_sistemleri | Süreçlerin durumları | Bir süreç yeni, hazır, çalışıyor, bekliyor ve sonlandı durumlarından birinde bulunur. | Bir süreç yeni, hazır, çalışıyor, bekliyor ve sonlandı durumlarından birinde bulunur. || E |
| 10 | 2_isletim_sistemleri | Hazır durumdaki süreçler ne yapar? | Hazır durumdaki süreçler işlemciyi kullanmak için sırada bekler. | Hazır durumdaki süreçler işlemciyi kullanmak için sırada bekler. || E |
| 11 | 2_isletim_sistemleri | Zamanlayıcı ne işe yarar? | Zamanlayıcı, hazır kuyruğundaki hangi sürecin işlemciyi alacağına karar verir. | Zamanlayıcı, hazır kuyruğundaki hangi sürecin işlemciyi alacağına karar verir. || E |
| 12 | 2_isletim_sistemleri | İlk gelen ilk hizmet alır algoritması nasıl çalışır? | İlk gelen ilk hizmet alır algoritması basittir ancak kısa işler uzun işlerin arkasında bekleyebilir. | İlk gelen ilk hizmet alır algoritması basittir ancak kısa işler uzun işlerin arkasında bekleyebilir. || H (soru 'nasıl çalışır' diyor, cevap çalışma biçimini anlatmıyor) |
| 13 | 3_bilgisayar_aglari | OSI modeli nedir? | Ağ iletişimini yedi katmana ayıran başvuru modelidir. | OSI modeli, ağ iletişimini yedi katmana ayıran başvuru modelidir. || E |
| 14 | 3_bilgisayar_aglari | Fiziksel katmanın görevi nedir? | Bitlerin kablo ya da kablosuz ortamda iletimini sağlar. | En altta fiziksel katman bitlerin kablo ya da kablosuz ortamda iletimini sağlar. || E |
| 15 | 3_bilgisayar_aglari | Taşıma katmanı ne iş yapar? | Uçtan uca veri iletimini yönetir. | Taşıma katmanı uçtan uca veri iletimini yönetir. || E |
| 16 | 3_bilgisayar_aglari | TCP'nin temel özellikleri nelerdir? | Bağlantı kurar, paketlerin sırasını korur ve kaybolan paketleri yeniden gönderir. | TCP bağlantı kurar, paketlerin sırasını korur ve kaybolan paketleri yeniden gönderir. || E |
| 17 | 3_bilgisayar_aglari | UDP hangi durumlarda tercih edilir? | Canlı yayın gibi gecikmeye duyarlı uygulamalarda tercih edilir. | Bu nedenle UDP canlı yayın gibi gecikmeye duyarlı uygulamalarda tercih edilir. || E |
| 18 | 3_bilgisayar_aglari | Uygulama katmanı protokolleri nelerdir? | HTTP web sayfalarının, DNS ise alan adlarının çözümlenmesinin protokolüdür. | HTTP web sayfalarının, DNS ise alan adlarının çözümlenmesinin protokolüdür. || E |
| 19 | 4_veritabani | Normalizasyon nedir? | Veri tekrarını azaltma sürecidir. | Normalizasyon, ilişkisel veritabanında veri tekrarını azaltma sürecidir. || E |
| 20 | 4_veritabani | Normalizasyonun amacı nedir? | Veri bütünlüğünü korumaktır. | Normalizasyonun amacı veri bütünlüğünü korumaktır. || E |
| 21 | 4_veritabani | Birinci normal formun özelliği? | Her sütun tek bir değer içerir. | Birinci normal formda her sütun tek bir değer içerir. || E |
| 22 | 4_veritabani | İkinci normal formun özelliği? | Anahtar olmayan sütunlar birincil anahtarın tamamına bağlıdır. | İkinci normal formda anahtar olmayan her sütun birincil anahtarın tamamına bağlıdır. || E |
| 23 | 4_veritabani | Üçüncü normal formun özelliği? | Anahtar olmayan sütunlar birbirine bağlı olmaz. | Üçüncü normal formda anahtar olmayan sütunlar birbirine bağlı olmaz. || E |
| 24 | 4_veritabani | Denormalizasyon ne demektir? | Tekrar ekleme işlemine denormalizasyon denir. | Bu işleme denormalizasyon denir. || H (alıntı 'Bu işleme…' bağlamsız; neyin tekrar eklendiği belirsiz) |
| 25 | 5_algoritma_karmasikligi | Algoritma karmaşıklığı nedir? | Bir algoritmanın girdi büyüdükçe ne kadar kaynak kullandığını ifade eder. | Algoritma karmaşıklığı, bir algoritmanın girdi büyüdükçe ne kadar kaynak kullandığını ifade eder. || E |
| 26 | 5_algoritma_karmasikligi | Zaman ve alan karmaşıklığı ne ölçer? | Zaman karmaşıklığı işlem sayısını, alan karmaşıklığı bellek kullanımını ölçer. | Zaman karmaşıklığı işlem sayısını, alan karmaşıklığı bellek kullanımını ölçer. || E |
| 27 | 5_algoritma_karmasikligi | Büyük O gösterimi neyi belirtir? | En kötü durumdaki büyüme hızını gösterir. | Büyük O, en kötü durumdaki büyüme hızını gösterir. || E |
| 28 | 5_algoritma_karmasikligi | Doğrusal aramanın zaman karmaşıklığı nedir? | Doğrusal arama bir listeyi baştan sona tarar ve O(n) zaman alır. | Doğrusal arama bir listeyi baştan sona tarar ve O(n) zaman alır. || E |
| 29 | 5_algoritma_karmasikligi | İkili arama nasıl çalışır? | İkili arama sıralı bir listeyi her adımda ikiye böler. | İkili arama sıralı bir listeyi her adımda ikiye böler. || E |
| 30 | 5_algoritma_karmasikligi | İkili aramanın zaman karmaşıklığı nedir? | Bu yüzden ikili arama O(log n) zamanda çalışır. | Bu yüzden ikili arama O(log n) zamanda çalışır. || E |

## Doğrulamada elenen kartlar (0)

| Belge | Ön yüz | Neden | Açıklama |
|---|---|---|---|
