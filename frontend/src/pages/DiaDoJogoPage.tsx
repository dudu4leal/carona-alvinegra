import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import axios from 'axios';
import { useSearchParams } from 'react-router-dom';
import {
  api,
  apiErrorMessage,
  desembarcar,
  embarcar,
  getToken,
  obterAlocacao,
  obterCheckins,
} from '../api/client';
import CabecalhoPagina from '../components/CabecalhoPagina';
import Icone from '../components/Icone';
import { useJogoDaUrl } from '../hooks/useJogoDaUrl';
import { enfileirar, lerFila, novoId, sincronizarFila } from '../pwa/filaCheckins';
import type { ItemFilaCheckin } from '../pwa/filaCheckins';
import type { Alocacao, Checkin, Jogo, Participante, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CHAVE_JOGO_SELECIONADO = 'carona.diaDoJogo.jogoId';

export default function DiaDoJogoPage() {
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [jogoId, setJogoId] = useState('');
  const [alocacoes, setAlocacoes] = useState<Alocacao[]>([]);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [checkins, setCheckins] = useState<Record<string, Checkin>>({});
  const [fila, setFila] = useState<ItemFilaCheckin[]>(() => lerFila());
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [carregandoJogo, setCarregandoJogo] = useState(false);
  const [salvandoId, setSalvandoId] = useState<string | null>(null);
  const jogoAtualRef = useRef('');
  const [params] = useSearchParams();
  const alvoDaUrl = params.get('jogo');
  const alvoDaUrlValido = alvoDaUrl !== null && jogos.some((jogo) => jogo.id === alvoDaUrl);

  useJogoDaUrl(jogos, jogoId, selecionarJogo);

  const ocupado = salvandoId !== null;

  const participantePorId = useMemo(
    () => new Map(participantes.map((p) => [p.id, p])),
    [participantes],
  );

  const pendentePorParticipante = useMemo(() => {
    const mapa = new Map<string, ItemFilaCheckin>();

    for (const item of fila) {
      if (item.jogoId === jogoId) {
        mapa.set(item.participanteId, item);
      }
    }

    return mapa;
  }, [fila, jogoId]);

  const rotas = ROTAS.filter((rota) => alocacoes.some((a) => a.rota === rota));
  const jogoSelecionado = jogos.find((j) => j.id === jogoId) ?? null;

  const carregarJogos = useCallback(async () => {
    try {
      const { data } = await api.get<Jogo[]>('/api/jogos');
      setJogos(data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregarJogos();
  }, [carregarJogos]);

  async function carregarJogo(alvo: string) {
    if (!alvo) {
      return;
    }

    jogoAtualRef.current = alvo;
    setCarregandoJogo(true);
    setErro('');

    try {
      const [alocacoesRes, participantesRes, checkinsRes] = await Promise.all([
        obterAlocacao(alvo),
        api.get<Participante[]>('/api/participantes'),
        obterCheckins(alvo),
      ]);

      if (jogoAtualRef.current !== alvo) {
        return;
      }

      setAlocacoes(alocacoesRes);
      setParticipantes(participantesRes.data);
      setCheckins(Object.fromEntries(checkinsRes.map((c) => [c.participanteId, c])));
    } catch (error) {
      if (jogoAtualRef.current === alvo) {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setCarregandoJogo(false);
    }
  }

  const executarFlush = useCallback(async () => {
    const { confirmados, erros } = await sincronizarFila();
    setFila(lerFila());

    const doJogoAtual = confirmados.filter((checkin) => checkin.jogoId === jogoAtualRef.current);

    if (doJogoAtual.length > 0) {
      setCheckins((atual) => {
        const proximo = { ...atual };

        for (const checkin of doJogoAtual) {
          proximo[checkin.participanteId] = checkin;
        }

        return proximo;
      });
    }

    if (erros.length > 0) {
      setErro(erros[erros.length - 1]);
    }
  }, []);

  useEffect(() => {
    if (getToken()) {
      void executarFlush();
    }

    const aoVoltarOnline = () => {
      void executarFlush();
    };

    window.addEventListener('online', aoVoltarOnline);

    return () => window.removeEventListener('online', aoVoltarOnline);
  }, [executarFlush]);

  useEffect(() => {
    if (jogos.length === 0 || jogoId !== '' || alvoDaUrlValido) {
      return;
    }

    const salvo = localStorage.getItem(CHAVE_JOGO_SELECIONADO);

    if (!salvo) {
      return;
    }

    if (!jogos.some((jogo) => jogo.id === salvo)) {
      localStorage.removeItem(CHAVE_JOGO_SELECIONADO);
      return;
    }

    setJogoId(salvo);
    jogoAtualRef.current = salvo;
    void carregarJogo(salvo);
  }, [jogos, jogoId, alvoDaUrlValido]);

  async function selecionarJogo(valor: string) {
    if (valor) {
      localStorage.setItem(CHAVE_JOGO_SELECIONADO, valor);
    } else {
      localStorage.removeItem(CHAVE_JOGO_SELECIONADO);
    }

    setJogoId(valor);
    setAlocacoes([]);
    setCheckins({});
    setErro('');
    jogoAtualRef.current = valor;

    if (valor) {
      await carregarJogo(valor);
    }
  }

  async function alternar(participanteId: string) {
    const alvo = jogoId;

    if (!alvo || ocupado) {
      return;
    }

    const { embarcou, pendente } = estadoEfetivo(participanteId);
    const acao: ItemFilaCheckin['acao'] = embarcou ? 'desembarcar' : 'embarcar';

    if (pendente) {
      enfileirar({
        id: novoId(),
        jogoId: alvo,
        participanteId,
        acao,
        criadoEm: new Date().toISOString(),
      });
      setFila(lerFila());
      setErro('');

      if (navigator.onLine) {
        void executarFlush();
      }

      return;
    }

    setSalvandoId(participanteId);

    try {
      const resposta =
        acao === 'embarcar'
          ? await embarcar(alvo, participanteId)
          : await desembarcar(alvo, participanteId);

      if (jogoAtualRef.current === alvo) {
        setCheckins((atual) => ({ ...atual, [participanteId]: resposta }));
        setErro('');
      }
    } catch (error) {
      if (axios.isAxiosError(error) && !error.response) {
        enfileirar({
          id: novoId(),
          jogoId: alvo,
          participanteId,
          acao,
          criadoEm: new Date().toISOString(),
        });
        setFila(lerFila());

        if (navigator.onLine) {
          void executarFlush();
        }

        return;
      }

      if (jogoAtualRef.current === alvo) {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setSalvandoId(null);
    }
  }

  function nome(participanteId: string) {
    return participantePorId.get(participanteId)?.nome ?? '(participante removido)';
  }

  function estadoEfetivo(participanteId: string): { embarcou: boolean; pendente: boolean } {
    const pendente = pendentePorParticipante.get(participanteId);

    if (pendente) {
      return { embarcou: pendente.acao === 'embarcar', pendente: true };
    }

    return { embarcou: checkins[participanteId]?.embarcou === true, pendente: false };
  }

  function embarcados(participanteIds: string[]): number {
    return participanteIds.filter((participanteId) => estadoEfetivo(participanteId).embarcou).length;
  }

  function renderPessoa(participanteId: string, responsavel: boolean) {
    const { embarcou, pendente } = estadoEfetivo(participanteId);
    const checkin = checkins[participanteId];
    const horario = checkin?.horarioCheckin
      ? new Date(checkin.horarioCheckin).toLocaleTimeString('pt-BR', {
          hour: '2-digit',
          minute: '2-digit',
        })
      : '';

    const classes = ['embarque-pessoa'];

    if (embarcou) {
      classes.push('embarcado');
    }

    if (pendente) {
      classes.push('pendente');
    }

    return (
      <button
        type="button"
        className={classes.join(' ')}
        aria-pressed={embarcou}
        disabled={ocupado}
        onClick={() => void alternar(participanteId)}
      >
        <span className="embarque-nome">
          {nome(participanteId)}
          {responsavel ? ' (Resp)' : ''}
        </span>
        <span className="embarque-marca">
          {pendente ? (
            'Pendente'
          ) : embarcou ? (
            <>
              <Icone nome="embarque" tamanho={16} /> Embarcou {horario}
            </>
          ) : (
            'Embarcar'
          )}
        </span>
      </button>
    );
  }

  return (
    <section>
      <CabecalhoPagina titulo="Dia do jogo" subtitulo="Marque quem embarcou em cada van." />

      {erro && <p className="erro">{erro}</p>}

      <div className="formulario">
        <label>
          Jogo
          <select
            value={jogoId}
            disabled={ocupado}
            onChange={(event) => void selecionarJogo(event.target.value)}
          >
            <option value="">Selecione…</option>
            {jogos.map((jogo) => (
              <option key={jogo.id} value={jogo.id}>
                {jogo.competicaoCodigo} — {jogo.adversarioNome}
              </option>
            ))}
          </select>
        </label>

        <button
          type="button"
          onClick={() => void carregarJogo(jogoId)}
          disabled={!jogoId || carregandoJogo || ocupado}
        >
          {carregandoJogo ? 'Atualizando…' : 'Atualizar'}
        </button>
      </div>

      {jogoSelecionado && (
        <p>
          <strong>
            {jogoSelecionado.competicaoCodigo} — {jogoSelecionado.adversarioNome}
          </strong>
          {' · '}Saída {jogoSelecionado.horarioSaida.slice(0, 5)}
          {' · '}Embarque: {jogoSelecionado.pontoEmbarque}
        </p>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : !jogoId ? (
        <p className="vazio">Selecione um jogo para começar.</p>
      ) : carregandoJogo ? (
        <p className="carregando">Carregando…</p>
      ) : rotas.length === 0 ? (
        <p className="vazio">Nenhuma van ou spin. Rode a alocação.</p>
      ) : (
        rotas.map((rota) => {
          const alocacao = alocacoes.find((a) => a.rota === rota)!;

          return (
            <article key={rota} className="cartao">
              <h2>Rota {rota}</h2>

              {alocacao.vans.map((van, indice) => (
                <div key={van.id} className="bloco">
                  <h3>
                    Van {indice + 1} · {embarcados(van.participanteIds)}/{van.ocupacao} embarcados
                  </h3>
                  <ul className="embarque-lista">
                    {van.participanteIds.map((participanteId) => (
                      <li key={participanteId}>
                        {renderPessoa(participanteId, participanteId === van.responsavelId)}
                      </li>
                    ))}
                  </ul>
                </div>
              ))}

              {alocacao.spin && (
                <div className="bloco">
                  <h3>
                    Spin · {embarcados(alocacao.spin.participanteIds)}/{alocacao.spin.ocupacao}{' '}
                    embarcados
                  </h3>
                  <ul className="embarque-lista">
                    {alocacao.spin.participanteIds.map((participanteId) => (
                      <li key={participanteId}>{renderPessoa(participanteId, false)}</li>
                    ))}
                  </ul>
                </div>
              )}
            </article>
          );
        })
      )}
    </section>
  );
}
