import type { ReactNode } from 'react';

interface Props {
  titulo: string;
  subtitulo?: string;
  children?: ReactNode;
}

export default function CabecalhoPagina({ titulo, subtitulo, children }: Props) {
  return (
    <header className="pagina-topo">
      <div className="pagina-texto">
        <h1>{titulo}</h1>
        {subtitulo && <p className="subtitulo">{subtitulo}</p>}
      </div>

      {children && <div className="acoes">{children}</div>}
    </header>
  );
}
