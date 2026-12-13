import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import axios from 'axios';
import {
  alocarJogo,
  api,
  apiErrorMessage,
  criarSpin,
  criarVan,
  definirResponsavelVan,
  moverParticipantes,
  obterAlocacao,
  obterResumo,
  removerSpin,
  removerVan,
} from '../api/client';
import type {
  Alocacao,
  Grupo,
  Jogo,
  Participante,
  Rota,
  RotaResumo,
  VanAlocada,
} from '../types';

const SEM_RESPONSAVEL = '00000000-0000-0000-0000-000000000000';
const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CAPACIDADE_VAN = 15;
const CAPACIDADE_SPIN = 6;

interface RascunhoVan {
  motorista: string;
  responsavelId: string;
}

interface Destino {
  value: string;
  label: string;
}

function montarRascunhos(alocacoes: Alocacao[]): Record<string, RascunhoVan> {
  const rascunhos: Record<string, RascunhoVan> = {};

  for (const alocacao of alocacoes) {
    for (const van of alocacao.vans) {
      rascunhos[van.id] = {
        motorista: van.motorista,
        responsavelId: van.responsavelId === SEM_RESPONSAVEL ? '' : van.responsavelId,
      };
    }
  }

  return rascunhos;
}

export default function AlocacaoPage() {
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [jogoId, setJogoId] = useState('');
  const [alocacoes, setAlocacoes] = useState<Alocacao[]>([]);
  const [resumo, setResumo] = useState<RotaResumo[]>([]);
  const [rascunhos, setRascunhos] = useState<Record<string, RascunhoVan>>({});
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [processando, setProcessando] = useState(false);
  const [rotaAcao, setRotaAcao] = useState<Rota>('Quitandinha');
  const sequencia = useRef(0);

  const carregarBase = useCallback(async () => {
    setCarregando(true);

    try {
      const [jogosRes, participantesRes, gruposRes] = await Promise.all([
        api.get<Jogo[]>('/api/jogos'),
        api.get<Participante[]>('/api/participantes'),
        api.get<Grupo[]>('/api/grupos'),
      ]);

      setJogos(jogosRes.data);
      setParticipantes(participantesRes.data);
      setGrupos(gruposRes.data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  const carregarAlocacao = useCallback(async (id: string) => {
    const atual = ++sequencia.current;

    if (!id) {
      setAlocacoes([]);
      setResumo([]);
      setRascunhos({});
      return;
    }

    try {
      const [alocacoesData, resumoData] = await Promise.all([
        obterAlocacao(id),
        obterResumo(id),
      ]);

      if (atual !== sequencia.current) {
        return;
      }

      setAlocacoes(alocacoesData);
      setResumo(resumoData);
      setRascunhos(montarRascunhos(alocacoesData));
      setErro('');
    } catch (error) {
      if (atual !== sequencia.current) {
        return;
      }

      if (axios.isAxiosError(error) && error.response?.status === 404) {
        setAlocacoes([]);
        setResumo([]);
        setRascunhos({});
        setErro('');
      } else {
        setAlocacoes([]);
        setResumo([]);
        setRascunhos({});
        setErro(apiErrorMessage(error));
      }
    }
  }, []);

  useEffect(() => {
    void carregarBase();
  }, [carregarBase]);

  useEffect(() => {
    void carregarAlocacao(jogoId);
  }, [jogoId, carregarAlocacao]);

  const participantePorId = useMemo(
    () => new Map(participantes.map((participante) => [participante.id, participante])),
    [participantes],
  );

  const grupoPorId = useMemo(
    () => new Map(grupos.map((grupo) => [grupo.id, grupo])),
    [grupos],
  );

  const rotasComDados = useMemo(
    () =>
      ROTAS.filter(
        (rota) =>
          resumo.some((item) => item.rota === rota) ||
          alocacoes.some((item) => item.rota === rota),
      ),
    [alocacoes, resumo],
  );

  function nomeDoParticipante(id: string): string {
    return participantePorId.get(id)?.nome ?? '(participante removido)';
  }

  function rotuloDoParticipante(id: string): string {
    const participante = participantePorId.get(id);
    const grupo = participante?.grupoId ? grupoPorId.get(participante.grupoId) : undefined;

    if (!participante) {
      return '(participante removido)';
    }

    return grupo ? `${participante.nome} (${grupo.nome})` : participante.nome;
  }

  function alocacaoDaRota(rota: Rota): Alocacao | undefined {
    return alocacoes.find((alocacao) => alocacao.rota === rota);
  }

  function resumoDaRota(rota: Rota): RotaResumo | undefined {
    return resumo.find((item) => item.rota === rota);
  }

  function destinos(rota: Rota): Destino[] {
    const alocacao = alocacaoDaRota(rota);
    const opcoes: Destino[] = [{ value: 'fora', label: 'Não alocado' }];

    alocacao?.vans.forEach((van, indice) => {
      opcoes.push({ value: `van:${van.id}`, label: `Van ${indice + 1}` });
    });

    if (alocacao?.spin) {
      opcoes.push({ value: `spin:${alocacao.spin.id}`, label: 'Spin' });
    }

    return opcoes;
  }

  async function recarregar() {
    if (!jogoId) {
      return;
    }

    const [alocacoesData, resumoData] = await Promise.all([
      obterAlocacao(jogoId),
      obterResumo(jogoId),
    ]);

    setAlocacoes(alocacoesData);
    setResumo(resumoData);
    setRascunhos(montarRascunhos(alocacoesData));
    setErro('');
  }

  async function executar(acao: () => Promise<unknown>) {
    if (!jogoId) {
      return;
    }

    setProcessando(true);

    try {
      await acao();
      await recarregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  function mover(participanteIds: string[], destino: string) {
    if (!destino || participanteIds.length === 0) {
      return;
    }

    const [tipo, destinoId] = destino.split(':');

    if (tipo === 'fora') {
      void executar(() =>
        moverParticipantes(jogoId, {
          participanteIds,
          destino: 'Fora',
          destinoId: null,
        }),
      );
      return;
    }

    void executar(() =>
      moverParticipantes(jogoId, {
        participanteIds,
        destino: tipo === 'spin' ? 'Spin' : 'Van',
        destinoId: destinoId ?? null,
      }),
    );
  }

  function alocar() {
    const temAlocacaoManual = alocacoes.some(
      (alocacao) => alocacao.vans.length > 0 || alocacao.spin,
    );

    if (
      temAlocacaoManual &&
      !window.confirm('Isso recalcula a alocação e descarta os ajustes manuais. Continuar?')
    ) {
      return;
    }

    void executar(() => alocarJogo(jogoId));
  }

  function adicionarVan() {
    void executar(() => criarVan(jogoId, { rota: rotaAcao }));
  }

  function adicionarSpin() {
    void executar(() => criarSpin(jogoId, { rota: rotaAcao }));
  }

  function excluirVan(van: VanAlocada) {
    if (!window.confirm('Remover esta van? Os participantes voltam para "Não alocados".')) {
      return;
    }

    void executar(() => removerVan(jogoId, van.id));
  }

  function excluirSpin(spinId: string) {
    if (!window.confirm('Remover a spin? Os participantes voltam para "Não alocados".')) {
      return;
    }

    void executar(() => removerSpin(jogoId, spinId));
  }

  function atualizarRascunho(van: VanAlocada, campo: keyof RascunhoVan, valor: string) {
    setRascunhos((atuais) => {
      const atual = atuais[van.id] ?? {
        motorista: van.motorista,
        responsavelId: van.responsavelId === SEM_RESPONSAVEL ? '' : van.responsavelId,
      };

      return {
        ...atuais,
        [van.id]: { ...atual, [campo]: valor },
      };
    });
  }

  function salvarResponsavel(van: VanAlocada) {
    const rascunho = rascunhos[van.id];

    if (!rascunho) {
      return;
    }

    void executar(() =>
      definirResponsavelVan(jogoId, van.id, {
        motorista: rascunho.motorista,
        responsavelId: rascunho.responsavelId || SEM_RESPONSAVEL,
      }),
    );
  }

  function renderizarDestino(rota: Rota, participanteId: string, origem: string) {
    return (
      <select
        value=""
        disabled={processando}
        onChange={(event) => mover([participanteId], event.target.value)}
        aria-label={`Mover ${nomeDoParticipante(participanteId)}`}
      >
        <option value="">Mover para…</option>
        {destinos(rota)
          .filter((destino) => destino.value !== origem)
          .map((destino) => (
            <option key={destino.value} value={destino.value}>
              {destino.label}
            </option>
          ))}
      </select>
    );
  }

  return (
    <section>
      <h1>Alocação</h1>

      {erro && <p className="erro">{erro}</p>}

      <div className="formulario">
        <label>
          Jogo
          <select value={jogoId} onChange={(event) => setJogoId(event.target.value)}>
            <option value="">Selecione…</option>
            {jogos.map((jogo) => (
              <option key={jogo.id} value={jogo.id}>
                {jogo.competicaoCodigo} — {jogo.adversario}
              </option>
            ))}
          </select>
        </label>

        <button type="button" onClick={alocar} disabled={!jogoId || processando}>
          {processando ? 'Processando…' : 'Alocar'}
        </button>
      </div>

      <div className="formulario">
        <label>
          Rota
          <select
            value={rotaAcao}
            onChange={(event) => setRotaAcao(event.target.value as Rota)}
          >
            {ROTAS.map((rota) => (
              <option key={rota} value={rota}>
                {rota}
              </option>
            ))}
          </select>
        </label>

        <button type="button" onClick={adicionarVan} disabled={!jogoId || processando}>
          Nova van
        </button>

        <button type="button" onClick={adicionarSpin} disabled={!jogoId || processando}>
          Nova spin
        </button>
      </div>

      {carregando ? (
        <p>Carregando…</p>
      ) : !jogoId ? (
        <p>Selecione um jogo para alocar.</p>
      ) : rotasComDados.length === 0 ? (
        <p>Nenhuma alocação e nenhum participante. Cadastre participantes ou clique em &quot;Alocar&quot;.</p>
      ) : (
        rotasComDados.map((rota) => {
          const alocacao = alocacaoDaRota(rota);
          const dadosRota = resumoDaRota(rota);
          const escalados = alocacao?.participantesEscalados ?? [];
          const pendentes = alocacao?.participantesPendentes ?? [];
          const escaladosPorGrupo = new Map<string, string[]>();

          for (const participanteId of escalados) {
            const grupoId = participantePorId.get(participanteId)?.grupoId;

            if (!grupoId) {
              continue;
            }

            const atuais = escaladosPorGrupo.get(grupoId) ?? [];
            atuais.push(participanteId);
            escaladosPorGrupo.set(grupoId, atuais);
          }

          return (
            <article key={rota} className="cartao">
              <h2>Rota {rota}</h2>

              {dadosRota ? (
                <>
                  <p className={dadosRota.vanPossivel ? 'aviso' : 'erro'}>{dadosRota.mensagem}</p>
                  <p>
                    Confirmados {dadosRota.confirmados} · Pendentes {dadosRota.pendentes} · Faltam{' '}
                    {dadosRota.faltamParaVan} para van
                  </p>
                </>
              ) : (
                <p>Sem participantes nesta rota.</p>
              )}

              {alocacao && alocacao.vans.length > 0 ? (
                alocacao.vans.map((van, indice) => {
                  const rascunho = rascunhos[van.id] ?? {
                    motorista: van.motorista,
                    responsavelId:
                      van.responsavelId === SEM_RESPONSAVEL ? '' : van.responsavelId,
                  };

                  return (
                    <div key={van.id} className="bloco">
                      <h3>
                        Van {indice + 1} ({rota}) — {van.ocupacao}/{CAPACIDADE_VAN}
                      </h3>

                      <ol>
                        {van.participanteIds.map((participanteId, posicao) => (
                          <li key={participanteId}>
                            {posicao + 1}. {rotuloDoParticipante(participanteId)}
                            {participanteId === van.responsavelId ? ' (Resp)' : ''}{' '}
                            {renderizarDestino(rota, participanteId, `van:${van.id}`)}
                          </li>
                        ))}
                      </ol>

                      <div className="formulario">
                        <label>
                          Motorista
                          <input
                            value={rascunho.motorista}
                            onChange={(event) =>
                              atualizarRascunho(van, 'motorista', event.target.value)
                            }
                            maxLength={100}
                          />
                        </label>

                        <label>
                          Responsável
                          <select
                            value={rascunho.responsavelId}
                            onChange={(event) =>
                              atualizarRascunho(van, 'responsavelId', event.target.value)
                            }
                          >
                            <option value="">— sem responsável —</option>
                            {van.participanteIds.map((participanteId) => (
                              <option key={participanteId} value={participanteId}>
                                {rotuloDoParticipante(participanteId)}
                              </option>
                            ))}
                          </select>
                        </label>

                        <button
                          type="button"
                          onClick={() => salvarResponsavel(van)}
                          disabled={processando}
                        >
                          Salvar
                        </button>

                        <button
                          type="button"
                          className="perigo"
                          onClick={() => excluirVan(van)}
                          disabled={processando}
                        >
                          Remover van
                        </button>
                      </div>
                    </div>
                  );
                })
              ) : (
                <p>Nenhuma van nesta rota.</p>
              )}

              {alocacao?.spin && (
                <div className="bloco">
                  <h3>
                    Spin ({rota}) — {alocacao.spin.ocupacao}/{CAPACIDADE_SPIN}
                  </h3>

                  <ol>
                    {alocacao.spin.participanteIds.map((participanteId, posicao) => (
                      <li key={participanteId}>
                        {posicao + 1}. {rotuloDoParticipante(participanteId)}{' '}
                        {renderizarDestino(rota, participanteId, `spin:${alocacao.spin!.id}`)}
                      </li>
                    ))}
                  </ol>

                  <button
                    type="button"
                    className="perigo"
                    onClick={() => excluirSpin(alocacao.spin!.id)}
                    disabled={processando}
                  >
                    Remover spin
                  </button>
                </div>
              )}

              <h3>Não alocados</h3>

              {escalados.length === 0 && pendentes.length === 0 && (
                <p>Ninguém de fora.</p>
              )}

              {escalados.length > 0 && (
                <div className="bloco">
                  <h4>Confirmados sem vaga ({escalados.length})</h4>
                  <ul>
                    {escalados.map((participanteId) => (
                      <li key={participanteId}>
                        {rotuloDoParticipante(participanteId)} — escalado{' '}
                        {renderizarDestino(rota, participanteId, 'fora')}
                      </li>
                    ))}
                  </ul>

                  {[...escaladosPorGrupo.entries()].map(([grupoId, ids]) => (
                    <p key={grupoId}>
                      Mover grupo {grupoPorId.get(grupoId)?.nome ?? '(grupo removido)'} inteiro:{' '}
                      <select
                        value=""
                        disabled={processando}
                        onChange={(event) => mover(ids, event.target.value)}
                      >
                        <option value="">Mover para…</option>
                        {destinos(rota)
                          .filter((destino) => destino.value !== 'fora')
                          .map((destino) => (
                            <option key={destino.value} value={destino.value}>
                              {destino.label}
                            </option>
                          ))}
                      </select>
                    </p>
                  ))}
                </div>
              )}

              {pendentes.length > 0 && (
                <div className="bloco">
                  <h4>Pendentes de pagamento ({pendentes.length})</h4>
                  <ul>
                    {pendentes.map((participanteId) => (
                      <li key={participanteId}>
                        {rotuloDoParticipante(participanteId)} — sem pagamento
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
