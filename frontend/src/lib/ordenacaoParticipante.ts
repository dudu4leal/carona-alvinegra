import { compararPorNome } from '../hooks/useOrdenacao';
import type { Grupo, Rota } from '../types';

export type CampoParticipante = 'nome' | 'rota' | 'grupo';

export const CAMPOS_ORDENACAO_PARTICIPANTE: { valor: CampoParticipante; label: string }[] = [
  { valor: 'nome', label: 'Nome' },
  { valor: 'rota', label: 'Rota' },
  { valor: 'grupo', label: 'Grupo' },
];

export interface ParticipanteOrdenavel {
  nome: string;
  rota: Rota;
  grupoId: string | null;
}

/**
 * Comparador das tabelas de participante (Participantes e Participantes do jogo).
 * Devolve só o critério principal: o desempate (`compararPorNome`) é o 4º argumento do `useOrdenacao`.
 */
export function criarComparadorParticipante(
  grupoPorId: Map<string, Grupo>,
): (a: ParticipanteOrdenavel, b: ParticipanteOrdenavel, campo: CampoParticipante) => number {
  return (a, b, campo) => {
    switch (campo) {
      case 'rota':
        return a.rota.localeCompare(b.rota, 'pt-BR');

      case 'grupo': {
        const nomeA = a.grupoId ? grupoPorId.get(a.grupoId)?.nome ?? '' : '';
        const nomeB = b.grupoId ? grupoPorId.get(b.grupoId)?.nome ?? '' : '';

        // Participantes sem grupo vão para o fim na ordem crescente.
        if (!nomeA && !nomeB) {
          return 0;
        }

        if (!nomeA) {
          return 1;
        }

        if (!nomeB) {
          return -1;
        }

        return nomeA.localeCompare(nomeB, 'pt-BR', { sensitivity: 'base' });
      }

      case 'nome':
      default:
        return compararPorNome(a, b);
    }
  };
}
