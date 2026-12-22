import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import axios from 'axios';
import { useSearchParams } from 'react-router-dom';
import {
  api,
  apiErrorMessage,
  desembarcar,
  embarcar,
  finalizarJogo,
  getToken,
  obterAlocacao,
  obterCheckins,
  obterResponsavelJogo,
  obterResponsavelJogos,
} from '../api/client';
import { useAuth } from '../auth/AuthContext';
import CabecalhoPagina from '../components/CabecalhoPagina';
import Icone from '../components/Icone';
import { useJogoDaUrl } from '../hooks/useJogoDaUrl';
import { enfileirar, lerFila, novoId, sincronizarFila } from '../pwa/filaCheckins';
import type { ItemFilaCheckin } from '../pwa/filaCheckins';
import type { Alocacao, Checkin, Jogo, Participante, Rota, Sentido } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CHAVE_JOGO_SELECIONADO = 'carona.diaDoJogo.jogoId';

export default function DiaDoJogoPage() {
  const { perfil } = useAuth();
  const ehResponsavel = perfil === 'Responsavel';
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
        mapa.set(`${item.participanteId}|${item.sentido ?? 'ida'}`, item);
      }
    }

    return mapa;
  }, [fila, jogoId]);

  const rotas = ROTAS.filter((rota) => alocacoes.some((a) => a.rota === rota));
  const jogoSelecionado = jogos.find((j) => j.id === jogoId) ?? null;
  const finalizado = jogoSelecionado?.finalizado === true;

  const carregarJogos = useCallback(async () => {
    try {
      const data = ehResponsavel
        ? await obterResponsavelJogos()
        : (await api.get<Jogo[]>('/api/jogos')).data;
      setJogos(data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, [ehResponsavel]);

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
      if (ehResponsavel) {
        const [van, checkinsRes] = await Promise.all([
          obterResponsavelJogo(alvo),
          obterCheckins(alvo),
        ]);

        if (jogoAtualRef.current !== alvo) {
          return;
        }

        setAlocacoes([
          {
            id: `${alvo}:${van.vanId}`,
            jogoId: alvo,
            rota: van.rota,
            vans: [
              {
                id: van.vanId,
                motorista: '',
                responsavelId: van.responsavelParticipanteId,
                participanteIds: van.pessoas.map((p) => p.participanteId),
                ocupacao: van.pessoas.length,
              },
            ],
            spin: null,
            participantesEscalados: [],
            participantesPendentes: [],
          },
        ]);
        setParticipantes(
          van.pessoas.map((p) => ({
            id: p.participanteId,
            nome: p.nome,
            whatsApp: '',
            cpf: null,
            rota: van.rota,
            grupoId: null,
          })),
        );
        setCheckins(Object.fromEntries(checkinsRes.map((c) => [c.participanteId, c])));
        return;
      }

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

  async function alternar(participanteId: string, sentido: Sentido) {
    const alvo = jogoId;

    if (!alvo || ocupado) {
      return;
    }

    const { embarcou, pendente } = estadoEfetivo(participanteId, sentido);
    const acao: ItemFilaCheckin['acao'] = embarcou ? 'desembarcar' : 'embarcar';
    const item = {
      id: novoId(),
      jogoId: alvo,
      participanteId,
      sentido,
      acao,
      criadoEm: new Date().toISOString(),
    };

    if (pendente) {
      enfileirar(item);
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
          ? await embarcar(alvo, participanteId, sentido)
          : await desembarcar(alvo, participanteId, sentido);

      if (jogoAtualRef.current === alvo) {
        setCheckins((atual) => ({ ...atual, [participanteId]: resposta }));
        setErro('');
      }
    } catch (error) {
      if (axios.isAxiosError(error) && !error.response) {
        enfileirar(item);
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

  function estadoEfetivo(participanteId: string, sentido: Sentido): { embarcou: boolean; pendente: boolean } {
    const pendente = pendentePorParticipante.get(`${participanteId}|${sentido}`);

    if (pendente) {
      return { embarcou: pendente.acao === 'embarcar', pendente: true };
    }

    const checkin = checkins[participanteId];

    return {
      embarcou: sentido === 'ida' ? checkin?.embarcouIda === true : checkin?.embarcouVolta === true,
      pendente: false,
    };
  }

  function horarioDe(participanteId: string, sentido: Sentido): string {
    const checkin = checkins[participanteId];
    const valor = sentido === 'ida' ? checkin?.horarioIda : checkin?.horarioVolta;

    return valor
      ? new Date(valor).toLocaleTimeString('pt-BR', {
          hour: '2-digit',
          minute: '2-digit',
        })
      : '';
  }

  function embarcados(participanteIds: string[], sentido: Sentido): number {
    return participanteIds.filter(
      (participanteId) => estadoEfetivo(participanteId, sentido).embarcou,
    ).length;
  }

  function renderBotao(participanteId: string, sentido: Sentido) {
    const { embarcou, pendente } = estadoEfetivo(participanteId, sentido);
    const horario = horarioDe(participanteId, sentido);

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
        aria-label={`${nome(participanteId)} — ${sentido}`}
        disabled={ocupado || finalizado}
        onClick={() => void alternar(participanteId, sentido)}
      >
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

  async function finalizarJogoSelecionado() {
    if (!jogoSelecionado) {
      return;
    }

    if (
      !window.confirm(
        `Finalizar "${jogoSelecionado.adversarioNome}"? Depois de finalizado, o jogo não pode mais ser alterado.`,
      )
    ) {
      return;
    }

    try {
      await finalizarJogo(jogoSelecionado.id);
      await carregarJogos();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Dia do jogo" subtitulo="Marque quem embarcou em cada van." />

      {erro && <p className="erro">{erro}</p>}

      {finalizado && <p className="aviso">Jogo finalizado. Não é possível alterar.</p>}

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
          {jogoSelecionado.estadioNome && (
            <>
              {' · '}Estádio: {jogoSelecionado.estadioNome} ({jogoSelecionado.estadioCidade})
            </>
          )}
          {' '}
          {finalizado ? (
            <span className="selo selo-finalizado">Finalizado</span>
          ) : (
            !ehResponsavel && (
              <button type="button" onClick={() => void finalizarJogoSelecionado()}>
                Finalizar jogo
              </button>
            )
          )}
        </p>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : ehResponsavel && jogos.length === 0 ? (
        <p className="vazio">Nenhum jogo em que você é responsável de van.</p>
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
                    {`Van ${indice + 1} · ${embarcados(van.participanteIds, 'ida')}/${van.ocupacao} ida · ${embarcados(van.participanteIds, 'volta')}/${van.ocupacao} volta`}
                  </h3>
                  <ul className="embarque-lista">
                    <li className="embarque-cabecalho">
                      <span>Nome</span>
                      <span>Ida</span>
                      <span>Volta</span>
                    </li>
                    {van.participanteIds.map((participanteId) => (
                      <li key={participanteId} className="embarque-linha">
                        <span className="embarque-nome">
                          {nome(participanteId)}
                          {participanteId === van.responsavelId ? ' (Resp)' : ''}
                        </span>
                        {renderBotao(participanteId, 'ida')}
                        {renderBotao(participanteId, 'volta')}
                      </li>
                    ))}
                  </ul>
                </div>
              ))}

              {alocacao.spin && (
                <div className="bloco">
                  <h3>
                    {`Spin · ${embarcados(alocacao.spin.participanteIds, 'ida')}/${alocacao.spin.ocupacao} ida · ${embarcados(alocacao.spin.participanteIds, 'volta')}/${alocacao.spin.ocupacao} volta`}
                  </h3>
                  <ul className="embarque-lista">
                    <li className="embarque-cabecalho">
                      <span>Nome</span>
                      <span>Ida</span>
                      <span>Volta</span>
                    </li>
                    {alocacao.spin.participanteIds.map((participanteId) => (
                      <li key={participanteId} className="embarque-linha">
                        <span className="embarque-nome">{nome(participanteId)}</span>
                        {renderBotao(participanteId, 'ida')}
                        {renderBotao(participanteId, 'volta')}
                      </li>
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
