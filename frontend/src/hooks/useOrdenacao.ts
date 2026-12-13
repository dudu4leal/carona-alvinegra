import { useMemo, useState } from 'react';

export type Direcao = 'asc' | 'desc';

export function useOrdenacao<T, C extends string>(
  itens: T[],
  comparar: (a: T, b: T, campo: C) => number,
  campoInicial: C,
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
    return [...itens].sort((a, b) => comparar(a, b, campo) * fator);
  }, [itens, comparar, campo, direcao]);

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
