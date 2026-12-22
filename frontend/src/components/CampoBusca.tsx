interface Props {
  valor: string;
  onChange: (valor: string) => void;
  placeholder?: string;
}

export default function CampoBusca({ valor, onChange, placeholder }: Props) {
  return (
    <div className="formulario campo-busca">
      <label>
        Pesquisar
        <input
          type="search"
          value={valor}
          placeholder={placeholder ?? 'Pesquisar por nome'}
          autoComplete="off"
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
