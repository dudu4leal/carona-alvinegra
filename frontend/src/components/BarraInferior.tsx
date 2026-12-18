import type { RefObject } from 'react';
import { NavLink, useLocation } from 'react-router-dom';
import { ABAS_MOBILE, DESTINOS_MAIS } from '../lib/navegacao';
import Icone from './Icone';

interface Props {
  aberta: boolean;
  onAbrirMais: () => void;
  refMais: RefObject<HTMLButtonElement>;
}

export default function BarraInferior({ aberta, onAbrirMais, refMais }: Props) {
  const location = useLocation();
  const rotaSecundaria = DESTINOS_MAIS.some((destino) => destino.para === location.pathname);

  return (
    <nav className="barra-inferior" aria-label="Navegação principal">
      {ABAS_MOBILE.map((item) => (
        <NavLink
          key={item.para}
          to={item.para}
          className={({ isActive }) => (isActive ? 'aba ativa' : 'aba')}
        >
          <Icone nome={item.icone} tamanho={20} />
          {item.label}
        </NavLink>
      ))}

      <button
        type="button"
        className={rotaSecundaria ? 'aba ativa' : 'aba'}
        onClick={onAbrirMais}
        aria-haspopup="dialog"
        aria-expanded={aberta}
        ref={refMais}
      >
        <Icone nome="mais" tamanho={20} />
        Mais
      </button>
    </nav>
  );
}
