/** Derive the permutation from the question id and the number of options. */
export function orderForPrint<T>(questionId: string, options: readonly T[]): T[] {
  let seed = 2166136261;
  for (let i = 0; i < questionId.length; i++) {
    seed = Math.imul(seed ^ questionId.charCodeAt(i), 16777619);
  }

  return pickInOrder(options, seed || 1);
}

function pickInOrder<T>(remaining: readonly T[], seed: number): T[] {
  if (remaining.length < 2) return [...remaining];
  // Advance the xorshift32 generator once for each pick.
  let next = seed ^ (seed << 13);
  next ^= next >>> 17;
  next ^= next << 5;
  const index = (next >>> 0) % remaining.length;
  const rest = [...remaining.slice(0, index), ...remaining.slice(index + 1)];
  return [remaining[index], ...pickInOrder(rest, next)];
}
