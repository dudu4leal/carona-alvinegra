import { useEffect, useRef } from 'react';
import { NavLink } from 'react-router-dom';
import { DESTINOS_MAIS } from '../lib/navegacao';
import Icone from './Icone';

interface Props {
  aberta: boolean;
  onFechar: () => void;
}

export default function FolhaMais({ aberta, onFechar }: Props) {
  const refFechar = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!aberta) {
      return;
    }

    refFechar.current?.focus();
  }, [aberta]);

  useEffect(() => {
    if (!aberta) {
      return;
    }

    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        onFechar();
      }
    }

    window.addEventListener('keydown', aoTeclar);

    return () => window.removeEventListener('keydown', aoTeclar);
  }, [aberta, onFechar]);

  if (!aberta) {
    return null;
  }

  return (
    <>
      <button type="button" className="folha-fundo" aria-label="Fechar menu" onClick={onFechar} />

      <div className="folha-mais" role="dialog" aria-modal="true" aria-label="Mais opções">
        <div className="folha-mais-topo">
          <h2>Mais</h2>
          <button type="button" onClick={onFechar} ref={refFechar}>
            <Icone nome="fechar" tamanho={15} />
            Fechar
          </button>
        </div>

        {DESTINOS_MAIS.map((item) => (
          <NavLink key={item.para} to={item.para} onClick={onFechar}>
            <Icone nome={item.icone} tamanho={18} />
            {item.label}
          </NavLink>
        ))}
      </div>
    </>
  );
}
