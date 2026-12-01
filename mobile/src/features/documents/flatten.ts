import type { SectionNodeDto } from '@/types/api';

export type Flat = { node: SectionNodeDto; group: string };

/** Konu ağacını dinleme sırasındaki düz bölüm listesine çevirir (alt başlığı olmayan başlık tek bölüm sayılır). */
export function flatten(sections: SectionNodeDto[]): Flat[] {
  const out: Flat[] = [];
  for (const s of sections) {
    if (s.children.length === 0) out.push({ node: s, group: s.title });
    for (const c of s.children) out.push({ node: c, group: s.title });
  }
  return out;
}
