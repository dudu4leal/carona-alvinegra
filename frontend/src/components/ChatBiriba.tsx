import { useEffect, useMemo, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import {
  alocarJogo,
  apiErrorMessage,
  convocarParticipantes,
  criarSpin,
  criarVan,
  definirResponsavelVan,
  desconvocarParticipante,
  desmarcarPago,
  explicarAlocacao,
  gerarListaOficial,
  interpretarComando,
  marcarPago,
  moverParticipantes,
  removerSpin,
  removerVan,
  usarCredito,
} from '../api/client';
import type { Alocacao, CopilotoAcao, HistoricoChatItem, Participante, Rota } from '../types';

type StatusProposta = 'pendente' | 'aplicada' | 'descartada' | 'falhou';

interface MensagemUsuario {
  id: number;
  autor: 'usuario';
  texto: string;
}

interface MensagemBiribaTexto {
  id: number;
  autor: 'biriba';
  tipo: 'texto';
  texto: string;
}

interface MensagemBiribaProposta {
  id: number;
  autor: 'biriba';
  tipo: 'proposta';
  resumo: string;
  acoes: CopilotoAcao[];
  descricoes: string[];
  status: StatusProposta;
}

type Mensagem = MensagemUsuario | MensagemBiribaTexto | MensagemBiribaProposta;

type NovaMensagem =
  | Omit<MensagemUsuario, 'id'>
  | Omit<MensagemBiribaTexto, 'id'>
  | Omit<MensagemBiribaProposta, 'id'>;

interface Props {
  jogoId: string;
  alocacoes: Alocacao[];
  participantes: Participante[];
  onRecarregar: () => Promise<void>;
}

const STATUS_LABEL: Record<Exclude<StatusProposta, 'pendente'>, string> = {
  aplicada: 'Proposta aplicada.',
  descartada: 'Proposta descartada.',
  falhou: 'Proposta não aplicada.',
};

const MAX_ITENS_HISTORICO = 6;

export default function ChatBiriba({ jogoId, alocacoes, participantes, onRecarregar }: Props) {
  const [aberto, setAberto] = useState(false);
  const [texto, setTexto] = useState('');
  const [mensagens, setMensagens] = useState<Mensagem[]>([]);
  const [pensando, setPensando] = useState(false);
  const [aplicando, setAplicando] = useState(false);
  const jogoAtualRef = useRef(jogoId);
  const proximoId = useRef(1);
  const mensagensRef = useRef<HTMLDivElement>(null);
  const refFechar = useRef<HTMLButtonElement>(null);
  const abertoAnterior = useRef(false);

  useEffect(() => {
    if (aberto && window.matchMedia('(max-width: 640px)').matches) {
      refFechar.current?.focus();
    }

    if (!aberto && abertoAnterior.current) {
      document.querySelector<HTMLButtonElement>('.biriba-fab')?.focus();
    }

    abertoAnterior.current = aberto;
  }, [aberto]);

  useEffect(() => {
    if (!aberto) {
      return;
    }

    function aoTeclar(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setAberto(false);
      }
    }

    window.addEventListener('keydown', aoTeclar);

    return () => window.removeEventListener('keydown', aoTeclar);
  }, [aberto]);

  useEffect(() => {
    jogoAtualRef.current = jogoId;
    setMensagens([]);
    setTexto('');
  }, [jogoId]);

  useEffect(() => {
    const elemento = mensagensRef.current;

    if (aberto && elemento) {
      elemento.scrollTop = elemento.scrollHeight;
    }
  }, [aberto, mensagens, pensando]);

  const participantePorId = useMemo(
    () => new Map(participantes.map((participante) => [participante.id, participante])),
    [participantes],
  );

  const ocupado = pensando || aplicando;

  function adicionarMensagem(mensagem: NovaMensagem) {
    const id = proximoId.current;
    proximoId.current += 1;
    setMensagens((atuais) => [...atuais, { ...mensagem, id } as Mensagem]);
  }

  function marcarStatus(id: number, status: StatusProposta) {
    setMensagens((atuais) =>
      atuais.map((mensagem) =>
        mensagem.id === id && mensagem.autor === 'biriba' && mensagem.tipo === 'proposta'
          ? { ...mensagem, status }
          : mensagem,
      ),
    );
  }

  function rotuloDoVeiculo(veiculoId: string | null | undefined): string {
    if (!veiculoId) {
      return 'veículo';
    }

    for (const alocacao of alocacoes) {
      const indiceVan = alocacao.vans.findIndex((van) => van.id === veiculoId);

      if (indiceVan >= 0) {
        return `Van ${indiceVan + 1} (${alocacao.rota})`;
      }

      if (alocacao.spin?.id === veiculoId) {
        return `Spin (${alocacao.rota})`;
      }
    }

    return 'veículo';
  }

  function descricaoDaAcao(acao: CopilotoAcao): string {
    if (acao.tipo === 'alocar') {
      return 'Alocar: recalcula a alocação e descarta os ajustes manuais.';
    }

    if (acao.tipo === 'criarVan') {
      return `Criar Van na rota ${acao.rota}.`;
    }

    if (acao.tipo === 'criarSpin') {
      return `Criar Spin na rota ${acao.rota}.`;
    }

    if (acao.tipo === 'removerVan' || acao.tipo === 'removerSpin') {
      return `Remover ${rotuloDoVeiculo(acao.destinoId)}.`;
    }

    const nomes = (acao.participanteIds ?? [])
      .map((id) => participantePorId.get(id)?.nome ?? '(participante removido)')
      .join(', ');

    if (acao.tipo === 'definirResponsavel') {
      const nome = nomes || '(participante removido)';
      const motorista = acao.motorista ? ` (motorista: ${acao.motorista})` : '';

      return `Definir ${nome} como responsável da ${rotuloDoVeiculo(acao.destinoId)}${motorista}.`;
    }

    if (acao.tipo === 'convocar') {
      return `Convocar ${nomes}.`;
    }

    if (acao.tipo === 'desconvocar') {
      return `Desconvocar ${nomes}.`;
    }

    if (acao.tipo === 'marcarPagamento') {
      return `Marcar pagamento de ${nomes}.`;
    }

    if (acao.tipo === 'desmarcarPagamento') {
      return `Desmarcar pagamento de ${nomes}.`;
    }

    if (acao.tipo === 'usarCredito') {
      return `Usar crédito de ${nomes}.`;
    }

    let destino = 'veículo';

    if (acao.destino === 'Fora') {
      destino = 'Não alocados';
    } else if (acao.destinoId) {
      destino = rotuloDoVeiculo(acao.destinoId);
    } else if (acao.destinoRef) {
      destino = `veículo criado nesta proposta (${acao.destinoRef})`;
    }

    return `Mover ${nomes} para ${destino}.`;
  }

  function montarHistorico(): HistoricoChatItem[] {
    return mensagens.slice(-MAX_ITENS_HISTORICO).map((mensagem) => {
      if (mensagem.autor === 'usuario') {
        return { autor: 'usuario' as const, texto: mensagem.texto };
      }

      if (mensagem.tipo === 'texto') {
        return { autor: 'biriba' as const, texto: mensagem.texto };
      }

      const acoes = mensagem.descricoes.join('\n');
      const texto = mensagem.resumo ? `${mensagem.resumo}\n${acoes}` : acoes;

      return { autor: 'biriba' as const, texto };
    });
  }

  async function situacao(rota?: Rota) {
    if (!jogoId || ocupado) {
      return;
    }

    const alvo = jogoId;

    if (rota) {
      adicionarMensagem({ autor: 'usuario', texto: `Situação — ${rota}` });
    }

    setPensando(true);

    try {
      const resposta = await explicarAlocacao(alvo, rota);

      if (jogoAtualRef.current !== alvo) {
        return;
      }

      adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: resposta.texto });
    } catch (error) {
      if (jogoAtualRef.current === alvo) {
        adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: apiErrorMessage(error) });
      }
    } finally {
      setPensando(false);
    }
  }

  async function listaOficial() {
    if (!jogoId || ocupado) {
      return;
    }

    const alvo = jogoId;
    adicionarMensagem({ autor: 'usuario', texto: 'Lista oficial' });
    setPensando(true);

    try {
      const lista = await gerarListaOficial(alvo);

      if (jogoAtualRef.current !== alvo) {
        return;
      }

      adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: lista.texto });
    } catch (error) {
      if (jogoAtualRef.current === alvo) {
        adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: apiErrorMessage(error) });
      }
    } finally {
      setPensando(false);
    }
  }

  async function enviarTexto(comandoBruto: string) {
    const comando = comandoBruto.trim();

    if (!jogoId || comando === '' || ocupado) {
      return;
    }

    const alvo = jogoId;
    const historico = montarHistorico();
    setTexto('');
    adicionarMensagem({ autor: 'usuario', texto: comando });
    setPensando(true);

    try {
      const resposta = await interpretarComando(alvo, comando, historico);

      if (jogoAtualRef.current !== alvo) {
        return;
      }

      if (resposta.tipo === 'resposta') {
        adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: resposta.texto });
      } else {
        adicionarMensagem({
          autor: 'biriba',
          tipo: 'proposta',
          resumo: resposta.resumo,
          acoes: resposta.acoes,
          descricoes: resposta.acoes.map(descricaoDaAcao),
          status: 'pendente',
        });
      }
    } catch (error) {
      if (jogoAtualRef.current === alvo) {
        adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: apiErrorMessage(error) });
      }
    } finally {
      setPensando(false);
    }
  }

  function enviar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    void enviarTexto(texto);
  }

  async function aplicar(mensagem: MensagemBiribaProposta) {
    if (!jogoId || ocupado) {
      return;
    }

    const alvo = jogoId;
    setAplicando(true);
    const refs: Record<string, string> = {};

    try {
      for (const acao of mensagem.acoes) {
        if (acao.tipo === 'alocar') {
          await alocarJogo(alvo);
        } else if (acao.tipo === 'criarVan') {
          const van = await criarVan(alvo, { rota: acao.rota as Rota });
          if (acao.ref) {
            refs[acao.ref] = van.id;
          }
        } else if (acao.tipo === 'criarSpin') {
          const spin = await criarSpin(alvo, { rota: acao.rota as Rota });
          if (acao.ref) {
            refs[acao.ref] = spin.id;
          }
        } else if (acao.tipo === 'mover') {
          const destinoId = acao.destinoId ?? (acao.destinoRef ? (refs[acao.destinoRef] ?? null) : null);
          await moverParticipantes(alvo, {
            participanteIds: acao.participanteIds ?? [],
            destino: acao.destino ?? 'Fora',
            destinoId: acao.destino === 'Fora' ? null : destinoId,
          });
        } else if (acao.tipo === 'removerVan') {
          await removerVan(alvo, acao.destinoId as string);
        } else if (acao.tipo === 'removerSpin') {
          await removerSpin(alvo, acao.destinoId as string);
        } else if (acao.tipo === 'definirResponsavel') {
          await definirResponsavelVan(alvo, acao.destinoId as string, {
            motorista: acao.motorista ?? '',
            responsavelId: acao.participanteIds?.[0] as string,
          });
        } else if (acao.tipo === 'convocar') {
          await convocarParticipantes(alvo, { participanteIds: acao.participanteIds ?? [] });
        } else if (acao.tipo === 'desconvocar') {
          for (const participanteId of acao.participanteIds ?? []) {
            await desconvocarParticipante(alvo, participanteId);
          }
        } else if (acao.tipo === 'marcarPagamento') {
          for (const participanteId of acao.participanteIds ?? []) {
            await marcarPago(alvo, participanteId);
          }
        } else if (acao.tipo === 'desmarcarPagamento') {
          for (const participanteId of acao.participanteIds ?? []) {
            await desmarcarPago(alvo, participanteId);
          }
        } else if (acao.tipo === 'usarCredito') {
          for (const participanteId of acao.participanteIds ?? []) {
            await usarCredito(alvo, participanteId);
          }
        }
      }

      if (jogoAtualRef.current === alvo) {
        marcarStatus(mensagem.id, 'aplicada');
      }

      // As ações já foram aplicadas: uma falha no reload não pode virar "Proposta não aplicada."
      await onRecarregar().catch(() => undefined);
    } catch (error) {
      const erro = apiErrorMessage(error);

      if (jogoAtualRef.current === alvo) {
        marcarStatus(mensagem.id, 'falhou');
        adicionarMensagem({ autor: 'biriba', tipo: 'texto', texto: erro });
      }

      await onRecarregar().catch(() => undefined);
    } finally {
      setAplicando(false);
    }
  }

  return (
    <>
      {aberto && (
        <button
          type="button"
          className="chat-fundo"
          aria-label="Fechar Biriba"
          onClick={() => setAberto(false)}
        />
      )}

      <aside className={aberto ? 'chat-biriba' : 'chat-biriba fechado'} aria-label="Chat Biriba">
        <header className="chat-biriba-topo">
          <h2>
            <span aria-hidden="true">🐶</span>
            Biriba
          </h2>

          <div className="acoes">
            <button
              type="button"
              onClick={() => void situacao()}
              disabled={!jogoId || ocupado}
              title="Explicar a situação atual da alocação"
            >
              Situação
            </button>
            <button type="button" onClick={() => setAberto(false)} ref={refFechar}>
              Fechar
            </button>
          </div>
        </header>

        <div className="chat-biriba-chips">
          <button type="button" onClick={() => void situacao()} disabled={!jogoId || ocupado}>
            Situação
          </button>
          <button
            type="button"
            onClick={() => void situacao('Quitandinha')}
            disabled={!jogoId || ocupado}
          >
            Situação Quitandinha
          </button>
          <button
            type="button"
            onClick={() => void situacao('Bingen')}
            disabled={!jogoId || ocupado}
          >
            Situação Bingen
          </button>
          <button
            type="button"
            onClick={() => void enviarTexto('Quem não pagou?')}
            disabled={!jogoId || ocupado}
          >
            Quem não pagou?
          </button>
          <button type="button" onClick={() => void listaOficial()} disabled={!jogoId || ocupado}>
            Lista oficial
          </button>
        </div>

        <div className="chat-biriba-mensagens" ref={mensagensRef}>
          {!jogoId && (
            <p className="chat-biriba-vazio">Selecione um jogo para conversar com o Biriba.</p>
          )}

          {jogoId && mensagens.length === 0 && !pensando && (
            <p className="chat-biriba-vazio">
              Clique em “Situação” ou pergunte algo (ex.: “Quem não pagou?”); para ações, escreva um
              comando como “convoca o P3” ou “cria uma van em Quitandinha”.
            </p>
          )}

          {mensagens.map((mensagem) => {
            if (mensagem.autor === 'usuario') {
              return (
                <div key={mensagem.id} className="chat-msg usuario">
                  <p>{mensagem.texto}</p>
                </div>
              );
            }

            if (mensagem.tipo === 'texto') {
              return (
                <div key={mensagem.id} className="chat-msg biriba">
                  <p>{mensagem.texto}</p>
                </div>
              );
            }

            return (
              <div key={mensagem.id} className="chat-msg biriba">
                {mensagem.resumo && <p>{mensagem.resumo}</p>}
                <ol>
                  {mensagem.descricoes.map((descricao, indice) => (
                    <li key={indice}>{descricao}</li>
                  ))}
                </ol>

                {mensagem.status === 'pendente' ? (
                  <div className="acoes compactas">
                    <button type="button" onClick={() => void aplicar(mensagem)} disabled={ocupado}>
                      Aplicar
                    </button>
                    <button
                      type="button"
                      className="perigo"
                      onClick={() => marcarStatus(mensagem.id, 'descartada')}
                      disabled={ocupado}
                    >
                      Descartar
                    </button>
                  </div>
                ) : (
                  <p className="chat-status">{STATUS_LABEL[mensagem.status]}</p>
                )}
              </div>
            );
          })}

          {pensando && (
            <div className="chat-msg biriba chat-digitando">
              <p>Biriba está digitando…</p>
            </div>
          )}
        </div>

        <form className="chat-biriba-composer" onSubmit={enviar}>
          <input
            value={texto}
            onChange={(event) => setTexto(event.target.value)}
            placeholder={jogoId ? 'Escreva para o Biriba…' : 'Selecione um jogo…'}
            maxLength={500}
            disabled={!jogoId}
            aria-label="Mensagem para o Biriba"
          />
          <button type="submit" disabled={!jogoId || ocupado || texto.trim() === ''}>
            Enviar
          </button>
        </form>
      </aside>

      {!aberto && (
        <button type="button" className="biriba-fab" onClick={() => setAberto(true)}>
          <span aria-hidden="true">🐶</span>
          Biriba
        </button>
      )}
    </>
  );
}
