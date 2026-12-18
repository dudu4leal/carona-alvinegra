import type { ReactNode } from 'react';
import Icone from './Icone';
import type { NomeIcone } from './Icone';

interface Props {
  titulo: string;
  icone?: NomeIcone;
  acao?: ReactNode;
  children: ReactNode;
}

export default function PainelCartao({ titulo, icone, acao, children }: Props) {
  return (
    <section className="painel-cartao">
      <header className="painel-topo">
        <h2>
          {icone && <Icone nome={icone} tamanho={16} />}
          {titulo}
        </h2>
        {acao}
      </header>
      {children}
    </section>
  );
}
