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

export interface Jogo {
  id: string;
  competicaoCodigo: string;
  adversario: string;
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
  competicaoCodigo: string;
  adversario: string;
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
