import { AUTO_HIDE_AT, groupReports, type ContentReportDto } from '@/api/admin';

const r = (id: string, contentId: string, reason: string, status = 0): ContentReportDto => ({
  id, sharedContentId: contentId, contentTitle: `İçerik ${contentId}`, contentType: 2, reporterId: `u${id}`, reporterName: 'K', reason, status, reportCount: 1, createdAt: new Date().toISOString(), ownerId: 'o1', ownerName: 'Sahip',
});

describe('şikâyet kuyruğu (7.2)', () => {
  it('aynı içeriğe gelen şikâyetleri tek kartta toplar ve çoktan aza sıralar', () => {
    const g = groupReports([r('1', 'a', 'Spam'), r('2', 'b', 'Yanlış bilgi'), r('3', 'b', 'Yanlış bilgi: 2NF ile 3NF karışmış'), r('4', 'b', 'Spam')]);
    expect(g.map((x) => x.sharedContentId)).toEqual(['b', 'a']);
    expect(g[0]!.count).toBe(3);
    expect(g[0]!.reasons[0]).toEqual({ reason: 'Yanlış bilgi', count: 2 });
    expect(g[0]!.notes).toEqual(['2NF ile 3NF karışmış']);
  });
  it(`${AUTO_HIDE_AT} ve üzeri açık şikâyette içeriği otomatik gizlenmiş sayar`, () => {
    const many = Array.from({ length: AUTO_HIDE_AT }, (_, i) => r(String(i), 'c', 'Spam'));
    expect(groupReports(many)[0]!.autoHidden).toBe(true);
    expect(groupReports(many.slice(1))[0]!.autoHidden).toBe(false);
    expect(groupReports(many.map((x) => ({ ...x, status: 4 })))[0]!.autoHidden).toBe(false);
  });
});
