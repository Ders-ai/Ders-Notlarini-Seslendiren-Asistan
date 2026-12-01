# Yunus Dik — haftalık çalışmalar

Yapay Zeka (NLP/TTS) Entegrasyon ve Veri Sorumlusu görevleri, haftalık raporlara göre.

| Hafta | İçerik | Konum |
|---|---|---|
| 1 | Görev ve kapsam notu (rol, iş paketleri, girdi/çıktı taslağı, aday araçlar, riskler) | `hafta1/` |
| 2 | Yapay zekâ modülleri gereksinim belirtimi (16 FG, 8 FOG, servis değerlendirme ölçütleri) | `hafta2/` |
| 3 | Metin çıkarma (PdfPig, OpenXML SDK), başlık tespiti, konu ağacı, arka plan işleme — çalışır .NET 9 backend ve 57 birim testi | `hafta3/backend/` |

## Hafta 3 backend hakkında not

`hafta3/backend/` ayrı bir .NET çözümüdür (`DersAsistani.*`) ve repodaki ana backend'den (`src/SesliAsistan.*`) bağımsızdır.
Metin çıkarma ve konu ağacı kodu `hafta3/backend/src/DersAsistani.Business/TextProcessing/` altındadır; ayrıntılar
`hafta3/backend/README.md` içindeki "Metin çıkarma ve konu ağacı" bölümündedir.

```bash
cd yunus-dik/hafta3/backend
dotnet test                      # 57 test
docker compose up -d && dotnet run --project src/DersAsistani.API
```

`hafta3/ornek-belgeler/`: uçtan uca denemede kullanılan Türkçe .docx, 3 sayfalık PDF ve taranmış (metinsiz) PDF örnekleri.
