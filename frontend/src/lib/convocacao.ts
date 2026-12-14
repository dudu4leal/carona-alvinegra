import type { Convocado } from '../types';

/**
 * Quantos convocados do jogo cada grupo tem.
 * Usado nos avisos de convocação parcial (`N de M`) e no selo `Parcial (N/M)`.
 */
export function contarConvocadosPorGrupo(convocados: Convocado[]): Map<string, number> {
  const contagem = new Map<string, number>();

  for (const convocado of convocados) {
    if (!convocado.grupoId) {
      continue;
    }

    contagem.set(convocado.grupoId, (contagem.get(convocado.grupoId) ?? 0) + 1);
  }

  return contagem;
}
