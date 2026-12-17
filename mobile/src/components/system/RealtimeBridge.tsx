import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';
import { useEffect } from 'react';
import { AppState } from 'react-native';

import { refreshSession } from '@/api/client';
import { apiConfig } from '@/api/config';
import { addGroupMessage, groupMessagesKey, removeGroupMessage, type GroupMessageDto, type GroupMessagesData, type NotificationDto } from '@/api/social';
import { tokenStorage } from '@/api/tokenStorage';
import { registerDevice, setupNotifications } from '@/lib/notifications';
import { useAuthStore } from '@/store/auth';

/**
 * Anlık bildirimler (SignalR · /hubs/notifications, olay adı "notification").
 * Oturum açıkken ve uygulama ön plandayken bağlı kalır; gelen bildirim listeye hemen eklenir,
 * ilgili ekranlar (arkadaşlar, testler, gruplar) yenilenir. Grup sohbeti mesajları "groupMessage" olayıyla gelir. Bağlantı yokken GET /notifications zaten çalışır.
 */
export function RealtimeBridge() {
  const qc = useQueryClient();
  const signedIn = useAuthStore((s) => s.status === 'signedIn');

  const adminMode = useAuthStore((s) => s.adminMode);

  useEffect(() => setupNotifications(), []);

  // Oturum açılınca telefon bildirimi için cihaz kaydı yenilenir (anahtar değişmiş olabilir).
  useEffect(() => {
    if (signedIn && !adminMode) void registerDevice();
  }, [signedIn, adminMode]);

  useEffect(() => {
    if (apiConfig.useMock || !signedIn) return;
    let conn: HubConnection | null = new HubConnectionBuilder()
      .withUrl(`${apiConfig.baseUrl}/hubs/notifications`, {
        // Anahtarın bitmesine az kaldıysa önce yenilenir; sunucu anahtarı access_token sorgu parametresinden okur.
        accessTokenFactory: async () => {
          const exp = await tokenStorage.getExpiresAt();
          if (exp && exp - Date.now() < 60_000) return (await refreshSession()) ?? '';
          return (await tokenStorage.getAccessToken()) ?? '';
        },
      })
      .withAutomaticReconnect([0, 2000, 10000, 30000])
      .configureLogging(LogLevel.None)
      .build();

    conn.on('notification', (n: NotificationDto) => {
      qc.setQueryData<NotificationDto[]>(['notifications'], (old) => [n, ...(old ?? []).filter((x) => x.id !== n.id)]);
      const m = `${n.title} ${n.message}`.toLocaleLowerCase('tr-TR');
      if (m.includes('arkadaş')) qc.invalidateQueries({ queryKey: ['friends'] });
      if (m.includes('test')) qc.invalidateQueries({ queryKey: ['quizzes'] });
      if (m.includes('grup') || m.includes('paylaş')) qc.invalidateQueries({ queryKey: ['feed'] });
    });

    // Grup sohbeti: yeni mesaj açık sohbete anında eklenir; grup paylaşımları da yenilenir.
    conn.on('groupMessage', (msg: GroupMessageDto) => {
      qc.setQueryData<GroupMessagesData>(groupMessagesKey(msg.groupId), (old) => addGroupMessage(old, msg));
    });
    conn.on('groupMessageDeleted', (e: { groupId: string; messageId: string }) => {
      qc.setQueryData<GroupMessagesData>(groupMessagesKey(e.groupId), (old) => removeGroupMessage(old, e.messageId));
    });

    const start = async () => {
      if (!conn || conn.state !== HubConnectionState.Disconnected) return;
      try {
        await conn.start();
        // Bağlantı kopukken gelmiş olabilecekleri de al.
        qc.invalidateQueries({ queryKey: ['notifications'] });
      } catch {
        // Sunucuya ulaşılamazsa sessizce geç; liste 60 sn'de bir zaten yenileniyor.
      }
    };
    void start();

    const sub = AppState.addEventListener('change', (s) => {
      if (s === 'active') void start();
      else if (s === 'background') void conn?.stop();
    });
    return () => {
      sub.remove();
      void conn?.stop();
      conn = null;
    };
  }, [signedIn, qc]);

  return null;
}
