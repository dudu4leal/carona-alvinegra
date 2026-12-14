import { useMemo, useState } from 'react';

export type Direcao = 'asc' | 'desc';

/** Desempate padrão das listas: nome crescente, ignorando acento e caixa. */
export function compararPorNome(a: { nome: string }, b: { nome: string }): number {
  return a.nome.localeCompare(b.nome, 'pt-BR', { sensitivity: 'base' });
}

export function useOrdenacao<T, C extends string>(
  itens: T[],
  comparar: (a: T, b: T, campo: C) => number,
  campoInicial: C,
  desempatar?: (a: T, b: T) => number,
): {
  ordenados: T[];
  campo: C;
  direcao: Direcao;
  ordenarPor: (campo: C) => void;
} {
  const [campo, setCampo] = useState<C>(campoInicial);
  const [direcao, setDirecao] = useState<Direcao>('asc');

  const ordenados = useMemo(() => {
    const fator = direcao === 'asc' ? 1 : -1;

    // A direção vale só para o critério principal; o desempate é sempre crescente.
    return [...itens].sort(
      (a, b) => comparar(a, b, campo) * fator || desempatar?.(a, b) || 0,
    );
  }, [itens, comparar, campo, direcao, desempatar]);

  function ordenarPor(novoCampo: C) {
    if (novoCampo === campo) {
      setDirecao((atual) => (atual === 'asc' ? 'desc' : 'asc'));
      return;
    }

    setCampo(novoCampo);
    setDirecao('asc');
  }

  return { ordenados, campo, direcao, ordenarPor };
}
