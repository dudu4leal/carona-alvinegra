import type { Direcao } from '../hooks/useOrdenacao';

interface Props<C extends string> {
  campos: { valor: C; label: string }[];
  campoAtivo: C;
  direcao: Direcao;
  onOrdenar: (campo: C) => void;
}

/**
 * Ordenação no celular (≤ 640px), onde o `thead` da tabela fica visualmente oculto.
 * Usa o mesmo estado do `useOrdenacao` do `CabecalhoOrdenavel` — não há segunda ordenação.
 */
export default function SeletorOrdenacao<C extends string>({
  campos,
  campoAtivo,
  direcao,
  onOrdenar,
}: Props<C>) {
  return (
    <div className="ordenar-mobile">
      <label>
        Ordenar por
        <select value={campoAtivo} onChange={(event) => onOrdenar(event.target.value as C)}>
          {campos.map((campo) => (
            <option key={campo.valor} value={campo.valor}>
              {campo.label}
            </option>
          ))}
        </select>
      </label>

      <button
        type="button"
        onClick={() => onOrdenar(campoAtivo)}
        aria-label={direcao === 'asc' ? 'Ordem crescente' : 'Ordem decrescente'}
      >
        {direcao === 'asc' ? '▲' : '▼'}
      </button>
    </div>
  );
}
