// Hafta 7 · 100 eşzamanlı kullanıcı yük testi (k6, açık kaynak).
//
// Çalıştırma (API, PostgreSQL ve Redis ayaktayken):
//   k6 run -e BASE_URL=http://localhost:5180 -e PASSWORD='Guclu1234' tests/load/k6-yuk-testi.js
//
// Ölçüt (Gereksinim Analizi): AI/ses üretimi hariç API yanıtı p95 ≤ 500 ms, 100 kullanıcıda hata oranı < %1.
// Dış servis kotasını harcamamak için API'yi Tts:Provider=Mock ve boş Groq:ApiKey ile çalıştırın.
// Giriş uç noktası BCrypt nedeniyle kasıtlı olarak yavaştır ve ayrı eşikle değerlendirilir.
// Not: Genel istek sınırı kullanıcı başına dakikada 300 istektir; her sanal kullanıcı kendi hesabıyla girer.

import http from 'k6/http';
import { check, group, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5180';
const PASSWORD = __ENV.PASSWORD || 'Guclu1234';
const API = `${BASE_URL}/api/v1`;

export const options = {
  scenarios: {
    ogrenciler: {
      executor: 'ramping-vus',
      stages: [
        { duration: '2m', target: 100 },  // 2 dakikada 100 kullanıcıya çık
        { duration: '10m', target: 100 }, // 10 dakika sabit tut
        { duration: '30s', target: 0 },
      ],
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{tip:api}': ['p(95)<500'],
    'http_req_duration{tip:giris}': ['p(95)<1500'],
  },
};

const json = (token) => ({
  headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
  tags: { tip: 'api' },
});

// Her sanal kullanıcı bir kez kayıt olur / giriş yapar ve erişim anahtarını saklar
let token = null;

function oturumAc() {
  const email = `yuk-${__VU}@test.local`;
  http.post(`${API}/auth/register`, JSON.stringify({ email, password: PASSWORD, fullName: `Yük Testi ${__VU}` }), {
    headers: { 'Content-Type': 'application/json' },
    tags: { tip: 'giris' },
    responseCallback: http.expectedStatuses(201, 200, 409),
  });
  const res = http.post(`${API}/auth/login`, JSON.stringify({ email, password: PASSWORD }), {
    headers: { 'Content-Type': 'application/json' },
    tags: { tip: 'giris' },
  });
  check(res, { 'giriş 200': (r) => r.status === 200 });
  token = res.json('accessToken');
}

export default function () {
  if (!token) oturumAc();

  group('Belgelerim ve konu ağacı', () => {
    const list = http.get(`${API}/documents?page=1&pageSize=20`, json(token));
    check(list, { 'belgeler 200': (r) => r.status === 200 });
    const items = list.status === 200 ? list.json('items') || [] : [];
    if (items.length > 0) {
      const detail = http.get(`${API}/documents/${items[0].id}`, json(token));
      check(detail, { 'belge ayrıntısı 200': (r) => r.status === 200 });
    }
  });

  group('Akış ve bildirimler', () => {
    check(http.get(`${API}/feed`, json(token)), { 'akış 200': (r) => r.status === 200 });
    check(http.get(`${API}/notifications`, json(token)), { 'bildirimler 200': (r) => r.status === 200 });
  });

  group('Desteler ve profil', () => {
    check(http.get(`${API}/flashcard-decks`, json(token)), { 'desteler 200': (r) => r.status === 200 });
    check(http.get(`${API}/users/me`, json(token)), { 'profil 200': (r) => r.status === 200 });
  });

  sleep(1 + Math.random() * 2);
}
