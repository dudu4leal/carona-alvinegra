/** 1234.5 → "R$ 1.234,50"; -1234.5 → "-R$ 1.234,50" (sem toLocaleString/ICU). */
export function formatarMoeda(valor: number): string {
  const [inteiro, centavos] = Math.abs(valor).toFixed(2).split('.');
  const comMilhar = inteiro.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${valor < 0 ? '-' : ''}R$ ${comMilhar},${centavos}`;
}

/** 62.5 → "62,5%"; -68.4 → "-68,4%"; null → "—". */
export function formatarPercentual(valor: number | null): string {
  return valor === null ? '—' : `${valor.toFixed(1).replace('.', ',')}%`;
}
