import type { NomeIcone } from '../components/Icone';

export interface ItemNav {
  para: string;
  label: string;
  icone: NomeIcone;
}

export const NAVEGACAO_PRINCIPAL: ItemNav[] = [
  { para: '/inicio', label: 'Início', icone: 'inicio' },
  { para: '/jogos', label: 'Jogos', icone: 'jogos' },
  { para: '/alocacao', label: 'Alocação', icone: 'alocacao' },
  { para: '/pagamentos', label: 'Pagamentos', icone: 'pagamentos' },
  { para: '/financas', label: 'Finanças', icone: 'financas' },
  { para: '/lista', label: 'Lista oficial', icone: 'lista' },
  { para: '/dia-do-jogo', label: 'Dia do jogo', icone: 'embarque' },
  { para: '/premiacao', label: 'Premiação', icone: 'premiacao' },
];

export const CADASTROS: ItemNav[] = [
  { para: '/grupos', label: 'Grupos', icone: 'grupos' },
  { para: '/participantes', label: 'Participantes', icone: 'participantes' },
  { para: '/adversarios', label: 'Adversários', icone: 'adversarios' },
  { para: '/competicoes', label: 'Competições', icone: 'competicoes' },
  { para: '/estadios', label: 'Estádios', icone: 'estadios' },
  { para: '/usuarios', label: 'Acessos', icone: 'acessos' },
];

export const ABAS_MOBILE: ItemNav[] = NAVEGACAO_PRINCIPAL.filter(
  (item) =>
    item.para !== '/lista' &&
    item.para !== '/dia-do-jogo' &&
    item.para !== '/premiacao' &&
    item.para !== '/financas',
);

const ORDEM_MAIS = [
  '/grupos',
  '/participantes',
  '/financas',
  '/lista',
  '/dia-do-jogo',
  '/adversarios',
  '/competicoes',
  '/estadios',
  '/usuarios',
  '/premiacao',
];

export const DESTINOS_MAIS: ItemNav[] = ORDEM_MAIS.map(
  (para) => [...NAVEGACAO_PRINCIPAL, ...CADASTROS].find((item) => item.para === para) as ItemNav,
);
