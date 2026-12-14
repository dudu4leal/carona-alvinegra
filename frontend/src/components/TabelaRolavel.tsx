import type { ReactNode } from 'react';

/**
 * Tabela com rolagem horizontal no celular.
 * A rolagem fica no contêiner (e não na `table`) para o cabeçalho e o corpo
 * continuarem no mesmo contexto de tabela — com `table { display: block }` as
 * colunas do `thead` e do `tbody` deixam de se alinhar.
 */
export default function TabelaRolavel({ children }: { children: ReactNode }) {
  return (
    <div className="tabela-rolavel">
      <table>{children}</table>
    </div>
  );
}
