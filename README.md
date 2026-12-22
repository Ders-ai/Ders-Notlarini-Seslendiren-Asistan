# DersAI — Ders Notlarını Seslendiren Öğrenme Asistanı

PDF ya da Word ders notunu yükle; DersAI başlıklara ayırsın, doğal Türkçe sesle okusun, özetini çıkarsın,
bilgi kartı ve test hazırlasın. Hazırladığın içerikleri arkadaşlarınla ve çalışma gruplarınla paylaş.

Fırat Üniversitesi · Bilgisayar Mühendisliği · Tasarım Projesi

## Ekranlar

| | | | |
|:-:|:-:|:-:|:-:|
| <img src="docs/ekranlar/01-bugun.png" width="190"><br>Bugün | <img src="docs/ekranlar/02-kitaplik.png" width="190"><br>Kitaplık | <img src="docs/ekranlar/03-konu-agaci.png" width="190"><br>Konu ağacı | <img src="docs/ekranlar/04-oynatici.png" width="190"><br>Oynatıcı |
| <img src="docs/ekranlar/05-ozet.png" width="190"><br>Sesli özet | <img src="docs/ekranlar/06-bilgi-karti.png" width="190"><br>Bilgi kartları | <img src="docs/ekranlar/07-test.png" width="190"><br>Test | <img src="docs/ekranlar/08-grup.png" width="190"><br>Çalışma grubu |

## Özellikler

- **Konu ağacı:** PDF ve .docx notları başlıklarına göre bölümlere ayrılır.
- **Sesli dinleme:** Doğal Türkçe ses (Piper, Azure), okunan cümle vurgulanır, kaldığın yerden devam edilir, çevrimdışı indirilebilir.
- **Sesli özet:** Kısa, orta ya da detaylı; yalnızca nottaki bilgilerden (TextRank + Groq).
- **Bilgi kartları:** Yapay zekâ ile üretilir, 5 kutulu Leitner sistemiyle aralıklı tekrar.
- **Testler:** Bölümden çoktan seçmeli sorular, açıklamalı sonuçlar.
- **Birlikte çalışma:** Arkadaşlar, davet kodlu gruplar, grup sohbeti, deste/test/özet paylaşımı, akış.
- **Yönetim paneli:** Şikâyet inceleme, moderasyon ve denetim kaydı.

## Teknolojiler

| Katman | Teknoloji |
|---|---|
| Mobil | React Native (Expo SDK 58), TypeScript, Expo Router, TanStack Query, Zustand |
| Backend | .NET 9 Web API, N-Tier mimari, EF Core 9, PostgreSQL 16, Redis, SignalR |
| Yapay zekâ | Groq (`gpt-oss-120b`), TextRank, Piper TTS (`tr_TR-dfki-medium`), Azure AI Speech |
| Altyapı | Docker Compose, xUnit, Jest |

## Hızlı başlangıç

```bash
cp .env.example .env              # JWT_SECRET ve POSTGRES_PASSWORD'ü doldurun
docker compose up -d --build      # API: http://localhost:5180 · sağlık: /health

cd mobile && npm install
cp .env.example .env              # EXPO_PUBLIC_API_URL (emülatör: http://10.0.2.2:5180)
npx expo start --go               # Expo Go ile telefonda ya da emülatörde aç
```

Groq ve Azure anahtarları isteğe bağlıdır: boş bırakılırsa ses Piper ile, kartlar ve testler kural tabanlı üretilir.

## Depo yapısı

| Klasör | İçerik |
|---|---|
| [`mobile/`](mobile/README.md) | Mobil uygulama |
| [`src/`](docs/backend.md) | Backend (Entities → DataAccess → Business → API) |
| [`yapay-zeka-modulu/`](yapay-zeka-modulu/README.md) | Haftalık yapay zekâ modülleri (NLP, TTS, GenAI) |
| `tests/` | Birim testleri ve k6 yük testi |
| [`docs/`](docs/README.md) | Gereksinimler, mimari, veritabanı, final raporu |

Backend yapılandırması, ortam değişkenleri ve 77 uç noktanın tam listesi: [docs/backend.md](docs/backend.md)

## Ekip

| | Rol |
|---|---|
| Dilara Ertuğrul | Mobil uygulama ve UI/UX tasarım |
| Abdulkerim Yılmaz | Backend ve sistem mimarisi |
| Yunus Dik | Yapay zekâ (NLP, TTS) entegrasyonu |
