import { useEffect, useRef } from 'react';

export interface ParticipanteParaCancelar {
  id: string;
  nome: string;
  pago: boolean;
}

interface Props {
  jogoId: string | null;
  participante: ParticipanteParaCancelar | null;
  onFechar: () => void;
  onConfirmar: (credito: boolean) => void;
}

export default function ModalCancelarParticipacao({ jogoId, participante, onFechar, onConfirmar }: Props) {
  const refVoltar = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (participante) refVoltar.current?.focus();
  }, [participante]);

  useEffect(() => {
    if (!participante) return;
    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') onFechar();
    }
    window.addEventListener('keydown', aoTeclar);
    return () => window.removeEventListener('keydown', aoTeclar);
  }, [participante, onFechar]);

  if (!jogoId || !participante) return null;

  return (
    <>
      <button type="button" className="modal-fundo" aria-label="Fechar cancelamento" onClick={onFechar} />

      <div className="modal" role="dialog" aria-modal="true" aria-label="Cancelar participação">
        <div className="modal-topo">
          <h2>Cancelar participação</h2>
          <button type="button" onClick={onFechar}>Fechar</button>
        </div>

        <p className="subtitulo">{participante.nome}</p>

        <p>
          {participante.pago
            ? 'O pagamento já foi marcado. O que fazer com o dinheiro?'
            : 'O participante sai da convocação e da alocação deste jogo.'}
        </p>

        <div className="acoes">
          {participante.pago && (
            <button type="button" onClick={() => onConfirmar(true)}>
              Gerar crédito (1 viagem)
            </button>
          )}
          <button
            type="button"
            className={participante.pago ? 'perigo' : undefined}
            onClick={() => onConfirmar(false)}
          >
            {participante.pago ? 'Dinheiro devolvido' : 'Cancelar participação'}
          </button>
          <button type="button" ref={refVoltar} onClick={onFechar}>Voltar</button>
        </div>
      </div>
    </>
  );
}
