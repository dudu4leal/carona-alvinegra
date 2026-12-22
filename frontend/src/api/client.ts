import axios from 'axios';
import type {
  Alocacao,
  Checkin,
  Convocado,
  ConvocarParticipantesRequest,
  CopilotoResposta,
  CriarSpinRequest,
  CriarVanRequest,
  DefinirResponsavelVanRequest,
  DesmarcarPagamento,
  DesmarcarPagamentosResponse,
  ExplicacaoAlocacao,
  HistoricoChatItem,
  Jogo,
  ListaOficial,
  MarcarPagamentosResponse,
  MoverParticipantesRequest,
  PainelResposta,
  ParticipantesLoteRequest,
  PreLista,
  PremiacaoResposta,
  RemoverParticipantesResponse,
  Rota,
  RotaResumo,
  Sentido,
  SpinAlocado,
  VanAlocada,
} from '../types';

const TOKEN_KEY = 'carona.token';

export const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? 'http://localhost:5000',
});

export function getToken(): string | null {
  return localStorage.getItem(TOKEN_KEY);
}

export function setToken(token: string): void {
  localStorage.setItem(TOKEN_KEY, token);
}

export function clearToken(): void {
  localStorage.removeItem(TOKEN_KEY);
}

api.interceptors.request.use((config) => {
  const token = getToken();

  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }

  return config;
});

api.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    if (axios.isAxiosError(error)) {
      const isLoginRequest = error.config?.url?.includes('/api/auth/login') ?? false;

      if (error.response?.status === 401 && !isLoginRequest) {
        clearToken();

        if (window.location.pathname !== '/login') {
          window.location.assign('/login');
        }
      }
    }

    return Promise.reject(error);
  },
);

export function apiErrorMessage(error: unknown): string {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { message?: string } | undefined;

    if (data?.message) {
      return data.message;
    }

    if (error.response) {
      return `Erro ${error.response.status} ao chamar a API.`;
    }

    return 'Não foi possível conectar à API.';
  }

  return 'Erro inesperado.';
}

export function obterAlocacao(jogoId: string): Promise<Alocacao[]> {
  return api
    .get<Alocacao[]>(`/api/jogos/${jogoId}/alocacao`)
    .then((response) => response.data);
}

export function obterResumo(jogoId: string): Promise<RotaResumo[]> {
  return api
    .get<RotaResumo[]>(`/api/jogos/${jogoId}/alocacao/resumo`)
    .then((response) => response.data);
}

export function alocarJogo(jogoId: string): Promise<Alocacao[]> {
  return api
    .post<Alocacao[]>(`/api/jogos/${jogoId}/alocar`)
    .then((response) => response.data);
}

export function criarVan(jogoId: string, body: CriarVanRequest): Promise<VanAlocada> {
  return api
    .post<VanAlocada>(`/api/jogos/${jogoId}/alocacao/vans`, body)
    .then((response) => response.data);
}

export function removerVan(jogoId: string, vanId: string): Promise<void> {
  return api.delete(`/api/jogos/${jogoId}/alocacao/vans/${vanId}`).then(() => undefined);
}

export function definirResponsavelVan(
  jogoId: string,
  vanId: string,
  body: DefinirResponsavelVanRequest,
): Promise<VanAlocada> {
  return api
    .put<VanAlocada>(`/api/jogos/${jogoId}/alocacao/vans/${vanId}`, body)
    .then((response) => response.data);
}

export function criarSpin(jogoId: string, body: CriarSpinRequest): Promise<SpinAlocado> {
  return api
    .post<SpinAlocado>(`/api/jogos/${jogoId}/alocacao/spins`, body)
    .then((response) => response.data);
}

export function removerSpin(jogoId: string, spinId: string): Promise<void> {
  return api.delete(`/api/jogos/${jogoId}/alocacao/spins/${spinId}`).then(() => undefined);
}

export function moverParticipantes(
  jogoId: string,
  body: MoverParticipantesRequest,
): Promise<Alocacao[]> {
  return api
    .post<Alocacao[]>(`/api/jogos/${jogoId}/alocacao/mover`, body)
    .then((response) => response.data);
}

export function obterConvocados(jogoId: string): Promise<Convocado[]> {
  return api
    .get<Convocado[]>(`/api/jogos/${jogoId}/participantes`)
    .then((response) => response.data);
}

export function convocarParticipantes(
  jogoId: string,
  body: ConvocarParticipantesRequest,
): Promise<Convocado[]> {
  return api
    .post<Convocado[]>(`/api/jogos/${jogoId}/participantes`, body)
    .then((response) => response.data);
}

export function desconvocarParticipante(
  jogoId: string,
  participanteId: string,
): Promise<void> {
  return api
    .delete(`/api/jogos/${jogoId}/participantes/${participanteId}`)
    .then(() => undefined);
}

export function removerParticipantes(
  jogoId: string,
  body: ParticipantesLoteRequest,
): Promise<RemoverParticipantesResponse> {
  return api
    .post<RemoverParticipantesResponse>(`/api/jogos/${jogoId}/participantes/remover`, body)
    .then((response) => response.data);
}

export function explicarAlocacao(jogoId: string, rota?: Rota): Promise<ExplicacaoAlocacao> {
  return api
    .post<ExplicacaoAlocacao>(`/api/jogos/${jogoId}/alocacao/explicacao`, rota ? { rota } : {})
    .then((response) => response.data);
}

export function interpretarComando(
  jogoId: string,
  comando: string,
  historico: HistoricoChatItem[] = [],
): Promise<CopilotoResposta> {
  return api
    .post<CopilotoResposta>(`/api/jogos/${jogoId}/copiloto/interpretar`, { comando, historico })
    .then((response) => response.data);
}

export function marcarPago(jogoId: string, participanteId: string): Promise<void> {
  return api
    .post(`/api/jogos/${jogoId}/pagamentos/${participanteId}/marcar-pago`)
    .then(() => undefined);
}

export function desmarcarPago(jogoId: string, participanteId: string): Promise<DesmarcarPagamento> {
  return api
    .post<DesmarcarPagamento>(`/api/jogos/${jogoId}/pagamentos/${participanteId}/desmarcar-pago`)
    .then((response) => response.data);
}

export function marcarPagamentos(
  jogoId: string,
  body: ParticipantesLoteRequest,
): Promise<MarcarPagamentosResponse> {
  return api
    .post<MarcarPagamentosResponse>(`/api/jogos/${jogoId}/pagamentos/marcar-pago`, body)
    .then((response) => response.data);
}

export function desmarcarPagamentos(
  jogoId: string,
  body: ParticipantesLoteRequest,
): Promise<DesmarcarPagamentosResponse> {
  return api
    .post<DesmarcarPagamentosResponse>(`/api/jogos/${jogoId}/pagamentos/desmarcar-pago`, body)
    .then((response) => response.data);
}

export function gerarListaOficial(jogoId: string): Promise<ListaOficial> {
  return api.get<ListaOficial>(`/api/jogos/${jogoId}/lista`).then((response) => response.data);
}

export function gerarPreLista(jogoId: string): Promise<PreLista> {
  return api.get<PreLista>(`/api/jogos/${jogoId}/pre-lista`).then((response) => response.data);
}

export function obterCheckins(jogoId: string): Promise<Checkin[]> {
  return api
    .get<Checkin[]>(`/api/jogos/${jogoId}/checkins`)
    .then((response) => response.data);
}

export function embarcar(jogoId: string, participanteId: string, sentido: Sentido): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/embarcar/${sentido}`)
    .then((response) => response.data);
}

export function desembarcar(jogoId: string, participanteId: string, sentido: Sentido): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/desembarcar/${sentido}`)
    .then((response) => response.data);
}

export function obterPainel(): Promise<PainelResposta> {
  return api.get<PainelResposta>('/api/painel').then((response) => response.data);
}

function nomeDoArquivo(disposicao: string | undefined): string | null {
  if (!disposicao) {
    return null;
  }

  const encontrado = /filename=([^;]+)/i.exec(disposicao);
  return encontrado ? encontrado[1].trim().replace(/^"|"$/g, '') : null;
}

export function gerarPdfVans(jogoId: string): Promise<{ arquivo: Blob; nome: string }> {
  return api
    .get<Blob>(`/api/jogos/${jogoId}/vans/pdf`, { responseType: 'blob' })
    .then((response) => ({
      arquivo: response.data,
      nome:
        nomeDoArquivo(response.headers['content-disposition'] as string | undefined) ??
        'vans-do-jogo.pdf',
    }));
}

export function finalizarJogo(jogoId: string): Promise<Jogo> {
  return api.post<Jogo>(`/api/jogos/${jogoId}/finalizar`).then((response) => response.data);
}

export function obterPremiacao(ano?: number): Promise<PremiacaoResposta> {
  return api
    .get<PremiacaoResposta>('/api/premiacao', { params: ano ? { ano } : undefined })
    .then((response) => response.data);
}
