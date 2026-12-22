import { useMemo } from 'react';
import { filtrarPorBusca } from '../lib/busca';

/**
 * Filtra `itens` pelo `termo` (busca por nome, sem acento/caixa).
 * `textosDe` deve ser uma função estável (de módulo ou `useCallback`) para o memo valer.
 */
export function useBusca<T>(
  itens: T[],
  termo: string,
  textosDe: (item: T) => string[],
): T[] {
  return useMemo(() => filtrarPorBusca(itens, termo, textosDe), [itens, termo, textosDe]);
}
