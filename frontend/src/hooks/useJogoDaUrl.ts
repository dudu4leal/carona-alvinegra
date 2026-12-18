import { useEffect, useRef } from 'react';
import { useSearchParams } from 'react-router-dom';

/**
 * Aplica `?jogo=<id>` uma única vez, quando a lista de jogos chega.
 * Id inexistente (ou jogo excluído) é ignorado silenciosamente.
 */
export function useJogoDaUrl(
  jogos: { id: string }[],
  jogoId: string,
  selecionar: (id: string) => void,
): void {
  const [params] = useSearchParams();
  const aplicado = useRef(false);

  useEffect(() => {
    if (aplicado.current || jogos.length === 0) return;
    aplicado.current = true;
    const alvo = params.get('jogo');
    if (alvo && alvo !== jogoId && jogos.some((jogo) => jogo.id === alvo)) {
      selecionar(alvo);
    }
  }, [jogos, jogoId, params, selecionar]);
}
