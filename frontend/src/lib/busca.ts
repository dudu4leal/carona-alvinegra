/** Remove acentos, normaliza caixa, colapsa espaços e apara as pontas: "  José   Silva " → "jose silva". */
export function normalizar(texto: string): string {
  return texto
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim();
}

/** Termos da busca (separados por espaço), já normalizados; busca vazia → []. */
export function termosDaBusca(termo: string): string[] {
  const normalizado = normalizar(termo);
  return normalizado ? normalizado.split(' ') : [];
}

/**
 * Verdadeiro quando todos os termos da busca são substring de algum dos textos (concatenados por espaço).
 * Sem termos (busca vazia/só espaços) → sempre verdadeiro.
 */
export function corresponde(termo: string, textos: string[]): boolean {
  const termos = termosDaBusca(termo);

  if (termos.length === 0) {
    return true;
  }

  const alvo = textos.map(normalizar).join(' ');
  return termos.every((t) => alvo.includes(t));
}

/** Filtra `itens` pelo termo. Sem termos devolve o próprio array (mesma referência; sem cópia). */
export function filtrarPorBusca<T>(
  itens: T[],
  termo: string,
  textosDe: (item: T) => string[],
): T[] {
  if (termosDaBusca(termo).length === 0) {
    return itens;
  }

  return itens.filter((item) => corresponde(termo, textosDe(item)));
}
