import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Alert } from 'react-native';

import { GROUP_MEMBER_LIMIT, socialApi } from '@/api/social';
import { Button, Input, Sheet, Text } from '@/components/ui';

/** Grup oluştur: ad zorunlu (3–60 karakter), açıklama isteğe bağlı. Davet kodu sunucuda üretilir. */
export function CreateGroupSheet({ visible, onClose }: { visible: boolean; onClose: () => void }) {
  const qc = useQueryClient();
  const [name, setName] = useState('');
  const [desc, setDesc] = useState('');
  const [busy, setBusy] = useState(false);
  const valid = name.trim().length >= 3 && name.trim().length <= 60;

  const submit = async () => {
    setBusy(true);
    try {
      const g = await socialApi.createGroup(name, desc.trim() || undefined);
      qc.invalidateQueries({ queryKey: ['groups'] });
      setName('');
      setDesc('');
      onClose();
      router.push({ pathname: '/grup/[id]', params: { id: g.id } });
    } catch (e) {
      Alert.alert('Grup oluşturulamadı', e instanceof Error ? e.message : '');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Sheet visible={visible} onClose={onClose}>
      <Text variant="h2">Grup oluştur</Text>
      <Input label="Grup adı" value={name} onChangeText={setName} placeholder="Örn. VY Çalışma Grubu" maxLength={60} autoFocus />
      <Input label="Açıklama (isteğe bağlı)" value={desc} onChangeText={setDesc} placeholder="Hangi ders için?" maxLength={200} />
      <Text variant="caption" tone="secondary">
        Gruba en fazla {GROUP_MEMBER_LIMIT} kişi katılabilir. Oluşturunca 8 karakterlik bir davet kodu alırsın.
      </Text>
      <Button title="Oluştur" loading={busy} disabled={!valid} onPress={submit} />
    </Sheet>
  );
}
