import type { SVGProps } from 'react';

export type NomeIcone =
  | 'grupos'
  | 'participantes'
  | 'jogos'
  | 'pagamentos'
  | 'alocacao'
  | 'lista'
  | 'sair'
  | 'estrela'
  | 'voltar'
  | 'editar'
  | 'excluir'
  | 'vans'
  | 'embarque'
  | 'adversarios'
  | 'competicoes'
  | 'estadios'
  | 'inicio'
  | 'mais'
  | 'fechar'
  | 'atualizar'
  | 'premiacao'
  | 'acessos'
  | 'financas';

const CAMINHOS: Record<NomeIcone, string> = {
  grupos:
    'M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM23 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75',
  participantes:
    'M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z',
  jogos:
    'M8 2v4M16 2v4M3 10h18M5 4h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Z',
  pagamentos:
    'M2 7h20v12a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7ZM2 7l3-3h14l3 3M2 12h20',
  alocacao:
    'M3 17h18M4 17V9a2 2 0 0 1 2-2h9l4 4v6M7 7V5a2 2 0 0 1 2-2h3a2 2 0 0 1 2 2v2M7 17v2M17 17v2M7 12h4',
  lista:
    'M9 5h11M9 12h11M9 19h11M4 5h.01M4 12h.01M4 19h.01',
  sair: 'M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9',
  estrela:
    'M12 2.5l2.9 5.9 6.5.9-4.7 4.6 1.1 6.5L12 17.3l-5.8 3.1 1.1-6.5L2.6 9.3l6.5-.9L12 2.5Z',
  voltar: 'M19 12H5M12 19l-7-7 7-7',
  editar: 'M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4L16.5 3.5Z',
  excluir: 'M3 6h18M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6M10 11v6M14 11v6',
  vans: 'M3 17h18M4 17V9a2 2 0 0 1 2-2h9l4 4v6M7 17v2M17 17v2M7 12h4M15 10v4',
  embarque: 'M9 11l3 3L22 4M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11',
  adversarios: 'M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10Z',
  competicoes:
    'M8 21h8M12 17v4M7 4h10v5a5 5 0 0 1-10 0V4ZM7 6H4v1a3 3 0 0 0 3 3M17 6h3v1a3 3 0 0 1-3 3',
  estadios: 'M4 21V7a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v14M2 21h20M9 5v14M15 5v14M4 13h16',
  inicio:
    'M3 10.5 12 3l9 7.5M5 9.5V20a1 1 0 0 0 1 1h4v-6h4v6h4a1 1 0 0 0 1-1V9.5',
  mais: 'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z',
  fechar: 'M18 6 6 18M6 6l12 12',
  atualizar: 'M21 12a9 9 0 1 1-3-6.7M21 4v5h-5',
  premiacao: 'M12 13a4 4 0 1 0 0-8 4 4 0 0 0 0 8ZM9 12.5 7 21l5-2.5L17 21l-2-8.5',
  acessos: 'M21 2l-2 2m-7.61 7.61a5.5 5.5 0 1 1-7.778 7.778 5.5 5.5 0 0 1 7.777-7.777zm0 0L15.5 7.5m0 0l3 3L22 7l-3-3m-3.5 3.5L19 4',
  financas: 'M2 7h20v10H2zM12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6ZM5 12h.01M19 12h.01',
};

interface Props extends Omit<SVGProps<SVGSVGElement>, 'name'> {
  nome: NomeIcone;
  tamanho?: number;
}

export default function Icone({ nome, tamanho = 18, ...rest }: Props) {
  return (
    <svg
      width={tamanho}
      height={tamanho}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.8}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      {...rest}
    >
      <path d={CAMINHOS[nome]} />
    </svg>
  );
}
