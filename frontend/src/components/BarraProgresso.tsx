interface Props {
  valor: number;
  maximo: number;
  marca?: number;
  rotulo: string;
}

export default function BarraProgresso({ valor, maximo, marca, rotulo }: Props) {
  const pct = (n: number) => `${maximo > 0 ? Math.min(100, Math.max(0, (n / maximo) * 100)) : 0}%`;

  return (
    <div
      className="barra"
      role="progressbar"
      aria-label={rotulo}
      aria-valuenow={valor}
      aria-valuemin={0}
      aria-valuemax={maximo}
    >
      <span className="barra-preenchida" style={{ width: pct(valor) }} />
      {marca !== undefined && marca < maximo && (
        <span className="barra-marca" style={{ left: pct(marca) }} aria-hidden="true" />
      )}
    </div>
  );
}
