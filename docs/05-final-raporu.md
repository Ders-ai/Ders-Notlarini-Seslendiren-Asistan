# Final Teknik Raporu (Backend)

"Ders Notlarını Seslendiren Öğrenme Asistanı" projesinin backend ve sistem mimarisi tarafının final raporudur
(İP-2, İP-4, İP-7). Sayılar depodaki kodun son hâlinden alınmıştır. Haftalık raporlardaki ara sayılar (ör. 59 uç
nokta, 160 test) ilgili haftanın durumunu gösterir; aradaki fark, sonradan eklenen işlerden gelir.

## 1. Yürütücü özeti

Öğrencinin PDF ve .docx ders notlarını yükleyip konu ağacından seçtiği bölümü doğal Türkçe sesle dinlemesini;
sesli özet, bilgi kartı, aralıklı tekrar ve GenAI destekli testle çalışmasını; içeriğini arkadaşları ve çalışma
gruplarıyla paylaşmasını sağlayan bir sistem geliştirildi.

| Ölçü | Değer |
|---|---|
| REST uç noktası | 77 (`/api/v1`), ayrıca SignalR hub `/hubs/notifications` |
| Veritabanı | PostgreSQL 16, 23 tablo, 7 migration |
| Arka plan işleyicisi | 5 (belge işleme, test üretimi, ses parçaları, telefon bildirimi, tekrar hatırlatması) |
| Birim testi | Ana çözüm 238 senaryo; yapay zekâ modülleri 137 senaryo; hepsi başarılı |
| Fonksiyonel gereksinim | FG-1 – FG-8 tamamı; FG-9'dan cümle vurgulama ve çevrimdışı dinleme |

## 2. Problem ve gereksinimler

Problem tanımı ve gereksinimlerin tamamı [01-proje-tanimi.md](01-proje-tanimi.md) ve
[02-gereksinim-analizi.md](02-gereksinim-analizi.md) belgelerindedir. Gereksinimlerin kodda nerede karşılandığı
02 numaralı belgedeki izlenebilirlik tablosunda gösterilmiştir.

## 3. Mimari ve veritabanı

- **N-Tier:** `API → Business → DataAccess → Entities` ([03-mimari.md](03-mimari.md)). Yapay zekâ modülleri
  (`yapay-zeka-modulu/hafta6..hafta9`) Business'a başvurur ve API katmanında kaydedilir; Business'taki sağlayıcı
  arayüzlerini uygular. Modül kaydı olmazsa uygulamanın kendi kural tabanlı uygulamaları çalışır.
- **Veritabanı:** 23 tablo, ER diyagramı ve indeksler [04-veritabani.md](04-veritabani.md) belgesindedir.
  Migration'lar boş bir PostgreSQL 16 veritabanına sırayla uygulanarak doğrulandı; kod modeliyle snapshot'ın uyumu
  her test çalıştırmasında `ModelSnapshotTests` ile denetlenir.

## 4. Geliştirilen modüller

| Modül | Öne çıkanlar |
|---|---|
| Hesap (FG-1) | JWT + refresh token rotasyonu, BCrypt, RBAC, kodla şifre sıfırlama, KVKK'ya uygun hesap silme |
| Belge ve konu ağacı (FG-2, FG-5) | PdfPig / OpenXML ile metin çıkarma, başlık hiyerarşisinden konu ağacı, arka planda işleme |
| Seslendirme (FG-3) | Azure Neural TTS (yedek Piper), Redis + dosya önbelleği, imzalı ses bağlantıları, parçalı ses, kaldığı yerden devam |
| Sesli özet (FG-4) | Kısa/orta/detaylı; paragraf başı/sonu ağırlıklı TextRank (Hafta 9) |
| Bilgi kartı ve test (FG-6) | Kaynak kısıtlı GenAI kartları (yedek: kural tabanlı), düşük güvenli kart işareti, Groq ile test (yedek: Ollama, kural tabanlı) |
| Kart ve test yönetimi (FG-6) | Elle kart ekleme/silme, "Testlerim" listesi, günlük test kotası |
| Aralıklı tekrar (FG-6) | Leitner kutu sistemi (1/2/4/8/16 gün), kullanıcıya özel ilerleme, günlük hatırlatma |
| İşbirlikçi ağ (FG-7) | Arkadaşlık, gizlilik düzeyli paylaşım, çalışma grupları, akış, SignalR + Expo telefon bildirimi |
| Yönetim paneli (FG-8) | Şikâyet (yalnızca görülebilen içerik), otomatik gizleme, içerik kaldırma, askıya alma, kullanıcı listesi ve ayrıntısı, denetim kaydı |
| Ek özellikler (FG-9) | Okunan cümle zamanlaması, SHA-256 doğrulamalı çevrimdışı indirme paketi |

Uç noktaların tam listesi ve istemci notları ana [README](../README.md) dosyasındadır.

## 5. Test ve doğrulama

**Birim testleri.** Ana çözümde 238 senaryo (xUnit, FluentAssertions, EF Core bellek içi veritabanı, sahte saat).
Servis kayıtlarının tamamı açılışta doğrulanır (`ValidateOnBuild`). Yapay zekâ modüllerinin kendi test projelerinde
137 senaryo vardır.

**Gerçek veritabanı üzerinde uçtan uca deneme.** API, PostgreSQL 16 üzerinde çalıştırılıp HTTP istekleriyle denendi:

| Akış | Sonuç |
|---|---|
| Kayıt → .docx yükleme → konu ağacı → bilgi kartı → kart düzeltme → kısa özet → test → parçalı ses → cihaz kaydı → çıkış | Başarılı |
| 8. hafta raporundaki 8 aralıklı tekrar senaryosu (kutu geçişleri, sıralama, 404/400/401, veritabanında kutu = 6 reddi) | 8/8 beklenen sonuç |
| Çevrimdışı paket: imzalı bağlantıyla başlıksız indirme, SHA-256 ve boyut kontrolü, bozuk imza / başka kullanıcı / geçersiz ses adı reddi | Başarılı |
| Elle kart ekleme/silme, "Testlerim" ve kota, "Paylaşımlarım" ve profil sayaçları, paylaşımı geri alma, şikâyet erişim kontrolü, yönetim paneli kullanıcı listesi / ayrıntısı / denetim kaydı (19 kontrol) | Başarılı |

**Ekibin ölçümleri** (haftalık raporlardan):
- 100 eşzamanlı kullanıcıyla k6 yük testi: hata oranı %0, en yüksek p95 210 ms (7. hafta). Betik:
  [`tests/load/k6-yuk-testi.js`](../tests/load/k6-yuk-testi.js).
- Kaynak kısıtlı kart istemi: `openai/gpt-oss-120b` ile 30 kartın 28'i doğru (%93), metin dışı bilgi içeren kart yok
  (9. hafta, yapay zekâ modülü README'si).
- Kısa özet: beş örnek belgede paragraf başı/sonu cümlesi 6/10'dan 8/10'a çıktı (9. hafta).
- Kullanıcı denemesi: 5 katılımcı, SUS ortalaması 74,4 ("iyi" eşiği 68).

## 6. Karşılaşılan önemli sorunlar

| Sorun | Çözüm |
|---|---|
| Groq, `llama-3.3-70b-versatile` modelini 16 Ağustos 2026'da kapattı. | Model `openai/gpt-oss-120b` yapıldı ve ayardan okunur hâle getirildi. |
| Yapay zekâ modülleri ayrı klasörlerde duruyordu, API bunları kullanmıyordu. | Modüller API'de kaydedildi. Business'a iki arayüz eklendi (`IFlashcardContentGenerator`, `ITitleAwareSummarizer`). |
| Aralıklı tekrar modülü ilk olarak ana uygulamanın dışındaki ayrı bir projede yazılmıştı. | Hafta 8'de ana uygulamaya taşındı. |
| Mobil uygulamanın bazı ekranları (kart ekle/sil, "Testlerim", "Paylaşımlarım", yönetim paneli kullanıcıları ve denetim kaydı) backend'de karşılığı olmadığı için sahte veriyle çalışıyordu. | Eksik 10 uç nokta eklendi; mobil yalnızca istek adreslerini değiştirerek gerçek API'ye geçebilir. |
| Üst üste açılan iki PR'dan ikincisi, birincisi birleştikten sonra ara dala birleşti. | İçerik ayrı bir PR'la `main`'e alındı. Sonraki PR'ların hepsi doğrudan `main`'i hedefliyor. |

## 7. Sınırlamalar ve gelecek çalışmalar

- iOS telefon bildirimi ücretli Apple geliştirici hesabı gerektirdiği için kapsam dışı kaldı; iOS'ta bildirimler
  uygulama içinde gelir.
- Görsel zihin haritası (FG-9) yapılmadı.
- Konu ağacında arama, kullanıcı denemesinden gelen öneri olarak gelecek çalışmaya bırakıldı.
- Parçalı ses ve indirme paketi durum bilgisini bellekte tutar; sunucu yeniden başlarsa parçalar yeniden üretilir.
  Birden fazla sunucu kopyasında bu durum paylaşılan bir depoya taşınmalıdır.
- Çevrimiçi oynatmada cümle zamanlaması istemcide tahmin edilir; gerçek zamanlama indirme paketindeki parçalarda ve
  `.../audio/parts/{index}/timing` uç noktasında vardır.
