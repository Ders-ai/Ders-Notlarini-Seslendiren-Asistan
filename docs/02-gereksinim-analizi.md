# 2. Gereksinim Analizi (Hafta 2)

Gereksinimler IEEE 830 / ISO/IEC/IEEE 29148 yapısına göre sınıflandırılmış, MoSCoW yöntemiyle önceliklendirilmiştir
(M: Mutlaka, S: Olmalı, C: Olabilir). Fonksiyonel olmayan gereksinimler ISO/IEC 25010 kalite modeline göre gruplanmıştır.
Son sütun, gereksinimin backend'de hangi bileşenle karşılandığını gösterir (izlenebilirlik).

## Kullanıcı Rolleri

| Rol | Açıklama | Sistemdeki karşılığı |
|---|---|---|
| Öğrenci | Belge yükler, dinler; özet, kart ve test üretir; içerik paylaşır, çalışma grubu yönetir | `UserRole.Student`, `StudentOrAdmin` politikası |
| Yönetici | Kullanıcıları ve şikâyet edilen içerikleri denetler | `UserRole.Admin`, `AdminOnly` politikası |
| Dış servisler | TTS (ses sentezi) ve GenAI (soru üretimi) sağlayıcıları | `ITtsProvider`, `IQuizGenerator` arayüzleri |

## Fonksiyonel Gereksinimler

| ID | Modül | Gereksinim | Öncelik | Backend karşılığı |
|---|---|---|---|---|
| FG-1 | Hesap Yönetimi | Kayıt, giriş-çıkış, profil güncelleme, şifre sıfırlama | M | `AuthController`, `UsersController`, `AuthService` |
| FG-2 | Belge Yükleme | PDF/.docx yükleme, yapıyı koruyarak metin çıkarma, hata uyarısı, listeleme ve silme | M | `DocumentsController`, `DocumentService`, `DocumentProcessingWorker` |
| FG-3 | Seslendirme | Doğal Türkçe ses, oynat/duraklat, sarma, kaldığı yerden devam, hız ve ses seçimi | M | `TtsService`, `AudioController`, `ListeningProgressService` |
| FG-4 | Sesli Özet | Kısa/orta/detaylı, seslendirilebilir özet | M | `SummaryService`, paragraf ağırlıklı özetleyici (yapay zekâ modülü, Hafta 9) |
| FG-5 | Konu Ağacı | Başlık hiyerarşisinden gezinme, seçilen bölümü dinleme | M | `HeadingDetector`, `SectionBuilder`, `document_sections` |
| FG-6 | Kart ve Testler | Otomatik bilgi kartı, GenAI ile çoktan seçmeli test, puanlama, başarı geçmişi | M | `FlashcardService` (kaynak kısıtlı GenAI kartları), `ReviewService` (Leitner aralıklı tekrar), `QuizService` |
| FG-7 | İşbirlikçi Ağ | Arkadaşlık, gizlilik düzeyli paylaşım, çalışma grupları, bildirimler | S | `Friendship/Share/StudyGroup/Feed/NotificationService`, `NotificationHub` |
| FG-8 | Yönetim Paneli | Kullanıcı ve içerik yönetimi, şikâyet inceleme, içerik kaldırma | S | `AdminController`, `ModerationService` |
| FG-9 | Ek Özellikler | Okunan cümleyi vurgulama, çevrimdışı dinleme, görsel zihin haritası | C | Cümle zamanlaması ve indirme paketi: `OfflineAudioController` + yapay zekâ modülü (Hafta 8); zihin haritası yapılmadı |

## Fonksiyonel Olmayan Gereksinimler

| Kategori | Gereksinim ve ölçüt | Backend karşılığı |
|---|---|---|
| Performans | API yanıtı ≤ 500 ms (AI/ses hariç); önbellekteki sesin başlaması ≤ 2 sn; ağır işler asenkron | Belge işleme ve test üretimi kuyruk + arka plan işleyicisiyle; ses önbelleği (`audio_assets` benzersiz indeksi); Redis önbelleği |
| Ölçeklenebilirlik | En az 100 eşzamanlı kullanıcı | Durumsuz JWT kimlik doğrulama; sayfalı listeler ve indeksli sorgular |
| Güvenlik | JWT, BCrypt, RBAC, HTTPS, dosya tür/boyut kontrolü (≤ 20 MB) | JWT + yenileme anahtarı rotasyonu, BCrypt (iş faktörü 12), rol ve kaynak tabanlı yetkilendirme, `UseHttpsRedirection`, magic bytes kontrolü, istek sınırı |
| Gizlilik | KVKK uyumu ve hesap silme hakkı | `DELETE /api/v1/users/me` (yumuşak silme), başkasının kaydına 404 |
| Kullanılabilirlik | Yüklemeden dinlemeye en fazla 3 adım | Yükle → konu ağacından bölüm seç → dinle |
| Taşınabilirlik / Bakım | Android ve iOS; N-Tier; değiştirilebilir sağlayıcılar | React Native; 4 katman; Strateji deseniyle `ITtsProvider` / `IQuizGenerator` |
| Güvenilirlik | Dış servis hatasında yeniden deneme ve bilgilendirme; metin çıkarmada içerik kaybı < %5 | Azure ve Groq çağrılarında üstel geri çekilmeyle yeniden deneme; sahte (mock) ve yerel yedek sağlayıcılar |

## Kısıtlar ve Varsayımlar

- Teknoloji: C# .NET 9 Web API, React Native, PostgreSQL 16, Redis.
- İlk sürümde yalnızca Türkçe ve metin tabanlı PDF/.docx desteklenir; taranmış belgeler için OCR bu dönem kapsam dışıdır.
- TTS ve GenAI dış API kotalarına bağlıdır; yalnızca ücretsiz katmanlar kullanılır, ücretli plana geçilmez.
- Dönem sonunda "Mutlaka" öncelikli gereksinimler MVP olarak teslim edilir.
- Kullanıcıların internet bağlantılı akıllı telefonu olduğu ve yüklenen notların paylaşılabilir nitelikte olduğu varsayılır.
