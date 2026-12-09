# 1. Proje Tanımı (Hafta 1)

## Problem

Öğrenciler kapsamlı ders notlarını sürekli okuyarak çalışmak zorunda kalmaktadır. Görsel yorgunluk, zaman kısıtı
ve işitsel öğrenme yatkınlığı bu süreci verimsiz kılabilir. Proje; ders notlarını doğal Türkçe sesle okuyan,
sesli özet, konu ağacı, bilgi kartı ve test üreten, öğrencilerin bu içerikleri birbiriyle paylaşabildiği
mobil bir öğrenme asistanı geliştirmeyi amaçlar.

## Amaç

Yazılı akademik materyalleri yüksek doğrulukla işleyerek doğal insan sesine dönüştüren; işitsel test ve bilgi
kartlarıyla öğrenme verimliliğini artıran ve öğrencilerin ürettikleri çalışma materyallerini paylaşabildiği
işbirlikçi, yapay zekâ destekli bir eğitim ekosistemi geliştirmek.

## Hedefler

| No | Hedef | Karşılayan gereksinim |
|---|---|---|
| 1 | Metin ayrıştırma ve doğal Türkçe seslendirme (TTS) | FG-2, FG-3 |
| 2 | Uzun belgelerden sesli özet | FG-4 |
| 3 | Başlık hiyerarşisinden konu ağacı ve seçilen bölümü dinleme | FG-5 |
| 4 | İşitsel bilgi kartları ve GenAI ile otomatik testler | FG-6 |
| 5 | İşbirlikçi öğrenme ağı (paylaşım, arkadaşlar, çalışma grupları) | FG-7 |
| 6 | Güvenli ve ölçeklenebilir katmanlı mimari | Fonksiyonel olmayan gereksinimler |

## Teknoloji Kararları

| Alan | Seçim | Gerekçe |
|---|---|---|
| Backend | C# · .NET 9 Web API | Katmanlı mimariye uygun, yerleşik bağımlılık enjeksiyonu, güçlü tip sistemi |
| Mimari | N-Tier (4 katman) | Sorumlulukların ayrılması, katmanların bağımsız test edilebilmesi |
| Veritabanı | PostgreSQL 16 (EF Core 9, Code-First) | Açık kaynak, `jsonb` desteği, ilişkisel model |
| Önbellek | Redis (yoksa bellek içi önbellek) | Konu ağacı ve belge ayrıntısının hızlı sunulması |
| Mobil | React Native (Expo) | Android ve iOS için tek kod tabanı |
| Dış servisler | Azure AI Speech (F0), Groq API | Ücretsiz katmanlar; arayüzlerle soyutlanır, yerel yedekleri (Piper, Ollama) vardır |

## İş Paketleri ve Görev Dağılımı

| İP | İş paketi | Sorumlu |
|---|---|---|
| 1 | Gereksinim Analizi ve UI/UX Tasarımı | Dilara Ertuğrul (tüm ekip katkısıyla) |
| 2 | Sistem Mimarisi ve Veritabanı Modellemesi | Abdulkerim Yılmaz |
| 3 | Metin Ayrıştırma ve NLP Modüllerinin Kodlanması | Yunus Dik |
| 4 | Backend (REST API) ve İşbirlikçi Ağ Geliştirme | Abdulkerim Yılmaz |
| 5 | TTS ve GenAI API Entegrasyonları | Yunus Dik |
| 6 | Frontend (İstemci) Geliştirme ve Servis Bağlantıları | Dilara Ertuğrul |
| 7 | Sistem Testleri, Optimizasyon ve Dokümantasyon | Tüm ekip |

| Üye | Numara | Rol |
|---|---|---|
| Dilara Ertuğrul | 235260088 | Mobil Uygulama (Frontend) Geliştirici ve UI/UX Tasarım Sorumlusu |
| Yunus Dik | 235260096 | Yapay Zekâ (NLP/TTS) Entegrasyon ve Veri Sorumlusu |
| Abdulkerim Yılmaz | 235260030 | Backend Geliştirici ve Sistem Mimarı |

## Yöntem

Proje Çevik (Agile) yaklaşımla, haftalık sprintler hâlinde yürütülür. Her sprint başında iş kalemleri gereksinim
kimlikleriyle (FG-x) eşleştirilir; kod GitHub üzerinde özellik dallarında geliştirilir ve ana dala birleştirilmeden
önce ekip içinde incelenir (pull request).
