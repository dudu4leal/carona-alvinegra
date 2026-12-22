interface Props {
  valor: string;
  onChange: (valor: string) => void;
  placeholder?: string;
  autoFocus?: boolean;
}

export default function CampoBusca({ valor, onChange, placeholder, autoFocus }: Props) {
  return (
    <div className="formulario campo-busca">
      <label>
        Pesquisar
        <input
          type="search"
          value={valor}
          placeholder={placeholder ?? 'Pesquisar por nome'}
          autoComplete="off"
          autoFocus={autoFocus}
          onChange={(event) => onChange(event.target.value)}
        />
      </label>

      {valor !== '' && (
        <button type="button" onClick={() => onChange('')}>
          Limpar
        </button>
      )}
    </div>
  );
}
