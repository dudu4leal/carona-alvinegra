import axios from 'axios';
import { apiErrorMessage, desembarcar, embarcar } from '../api/client';
import type { Checkin, Sentido } from '../types';

export interface ItemFilaCheckin {
  id: string;
  jogoId: string;
  participanteId: string;
  sentido: Sentido;
  acao: 'embarcar' | 'desembarcar';
  criadoEm: string;
}

export interface ResultadoFlush {
  confirmados: Checkin[];
  erros: string[];
}

export const CHAVE_FILA_CHECKINS = 'carona.checkins.fila';

let sincronizando = false;

export function novoId(): string {
  return typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}

function gravarFila(fila: ItemFilaCheckin[]): void {
  try {
    localStorage.setItem(CHAVE_FILA_CHECKINS, JSON.stringify(fila));
  } catch {
    // localStorage indisponível (modo privado/cota): a fila fica vazia em memória.
  }
}

export function lerFila(): ItemFilaCheckin[] {
  try {
    const bruto = localStorage.getItem(CHAVE_FILA_CHECKINS);

    if (bruto === null) {
      gravarFila([]);
      return [];
    }

    const dados: unknown = JSON.parse(bruto);

    if (!Array.isArray(dados)) {
      throw new Error('Fila inválida.');
    }

    return dados as ItemFilaCheckin[];
  } catch {
    gravarFila([]);
    return [];
  }
}

export function enfileirar(item: ItemFilaCheckin): void {
  const fila = lerFila();
  fila.push(item);
  gravarFila(fila);
}

export function removerPrimeiro(): void {
  gravarFila(lerFila().slice(1));
}

export function removerItem(id: string): void {
  gravarFila(lerFila().filter((item) => item.id !== id));
}

export async function sincronizarFila(): Promise<ResultadoFlush> {
  const confirmados: Checkin[] = [];
  const erros: string[] = [];

  if (sincronizando) {
    return { confirmados, erros };
  }

  sincronizando = true;

  try {
    while (lerFila().length > 0) {
      const item = lerFila()[0];

      try {
        const sentido = item.sentido ?? 'ida';
        const resposta =
          item.acao === 'embarcar'
            ? await embarcar(item.jogoId, item.participanteId, sentido)
            : await desembarcar(item.jogoId, item.participanteId, sentido);

        removerItem(item.id);
        confirmados.push(resposta);
      } catch (error) {
        const status = axios.isAxiosError(error) ? error.response?.status : undefined;

        if (status === 400) {
          removerItem(item.id);
          erros.push(apiErrorMessage(error));
          continue;
        }

        break;
      }
    }
  } finally {
    sincronizando = false;
  }

  return { confirmados, erros };
}
