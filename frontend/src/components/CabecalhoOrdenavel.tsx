import type { Direcao } from '../hooks/useOrdenacao';

interface Props<C extends string> {
  label: string;
  campo: C;
  campoAtivo: C;
  direcao: Direcao;
  onOrdenar: (campo: C) => void;
}

export default function CabecalhoOrdenavel<C extends string>({
  label,
  campo,
  campoAtivo,
  direcao,
  onOrdenar,
}: Props<C>) {
  const ativo = campo === campoAtivo;
  const seta = ativo ? (direcao === 'asc' ? '▲' : '▼') : '↕';

  return (
    <th aria-sort={ativo ? (direcao === 'asc' ? 'ascending' : 'descending') : 'none'}>
      <button type="button" className="ordenar" onClick={() => onOrdenar(campo)}>
        {label} <span aria-hidden="true">{seta}</span>
      </button>
    </th>
  );
}
