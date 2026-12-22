import CabecalhoPagina from '../components/CabecalhoPagina';
import ChatBiriba from '../components/ChatBiriba';
import { useJogoDaUrl } from '../hooks/useJogoDaUrl';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import axios from 'axios';
import {
  DndContext,
  KeyboardSensor,
  MouseSensor,
  TouchSensor,
  pointerWithin,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
} from '@dnd-kit/core';
import type { DragEndEvent, DragStartEvent } from '@dnd-kit/core';
import {
  alocarJogo,
  api,
  apiErrorMessage,
  criarSpin,
  criarVan,
  definirResponsavelVan,
  moverParticipantes,
  obterAlocacao,
  obterConvocados,
  obterResumo,
  removerSpin,
  removerVan,
} from '../api/client';
import { contarConvocadosPorGrupo } from '../lib/convocacao';
import type {
  Alocacao,
  Convocado,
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

interface DestinoData {
  rota: Rota;
  tipo: 'fora' | 'van' | 'spin';
  ocupacao: number;
  capacidade: number;
}

interface ArrastoAtivo {
  participanteId: string;
  rota: Rota;
  containerId: string;
}

interface OrigemData {
  rota: Rota;
  containerId: string;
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

function PessoaArrastavel({
  id,
  nome,
  rota,
  containerId,
  disabled,
  children,
}: {
  id: string;
  nome: string;
  rota: Rota;
  containerId: string;
  disabled: boolean;
  children: ReactNode;
}) {
  const { attributes, listeners, setNodeRef, transform, isDragging } = useDraggable({
    id,
    disabled,
    data: { rota, containerId } satisfies OrigemData,
  });

  const style = transform
    ? { transform: `translate3d(${transform.x}px, ${transform.y}px, 0)`, zIndex: 5 }
    : undefined;

  const classes = ['pessoa'];

  if (isDragging) {
    classes.push('arrastando');
  }

  if (disabled) {
    classes.push('bloqueada');
  }

  return (
    <li ref={setNodeRef} style={style} className={classes.join(' ')} {...listeners} {...attributes}>
      <span className="pessoa-nome">{nome}</span>
      {children}
    </li>
  );
}

function Coluna({
  id,
  dados,
  arrasto,
  disabled,
  children,
}: {
  id: string;
  dados: DestinoData;
  arrasto: ArrastoAtivo | null;
  disabled: boolean;
  children: ReactNode;
}) {
  const { setNodeRef, isOver } = useDroppable({ id, data: dados, disabled });
  const ehOrigem = arrasto?.containerId === id;
  const mesmaRota = arrasto !== null && arrasto.rota === dados.rota;
  // Van/spin aceitam pessoa de outra rota (movimento manual); "Não alocados" é da rota da pessoa.
  const valido =
    arrasto !== null &&
    !ehOrigem &&
    (dados.tipo === 'fora' ? mesmaRota : dados.ocupacao < dados.capacidade);

  const classes = ['coluna'];

  if (arrasto && !ehOrigem) {
    classes.push(valido ? 'alvo-disponivel' : 'alvo-bloqueado');
  }

  if (arrasto && isOver && valido) {
    classes.push('alvo-valido');
  }

  if (arrasto && isOver && !valido) {
    classes.push('alvo-invalido');
  }

  return (
    <div ref={setNodeRef} className={classes.join(' ')}>
      {children}
    </div>
  );
}

export default function AlocacaoPage() {
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [jogoId, setJogoId] = useState('');
  const [alocacoes, setAlocacoes] = useState<Alocacao[]>([]);
  const [resumo, setResumo] = useState<RotaResumo[]>([]);
  const [convocados, setConvocados] = useState<Convocado[]>([]);
  const [rascunhos, setRascunhos] = useState<Record<string, RascunhoVan>>({});
  const [arrasto, setArrasto] = useState<ArrastoAtivo | null>(null);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [processando, setProcessando] = useState(false);
  const [rotaAcao, setRotaAcao] = useState<Rota>('Quitandinha');
  const sequencia = useRef(0);

  useJogoDaUrl(jogos, jogoId, setJogoId);

  const finalizado = jogos.find((jogo) => jogo.id === jogoId)?.finalizado === true;

  const sensors = useSensors(
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    useSensor(TouchSensor, { activationConstraint: { delay: 250, tolerance: 10 } }),
    useSensor(KeyboardSensor),
  );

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
      setConvocados([]);
      setRascunhos({});
      return;
    }

    try {
      const [alocacoesData, resumoData, convocadosData] = await Promise.all([
        obterAlocacao(id),
        obterResumo(id),
        obterConvocados(id),
      ]);

      if (atual !== sequencia.current) {
        return;
      }

      setAlocacoes(alocacoesData);
      setResumo(resumoData);
      setConvocados(convocadosData);
      setRascunhos(montarRascunhos(alocacoesData));
      setErro('');
    } catch (error) {
      if (atual !== sequencia.current) {
        return;
      }

      if (axios.isAxiosError(error) && error.response?.status === 404) {
        setAlocacoes([]);
        setResumo([]);
        setConvocados([]);
        setRascunhos({});
        setErro('');
      } else {
        setAlocacoes([]);
        setResumo([]);
        setConvocados([]);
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

  // FR-003: grupos com convocação parcial aparecem como aviso na rota.
  const gruposParciais = useMemo(() => {
    const convocadosPorGrupo = contarConvocadosPorGrupo(convocados);

    return grupos
      .map((grupo) => ({
        id: grupo.id,
        rota: grupo.rota,
        nome: grupo.nome,
        convocados: convocadosPorGrupo.get(grupo.id) ?? 0,
        total: grupo.participantes.length,
      }))
      .filter((grupo) => grupo.convocados > 0 && grupo.convocados < grupo.total);
  }, [grupos, convocados]);

  const rotasComDados = useMemo(
    () =>
      ROTAS.filter(
        (rota) =>
          resumo.some((item) => item.rota === rota) ||
          alocacoes.some((item) => item.rota === rota),
      ),
    [alocacoes, resumo],
  );

  function rotuloDoParticipante(id: string): string {
    const participante = participantePorId.get(id);
    const grupo = participante?.grupoId ? grupoPorId.get(participante.grupoId) : undefined;

    if (!participante) {
      return '(participante removido)';
    }

    return grupo ? `${participante.nome} (${grupo.nome})` : participante.nome;
  }

  function rotaDoParticipante(id: string): Rota | null {
    return participantePorId.get(id)?.rota ?? null;
  }

  function alocacaoDaRota(rota: Rota): Alocacao | undefined {
    return alocacoes.find((alocacao) => alocacao.rota === rota);
  }

  function resumoDaRota(rota: Rota): RotaResumo | undefined {
    return resumo.find((item) => item.rota === rota);
  }

  function destinos(rota: Rota): { value: string; label: string }[] {
    const alocacao = alocacaoDaRota(rota);
    const opcoes = [{ value: 'fora', label: 'Não alocado' }];

    alocacao?.vans.forEach((van, indice) => {
      opcoes.push({ value: `van:${van.id}`, label: `Van ${indice + 1}` });
    });

    if (alocacao?.spin) {
      opcoes.push({ value: `spin:${alocacao.spin.id}`, label: 'Spin' });
    }

    // Manual: vans e spins da outra rota também são destinos válidos (a automática é por rota).
    for (const outra of alocacoes.filter((item) => item.rota !== rota)) {
      outra.vans.forEach((van, indice) => {
        opcoes.push({ value: `van:${van.id}`, label: `Van ${indice + 1} (${outra.rota})` });
      });

      if (outra.spin) {
        opcoes.push({ value: `spin:${outra.spin.id}`, label: `Spin (${outra.rota})` });
      }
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

  function moverPara(
    participanteIds: string[],
    tipo: 'fora' | 'van' | 'spin',
    destinoId: string | null,
  ) {
    if (participanteIds.length === 0) {
      return;
    }

    setErro('');

    void executar(() =>
      moverParticipantes(jogoId, {
        participanteIds,
        destino: tipo === 'fora' ? 'Fora' : tipo === 'spin' ? 'Spin' : 'Van',
        destinoId,
      }),
    );
  }

  function moverPorSeletor(participanteIds: string[], valor: string) {
    if (!valor) {
      return;
    }

    const [tipo, destinoId] = valor.split(':');

    moverPara(
      participanteIds,
      tipo === 'spin' ? 'spin' : tipo === 'van' ? 'van' : 'fora',
      destinoId ?? null,
    );
  }

  function aoIniciarArrasto(event: DragStartEvent) {
    const dados = event.active.data.current as OrigemData | undefined;

    if (!dados) {
      return;
    }

    setArrasto({
      participanteId: String(event.active.id),
      rota: dados.rota,
      containerId: dados.containerId,
    });
    setErro('');
  }

  function aoTerminarArrasto(event: DragEndEvent) {
    const ativo = event.active.data.current as OrigemData | undefined;
    setArrasto(null);

    if (finalizado) {
      return;
    }

    if (!ativo || !event.over) {
      return;
    }

    if (event.over.id === ativo.containerId) {
      return;
    }

    const destino = event.over.data.current as DestinoData | undefined;

    if (!destino) {
      return;
    }

    if (destino.tipo === 'fora' && destino.rota !== ativo.rota) {
      setErro('Não alocados é apenas da rota do participante.');
      return;
    }

    if (destino.tipo !== 'fora' && destino.ocupacao >= destino.capacidade) {
      setErro(
        destino.tipo === 'van'
          ? `Van lotada: capacidade ${CAPACIDADE_VAN}.`
          : `Spin lotada: capacidade ${CAPACIDADE_SPIN}.`,
      );
      return;
    }

    const destinoId = destino.tipo === 'fora' ? null : (String(event.over.id).split(':')[1] ?? null);

    moverPara([String(event.active.id)], destino.tipo, destinoId);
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

  return (
    <div className="alocacao-layout">
      <section className="alocacao-conteudo">
        <CabecalhoPagina titulo="Alocação" subtitulo="Distribua os convocados em vans e spins." />

        {erro && <p className="erro">{erro}</p>}

        {finalizado && <p className="aviso">Jogo finalizado. Não é possível alterar.</p>}

        <div className="formulario">
          <label>
            Jogo
            <select value={jogoId} onChange={(event) => setJogoId(event.target.value)}>
              <option value="">Selecione…</option>
              {jogos.map((jogo) => (
                <option key={jogo.id} value={jogo.id}>
                  {jogo.competicaoCodigo} — {jogo.adversarioNome}
                </option>
              ))}
            </select>
          </label>

          <button type="button" onClick={alocar} disabled={!jogoId || processando || finalizado}>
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

          <button type="button" onClick={adicionarVan} disabled={!jogoId || processando || finalizado}>
            Nova van
          </button>

          <button type="button" onClick={adicionarSpin} disabled={!jogoId || processando || finalizado}>
            Nova spin
          </button>
        </div>

        {carregando ? (
          <p className="carregando">Carregando…</p>
        ) : !jogoId ? (
          <p className="vazio">Selecione um jogo para alocar.</p>
        ) : rotasComDados.length === 0 ? (
          <p className="vazio">
            Nenhuma alocação e nenhum participante. Cadastre participantes ou clique em &quot;Alocar&quot;.
          </p>
        ) : (
          <DndContext
            sensors={sensors}
            collisionDetection={pointerWithin}
            onDragStart={aoIniciarArrasto}
            onDragEnd={aoTerminarArrasto}
            onDragCancel={() => setArrasto(null)}
          >
            {rotasComDados.map((rota) => {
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
                      <p className={dadosRota.vanPossivel ? 'aviso' : 'erro'}>
                        {dadosRota.mensagem}
                      </p>
                      <p>
                        Confirmados {dadosRota.confirmados} · Pendentes {dadosRota.pendentes} ·
                        Faltam {dadosRota.faltamParaVan} para van
                      </p>
                    </>
                  ) : (
                    <p>Sem participantes nesta rota.</p>
                  )}

                  {gruposParciais
                    .filter((grupo) => grupo.rota === rota)
                    .map((grupo) => (
                      <p key={grupo.id} className="aviso">
                        Grupo {grupo.nome} tem {grupo.convocados} de {grupo.total} convocados
                      </p>
                    ))}

                  {!alocacao ? (
                    <p className="vazio">
                      Nenhuma van ou spin nesta rota. Clique em &quot;Alocar&quot; ou crie uma van/spin.
                    </p>
                  ) : (
                    <>
                      {alocacao.vans.length === 0 && !alocacao.spin && (
                        <p className="vazio">Nenhuma van ou spin nesta rota.</p>
                      )}
                      <div className="quadro">
                      {alocacao.vans.map((van, indice) => {
                        const rascunho = rascunhos[van.id] ?? {
                          motorista: van.motorista,
                          responsavelId:
                            van.responsavelId === SEM_RESPONSAVEL ? '' : van.responsavelId,
                        };

                        return (
                          <Coluna
                            key={van.id}
                            id={`van:${van.id}`}
                            dados={{
                              rota,
                              tipo: 'van',
                              ocupacao: van.ocupacao,
                              capacidade: CAPACIDADE_VAN,
                            }}
                            arrasto={arrasto}
                          disabled={finalizado}
                          >
                            <h4>
                              Van {indice + 1} · {van.ocupacao}/{CAPACIDADE_VAN}
                            </h4>

                            {van.participanteIds.length === 0 ? (
                              <p className="vazio">Arraste pessoas para cá.</p>
                            ) : (
                              <ul className="lista-pessoas">
                                {van.participanteIds.map((participanteId) => {
                                  const origem = rotaDoParticipante(participanteId);

                                  return (
                                    <PessoaArrastavel
                                      key={participanteId}
                                      id={participanteId}
                                      nome={rotuloDoParticipante(participanteId)}
                                      rota={origem ?? rota}
                                      containerId={`van:${van.id}`}
                                      disabled={processando || finalizado}
                                    >
                                      {origem && origem !== rota && (
                                        <span className="selo selo-rota">{origem}</span>
                                      )}
                                      {participanteId === van.responsavelId && (
                                        <span className="marca resp">Resp</span>
                                      )}
                                    </PessoaArrastavel>
                                  );
                                })}
                              </ul>
                            )}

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

                            <div className="acoes">
                              <button
                                type="button"
                                onClick={() => salvarResponsavel(van)}
                                disabled={processando || finalizado}
                              >
                                Salvar
                              </button>

                              <button
                                type="button"
                                className="perigo"
                                onClick={() => excluirVan(van)}
                                disabled={processando || finalizado}
                              >
                                Remover van
                              </button>
                            </div>
                          </Coluna>
                        );
                      })}

                      {alocacao.spin && (
                        <Coluna
                          id={`spin:${alocacao.spin.id}`}
                          dados={{
                            rota,
                            tipo: 'spin',
                            ocupacao: alocacao.spin.ocupacao,
                            capacidade: CAPACIDADE_SPIN,
                          }}
                          arrasto={arrasto}
                        disabled={finalizado}
                        >
                          <h4>
                            Spin · {alocacao.spin.ocupacao}/{CAPACIDADE_SPIN}
                          </h4>

                          {alocacao.spin.participanteIds.length === 0 ? (
                            <p className="vazio">Arraste pessoas para cá.</p>
                          ) : (
                            <ul className="lista-pessoas">
                              {alocacao.spin.participanteIds.map((participanteId) => {
                                const origem = rotaDoParticipante(participanteId);

                                return (
                                  <PessoaArrastavel
                                    key={participanteId}
                                    id={participanteId}
                                    nome={rotuloDoParticipante(participanteId)}
                                    rota={origem ?? rota}
                                    containerId={`spin:${alocacao.spin!.id}`}
                                    disabled={processando || finalizado}
                                  >
                                    {origem && origem !== rota && (
                                      <span className="selo selo-rota">{origem}</span>
                                    )}
                                  </PessoaArrastavel>
                                );
                              })}
                            </ul>
                          )}

                          <div className="acoes">
                            <button
                              type="button"
                              className="perigo"
                              onClick={() => excluirSpin(alocacao.spin!.id)}
                              disabled={processando || finalizado}
                            >
                              Remover spin
                            </button>
                          </div>
                        </Coluna>
                      )}

                      <Coluna
                        id={`fora:${rota}`}
                        dados={{ rota, tipo: 'fora', ocupacao: 0, capacidade: 0 }}
                        arrasto={arrasto}
                      disabled={finalizado}
                      >
                        <h4>Não alocados</h4>

                        {escalados.length === 0 && pendentes.length === 0 && (
                          <p className="vazio">Ninguém de fora.</p>
                        )}

                        {escalados.length > 0 && (
                          <>
                            <p className="vazio">Em espera ({escalados.length})</p>
                            <ul className="lista-pessoas">
                              {escalados.map((participanteId) => (
                                <PessoaArrastavel
                                  key={participanteId}
                                  id={participanteId}
                                  nome={rotuloDoParticipante(participanteId)}
                                  rota={rota}
                                  containerId={`fora:${rota}`}
                                  disabled={processando || finalizado}
                                >
                                  <span className="marca">em espera</span>
                                </PessoaArrastavel>
                              ))}
                            </ul>

                            {[...escaladosPorGrupo.entries()].map(([grupoId, ids]) => (
                              <label key={grupoId}>
                                Grupo {grupoPorId.get(grupoId)?.nome ?? '(removido)'}
                                <select
                                  value=""
                                  disabled={processando || finalizado}
                                  onChange={(event) => {
                                    moverPorSeletor(ids, event.target.value);
                                  }}
                                >
                                  <option value="">Mover grupo inteiro…</option>
                                  {destinos(rota)
                                    .filter((destino) => destino.value !== 'fora')
                                    .map((destino) => (
                                      <option key={destino.value} value={destino.value}>
                                        {destino.label}
                                      </option>
                                    ))}
                                </select>
                              </label>
                            ))}
                          </>
                        )}

                        {pendentes.length > 0 && (
                          <>
                            <p className="vazio">Sem pagamento ({pendentes.length})</p>
                            <ul className="lista-pessoas">
                              {pendentes.map((participanteId) => (
                                <li key={participanteId} className="pessoa bloqueada">
                                  {rotuloDoParticipante(participanteId)}
                                  <span className="marca">sem pagamento</span>
                                </li>
                              ))}
                            </ul>
                          </>
                        )}
                      </Coluna>
                      </div>
                    </>
                  )}
                </article>
              );
            })}
          </DndContext>
        )}
      </section>

      <ChatBiriba
        jogoId={jogoId}
        alocacoes={alocacoes}
        participantes={participantes}
        onRecarregar={recarregar}
      />
    </div>
  );
}
