export type Rota = 'Quitandinha' | 'Bingen';

export interface Participante {
  id: string;
  nome: string;
  whatsApp: string;
  rota: Rota;
  grupoId: string | null;
}

export interface Grupo {
  id: string;
  nome: string;
  rota: Rota;
  participantes: Participante[];
}

export interface Adversario {
  id: string;
  nome: string;
  logo: string | null;
}

export interface Competicao {
  id: string;
  nome: string;
  codigo: string;
}

export interface AdversarioRequest {
  nome: string;
}

export interface CompeticaoRequest {
  nome: string;
  codigo: string;
}

export interface Jogo {
  id: string;
  competicaoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioId: string;
  adversarioNome: string;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
}

export interface Pagamento {
  id: string;
  participanteId: string;
  jogoId: string;
  pago: boolean;
}

export interface DesmarcarPagamento {
  reembolsoDevido: boolean;
}

export interface VanAlocada {
  id: string;
  motorista: string;
  responsavelId: string;
  participanteIds: string[];
  ocupacao: number;
}

export interface SpinAlocado {
  id: string;
  participanteIds: string[];
  ocupacao: number;
}

export interface Alocacao {
  id: string;
  jogoId: string;
  rota: Rota;
  vans: VanAlocada[];
  spin?: SpinAlocado | null;
  participantesEscalados: string[];
  participantesPendentes: string[];
}

export interface RotaResumo {
  rota: Rota;
  confirmados: number;
  pendentes: number;
  capacidadeVan: number;
  ocupacaoMinimaVan: number;
  capacidadeSpin: number;
  vanPossivel: boolean;
  faltamParaVan: number;
  mensagem: string;
}

export interface ListaOficial {
  texto: string;
}

export interface ExplicacaoAlocacao {
  texto: string;
}

export type CopilotoTipoAcao =
  | 'alocar'
  | 'criarVan'
  | 'criarSpin'
  | 'mover'
  | 'removerVan'
  | 'removerSpin'
  | 'definirResponsavel'
  | 'convocar'
  | 'desconvocar'
  | 'marcarPagamento'
  | 'desmarcarPagamento';

export interface CopilotoAcao {
  tipo: CopilotoTipoAcao;
  rota?: Rota | null;
  ref?: string | null;
  participanteIds?: string[] | null;
  destino?: DestinoAlocacao | null;
  destinoId?: string | null;
  destinoRef?: string | null;
  motorista?: string | null;
}

export interface CopilotoResposta {
  tipo: 'proposta' | 'resposta';
  resumo: string;
  texto: string;
  acoes: CopilotoAcao[];
}

export interface HistoricoChatItem {
  autor: 'usuario' | 'biriba';
  texto: string;
}

export interface LoginResponse {
  token: string;
}

export interface GrupoRequest {
  nome: string;
  rota: Rota;
}

export interface ParticipanteRequest {
  nome: string;
  whatsApp: string;
  rota: Rota;
  grupoId: string | null;
}

export interface JogoRequest {
  competicaoId: string;
  adversarioId: string;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
}

export interface DefinirResponsavelVanRequest {
  motorista: string;
  responsavelId: string;
}

export type DestinoAlocacao = 'Van' | 'Spin' | 'Fora';

export interface MoverParticipantesRequest {
  participanteIds: string[];
  destino: DestinoAlocacao;
  destinoId: string | null;
}

export interface CriarVanRequest {
  rota: Rota;
}

export interface CriarSpinRequest {
  rota: Rota;
}

export interface Convocado {
  participanteId: string;
  nome: string;
  rota: Rota;
  grupoId: string | null;
  pago: boolean;
}

export interface ConvocarParticipantesRequest {
  participanteIds: string[];
}

export interface Checkin {
  participanteId: string;
  jogoId: string;
  embarcou: boolean;
  horarioCheckin: string | null;
}

export interface JogoPainel {
  id: string;
  competicaoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioId: string;
  adversarioNome: string;
  adversarioLogo: string | null;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
}

export interface PainelResposta {
  agoraUtc: string;
  hojeBrasilia: string;
  proximoJogo: JogoPainel | null;
  ehDiaDoJogo: boolean;
  diasAteProximoJogo: number | null;
  jogosFuturos: number;
  proximosJogos: JogoPainel[];
  rotas: RotaResumo[];
  convocacao: { total: number; pagos: number; naoPagos: number };
  checkin: { embarcados: number; total: number };
  cadastros: { participantes: number; grupos: number; adversarios: number; competicoes: number };
}
