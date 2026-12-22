import { useEffect, useRef, useState } from 'react';
import { apiErrorMessage, gerarPreLista } from '../api/client';

interface Props {
  jogoId: string | null;
  onFechar: () => void;
}

export default function ModalPreLista({ jogoId, onFechar }: Props) {
  const [texto, setTexto] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(false);
  const [copiado, setCopiado] = useState(false);
  const sequencia = useRef(0);
  const refFechar = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!jogoId) {
      return;
    }

    const atual = ++sequencia.current;
    setTexto('');
    setErro('');
    setCopiado(false);
    setCarregando(true);

    void (async () => {
      try {
        const lista = await gerarPreLista(jogoId);

        if (atual === sequencia.current) {
          setTexto(lista.texto);
        }
      } catch (error) {
        if (atual === sequencia.current) {
          setErro(apiErrorMessage(error));
        }
      } finally {
        if (atual === sequencia.current) {
          setCarregando(false);
        }
      }
    })();

    return () => {
      sequencia.current++;
    };
  }, [jogoId]);

  useEffect(() => {
    if (!jogoId) {
      return;
    }

    refFechar.current?.focus();
  }, [jogoId]);

  useEffect(() => {
    if (!jogoId) {
      return;
    }

    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onFechar();
      }
    }

    window.addEventListener('keydown', aoTeclar);

    return () => window.removeEventListener('keydown', aoTeclar);
  }, [jogoId, onFechar]);

  if (!jogoId) {
    return null;
  }

  async function copiar() {
    try {
      await navigator.clipboard.writeText(texto);
      setErro('');
      setCopiado(true);
    } catch {
      setErro('Não foi possível copiar automaticamente. Selecione o texto e copie manualmente.');
    }
  }

  return (
    <>
      <button
        type="button"
        className="modal-fundo"
        aria-label="Fechar pré-lista"
        onClick={onFechar}
      />

      <div className="modal" role="dialog" aria-modal="true" aria-label="Pré-lista">
        <div className="modal-topo">
          <h2>Pré-lista</h2>
          <button type="button" onClick={onFechar} ref={refFechar}>
            Fechar
          </button>
        </div>

        {carregando ? (
          <p className="carregando">Gerando…</p>
        ) : (
          <>
            {erro && <p className="erro">{erro}</p>}
            {texto && <pre className="lista">{texto}</pre>}
          </>
        )}

        {copiado && <p className="aviso">Pré-lista copiada.</p>}

        <div className="acoes">
          <button type="button" onClick={() => void copiar()} disabled={!texto}>
            Copiar
          </button>
          <button type="button" onClick={onFechar}>
            Fechar
          </button>
        </div>
      </div>
    </>
  );
}
