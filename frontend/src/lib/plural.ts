/** "1 participante convocado" / "3 participantes convocados". */
export function plural(n: number, singular: string, plural: string): string {
  return `${n} ${n === 1 ? singular : plural}`;
}
