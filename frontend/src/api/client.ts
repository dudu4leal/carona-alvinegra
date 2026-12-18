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
  ExplicacaoAlocacao,
  HistoricoChatItem,
  ListaOficial,
  MoverParticipantesRequest,
  PainelResposta,
  Rota,
  RotaResumo,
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

export function gerarListaOficial(jogoId: string): Promise<ListaOficial> {
  return api.get<ListaOficial>(`/api/jogos/${jogoId}/lista`).then((response) => response.data);
}

export function obterCheckins(jogoId: string): Promise<Checkin[]> {
  return api
    .get<Checkin[]>(`/api/jogos/${jogoId}/checkins`)
    .then((response) => response.data);
}

export function embarcar(jogoId: string, participanteId: string): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/embarcar`)
    .then((response) => response.data);
}

export function desembarcar(jogoId: string, participanteId: string): Promise<Checkin> {
  return api
    .post<Checkin>(`/api/jogos/${jogoId}/checkins/${participanteId}/desembarcar`)
    .then((response) => response.data);
}

export function obterPainel(): Promise<PainelResposta> {
  return api.get<PainelResposta>('/api/painel').then((response) => response.data);
}
