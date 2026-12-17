import { addGroupMessage, removeGroupMessage, type GroupMessageDto, type GroupMessagesData } from '../src/api/social';

const msg = (id: string, minute: number, pending = false): GroupMessageDto => ({
  id,
  groupId: 'g1',
  sender: { id: 'u1', displayName: 'Dilara' },
  text: id,
  createdAt: new Date(Date.UTC(2026, 11, 17, 9, minute)).toISOString(),
  pending,
});

// İlk sayfa en yeni mesajlar, ikinci sayfa daha eskiler.
const data = (): GroupMessagesData => ({
  pages: [
    { items: [msg('m3', 3), msg('m4', 4)], hasMore: true },
    { items: [msg('m1', 1), msg('m2', 2)], hasMore: false },
  ],
  pageParams: [null, msg('m3', 3).createdAt],
});

describe('grup sohbeti önbelleği', () => {
  it('yeni mesajı ilk sayfanın sonuna ekler', () => {
    const out = addGroupMessage(data(), msg('m5', 5))!;
    expect(out.pages[0]!.items.map((m) => m.id)).toEqual(['m3', 'm4', 'm5']);
    expect(out.pages[1]!.items.map((m) => m.id)).toEqual(['m1', 'm2']);
  });

  it('aynı mesaj ikinci kez gelirse (SignalR + yanıt) tekrar eklemez', () => {
    const once = addGroupMessage(data(), msg('m5', 5));
    const twice = addGroupMessage(once, msg('m5', 5))!;
    expect(twice.pages[0]!.items.filter((m) => m.id === 'm5')).toHaveLength(1);
  });

  it('bekleyen kopyanın yerine sunucudan gelen mesajı koyar', () => {
    const withTemp = addGroupMessage(data(), msg('tmp-1', 5, true));
    const out = addGroupMessage(withTemp, msg('m5', 5), 'tmp-1')!;
    expect(out.pages[0]!.items.map((m) => m.id)).toEqual(['m3', 'm4', 'm5']);
  });

  it('SignalR mesajı yanıttan önce gelse de tek kopya kalır', () => {
    const withTemp = addGroupMessage(data(), msg('tmp-1', 5, true));
    const viaSignalR = addGroupMessage(withTemp, msg('m5', 5));
    const out = addGroupMessage(viaSignalR, msg('m5', 5), 'tmp-1')!;
    expect(out.pages[0]!.items.map((m) => m.id)).toEqual(['m3', 'm4', 'm5']);
  });

  it('silinen mesajı hangi sayfada olursa olsun kaldırır', () => {
    const out = removeGroupMessage(data(), 'm2')!;
    expect(out.pages[1]!.items.map((m) => m.id)).toEqual(['m1']);
  });

  it('sohbet henüz yüklenmediyse önbelleğe dokunmaz', () => {
    expect(addGroupMessage(undefined, msg('m5', 5))).toBeUndefined();
  });
});
