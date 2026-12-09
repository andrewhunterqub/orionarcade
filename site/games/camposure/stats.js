// A short summary of the session's photos: how many, average readiness, and the most common fix.
export function sessionSummary(photos) {
  const originals = photos.filter((photo) => photo.reason !== 'edit');
  if (!originals.length) return '';
  const scores = originals.map((photo) => photo.score).filter(Number.isFinite);
  const counts = new Map();
  for (const photo of originals) {
    // The first note is the direction that was showing when the photo was taken (skip automatic notes).
    const note = (photo.notes || []).find((text) => !/^(Night mode|Straightened|Someone may|The phone was|Enhanced|Reframed)/.test(text));
    if (note) counts.set(note, (counts.get(note) || 0) + 1);
  }
  const [common, times] = [...counts.entries()].sort((a, b) => b[1] - a[1])[0] || [];
  const parts = [`${originals.length} photo${originals.length === 1 ? '' : 's'}`];
  if (scores.length) parts.push(`average readiness ${Math.round(scores.reduce((a, b) => a + b, 0) / scores.length)}`);
  if (common && times > 1) parts.push(`most common fix: “${common}” (${times}×)`);
  return parts.join(' · ');
}
