export type Rota = 'Quitandinha' | 'Bingen';

export type Sentido = 'ida' | 'volta';

export type Perfil = 'Admin' | 'Responsavel';

export interface Participante {
  id: string;
  nome: string;
  whatsApp: string;
  cpf: string | null;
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

export interface Estadio {
  id: string;
  nome: string;
  cidade: string;
}

export interface EstadioRequest {
  nome: string;
  cidade: string;
}

export interface Jogo {
  id: string;
  competicaoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioId: string;
  adversarioNome: string;
  estadioId: string | null;
  estadioNome: string | null;
  estadioCidade: string | null;
  data: string;
  horarioSaida: string;
  pontoEmbarque: string;
  finalizado: boolean;
  finalizadoEm: string | null;
}

export interface PremiacaoItem {
  participanteId: string;
  nome: string;
  partidas: number;
}

export interface PremiacaoResposta {
  ano: number;
  itens: PremiacaoItem[];
  anos: number[];
}

export interface Pagamento {
  id: string;
  participanteId: string;
  jogoId: string;
  pago: boolean;
  pagoComCredito: boolean;
}

export interface CreditoItem {
  id: string;
  jogoOrigem: string | null;
  jogoUso: string | null;
  criadoEm: string;
  disponivel: boolean;
}

export interface CreditoDoParticipante {
  participanteId: string;
  nome: string;
  saldo: number;
  creditos: CreditoItem[];
}

export interface CancelarParticipacaoRequest {
  credito: boolean;
}

export interface CancelamentoResponse {
  creditoGerado: boolean;
  creditosDisponiveis: number;
}

export interface UsarCreditoResponse {
  pagamentoId: string;
  creditosDisponiveis: number;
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

export interface PreLista {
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
  | 'desmarcarPagamento'
  | 'usarCredito';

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
  perfil: Perfil;
  usuarioId: string;
}

export interface Usuario {
  id: string;
  email: string;
  perfil: Perfil;
  participanteId: string | null;
  participanteNome: string | null;
}

export interface CriarUsuarioRequest {
  email: string;
  senha: string;
  perfil: Perfil;
  participanteId: string | null;
}

export interface ResponsavelPessoa {
  participanteId: string;
  nome: string;
}

export interface ResponsavelJogo {
  jogoId: string;
  vanId: string;
  rota: Rota;
  responsavelParticipanteId: string;
  finalizado: boolean;
  pessoas: ResponsavelPessoa[];
}

export interface GrupoRequest {
  nome: string;
  rota: Rota;
}

export interface ParticipanteRequest {
  nome: string;
  whatsApp: string;
  cpf: string;
  rota: Rota;
  grupoId: string | null;
}

export interface JogoRequest {
  competicaoId: string;
  adversarioId: string;
  estadioId: string;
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
  creditosDisponiveis: number;
  pagoComCredito: boolean;
}

export interface ConvocarParticipantesRequest {
  participanteIds: string[];
}

export interface ParticipantesLoteRequest {
  participanteIds: string[];
}

export interface RemoverParticipantesResponse {
  removidos: number;
  mantidosPorPago: number;
}

export interface MarcarPagamentosResponse {
  marcados: number;
}

export interface DesmarcarPagamentosResponse {
  desmarcados: number;
  reembolsoDevido: boolean;
}

export interface Checkin {
  participanteId: string;
  jogoId: string;
  embarcouIda: boolean;
  horarioIda: string | null;
  embarcouVolta: boolean;
  horarioVolta: string | null;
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
  estadioId: string | null;
  estadioNome: string | null;
  estadioCidade: string | null;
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
  cadastros: { participantes: number; grupos: number; adversarios: number; competicoes: number; estadios: number };
}

export type TipoVeiculo = 'Van' | 'Spin';

export interface CustoJogo {
  id: string;
  nome: string;
  valor: number;
}

export interface CustoJogoRequest {
  nome: string;
  valor: number;
}

export interface FinancasVeiculo {
  id: string;
  tipo: TipoVeiculo;
  rota: Rota;
  numero: number | null;
  responsavel: string | null;
  ocupacao: number;
  pagantes: number;
  pagantesComCredito: number;
  receita: number;
  custo: number;
  lucro: number;
}

export interface FinancasJogo {
  jogoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioNome: string;
  data: string;
  finalizado: boolean;
  valorParticipante: number;
  valorVan: number;
  valorSpin: number;
  participantesPagos: number;
  responsaveisIsentos: number;
  pagantesComReceita: number;
  pagantesComCredito: number;
  creditosGerados: number;
  creditosUsados: number;
  receita: number;
  custoFixo: number;
  custosVariaveis: number;
  lucro: number;
  margemPercentual: number | null;
  receitaNaoAlocada: number;
  vans: number;
  spins: number;
  veiculos: FinancasVeiculo[];
  custos: CustoJogo[];
}

export interface FinancasJogoResumo {
  jogoId: string;
  competicaoNome: string;
  competicaoCodigo: string;
  adversarioNome: string;
  data: string;
  finalizado: boolean;
  vans: number;
  spins: number;
  receita: number;
  custoFixo: number;
  custosVariaveis: number;
  lucro: number;
}

export interface FinancasTotais {
  jogos: number;
  jogosFinalizados: number;
  vans: number;
  spins: number;
  receita: number;
  custoFixo: number;
  custosVariaveis: number;
  lucro: number;
  margemPercentual: number | null;
  lucroVeiculos: number;
  lucroMedioPorVeiculo: number | null;
  pagantesComCredito: number;
  creditosGerados: number;
  creditosUsados: number;
  creditosEmAberto: number;
}

export interface FinancasGeral {
  ano: number | null;
  anos: number[];
  totais: FinancasTotais;
  jogos: FinancasJogoResumo[];
}

export interface ParametroFinanceiro {
  valorParticipante: number;
  valorVan: number;
  valorSpin: number;
}
