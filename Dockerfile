# Sesli Öğrenme Asistanı API imajı (.NET 9)
# Derleme:  docker build -t sesli-asistan-api .
# Çalıştırma: docker compose up --build   (PostgreSQL ve Redis ile birlikte; bkz. docker-compose.yml)
# Seslendirme: Azure anahtarı yoksa imajdaki Piper ve Türkçe ses modeli (tr_TR-dfki-medium) kullanılır.

# ---- 1. aşama: derleme ----
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Önce yalnızca proje dosyaları kopyalanır: kod değişse de paket geri yükleme katmanı önbellekten gelir
COPY src/SesliAsistan.API/SesliAsistan.API.csproj src/SesliAsistan.API/
COPY src/SesliAsistan.Business/SesliAsistan.Business.csproj src/SesliAsistan.Business/
COPY src/SesliAsistan.DataAccess/SesliAsistan.DataAccess.csproj src/SesliAsistan.DataAccess/
COPY src/SesliAsistan.Entities/SesliAsistan.Entities.csproj src/SesliAsistan.Entities/
COPY yapay-zeka-modulu/hafta6/src/SesliAsistan.YapayZeka/SesliAsistan.YapayZeka.csproj yapay-zeka-modulu/hafta6/src/SesliAsistan.YapayZeka/
COPY yapay-zeka-modulu/hafta7/src/SesliAsistan.YapayZeka.Hafta7/SesliAsistan.YapayZeka.Hafta7.csproj yapay-zeka-modulu/hafta7/src/SesliAsistan.YapayZeka.Hafta7/
COPY yapay-zeka-modulu/hafta8/src/SesliAsistan.YapayZeka.Hafta8/SesliAsistan.YapayZeka.Hafta8.csproj yapay-zeka-modulu/hafta8/src/SesliAsistan.YapayZeka.Hafta8/
COPY yapay-zeka-modulu/hafta9/src/SesliAsistan.YapayZeka.Hafta9/SesliAsistan.YapayZeka.Hafta9.csproj yapay-zeka-modulu/hafta9/src/SesliAsistan.YapayZeka.Hafta9/
RUN dotnet restore src/SesliAsistan.API/SesliAsistan.API.csproj

COPY src/ src/
COPY yapay-zeka-modulu/hafta6/src/SesliAsistan.YapayZeka/ yapay-zeka-modulu/hafta6/src/SesliAsistan.YapayZeka/
COPY yapay-zeka-modulu/hafta7/src/SesliAsistan.YapayZeka.Hafta7/ yapay-zeka-modulu/hafta7/src/SesliAsistan.YapayZeka.Hafta7/
COPY yapay-zeka-modulu/hafta8/src/SesliAsistan.YapayZeka.Hafta8/ yapay-zeka-modulu/hafta8/src/SesliAsistan.YapayZeka.Hafta8/
COPY yapay-zeka-modulu/hafta9/src/SesliAsistan.YapayZeka.Hafta9/ yapay-zeka-modulu/hafta9/src/SesliAsistan.YapayZeka.Hafta9/
RUN dotnet publish src/SesliAsistan.API/SesliAsistan.API.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---- Piper (yerel Türkçe seslendirme) ----
# Piper programı GitHub'dan, Türkçe ses modeli Hugging Face'ten indirilir. İşlemciye göre (Intel/AMD ya da
# Apple Silicon/ARM) doğru sürüm seçilir.
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS piper
ARG PIPER_VERSION=2023.11.14-2
ARG PIPER_VOICE_URL=https://huggingface.co/rhasspy/piper-voices/resolve/v1.0.0/tr/tr_TR/dfki/medium/tr_TR-dfki-medium.onnx
RUN set -eux; \
    arch="$(uname -m)"; \
    case "$arch" in x86_64|aarch64) ;; *) echo "Piper bu işlemciyi desteklemiyor: $arch"; exit 1 ;; esac; \
    curl -fsSL "https://github.com/rhasspy/piper/releases/download/${PIPER_VERSION}/piper_linux_${arch}.tar.gz" | tar -xz -C /opt; \
    mkdir -p /opt/piper-voices; \
    curl -fsSL -o /opt/piper-voices/tr_TR-dfki-medium.onnx "${PIPER_VOICE_URL}"; \
    curl -fsSL -o /opt/piper-voices/tr_TR-dfki-medium.onnx.json "${PIPER_VOICE_URL}.json"

# ---- 2. aşama: çalışma ----
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime

# Azure Speech SDK (okunan cümle zamanlaması) Linux'ta libssl ve libasound2 ister; yoksa zamanlama tahmin edilir.
# ffmpeg, Piper'ın ürettiği WAV sesi MP3'e çevirir (dosyalar küçülür, Azure ile aynı biçimde saklanır).
RUN apt-get update \
    && apt-get install -y --no-install-recommends libssl3 libasound2 ca-certificates ffmpeg \
    && rm -rf /var/lib/apt/lists/*

COPY --from=piper /opt/piper /opt/piper
COPY --from=piper /opt/piper-voices /opt/piper-voices

WORKDIR /app
COPY --from=build /app .

# Yüklenen belgeler, ses dosyaları, kota ve kart düzeltme kayıtları bu klasörde tutulur (kalıcı birim)
RUN mkdir -p /app/storage && chown -R $APP_UID /app/storage
VOLUME /app/storage

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    Piper__Enabled=true \
    Piper__ExecutablePath=/opt/piper/piper \
    Piper__ModelPath=/opt/piper-voices/tr_TR-dfki-medium.onnx \
    Piper__FfmpegPath=ffmpeg
EXPOSE 8080

# Kök olmayan kullanıcı (.NET 8+ imajlarındaki "app" kullanıcısı)
USER $APP_UID
ENTRYPOINT ["dotnet", "SesliAsistan.API.dll"]
