import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import CampoBusca from '../components/CampoBusca';
import ModalCancelarParticipacao from '../components/ModalCancelarParticipacao';
import type { ParticipanteParaCancelar } from '../components/ModalCancelarParticipacao';
import { useJogoDaUrl } from '../hooks/useJogoDaUrl';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome, useOrdenacao } from '../hooks/useOrdenacao';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  api,
  apiErrorMessage,
  cancelarParticipacao,
  desmarcarPagamentos,
  marcarPagamentos,
  obterConvocados,
  usarCredito,
} from '../api/client';
import { plural } from '../lib/plural';
import type { Convocado, DesmarcarPagamento, Grupo, Jogo, Pagamento } from '../types';

type CampoPagamento = 'participante';

const CAMPOS_ORDENACAO: { valor: CampoPagamento; label: string }[] = [
  { valor: 'participante', label: 'Participante' },
];

const textosDoConvocado = (c: Convocado) => [c.nome];

export default function PagamentosPage() {
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [jogoId, setJogoId] = useState('');
  const [convocados, setConvocados] = useState<Convocado[]>([]);
  const [pagamentos, setPagamentos] = useState<Pagamento[]>([]);
  const [busca, setBusca] = useState('');
  const [aviso, setAviso] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [processando, setProcessando] = useState(false);
  const [paraCancelar, setParaCancelar] = useState<ParticipanteParaCancelar | null>(null);
  const sequencia = useRef(0);

  useJogoDaUrl(jogos, jogoId, setJogoId);

  const finalizado = jogos.find((jogo) => jogo.id === jogoId)?.finalizado === true;

  const carregarBase = useCallback(async () => {
    setCarregando(true);

    try {
      const [jogosRes, gruposRes] = await Promise.all([
        api.get<Jogo[]>('/api/jogos'),
        api.get<Grupo[]>('/api/grupos'),
      ]);

      setJogos(jogosRes.data);
      setGrupos(gruposRes.data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  const carregarJogo = useCallback(async (id: string) => {
    const atual = ++sequencia.current;

    if (!id) {
      setConvocados([]);
      setPagamentos([]);
      return;
    }

    try {
      const [convocadosData, pagamentosData] = await Promise.all([
        obterConvocados(id),
        api.get<Pagamento[]>(`/api/jogos/${id}/pagamentos`).then((response) => response.data),
      ]);

      if (atual === sequencia.current) {
        setConvocados(convocadosData);
        setPagamentos(pagamentosData);
        setErro('');
      }
    } catch (error) {
      if (atual === sequencia.current) {
        setErro(apiErrorMessage(error));
      }
    }
  }, []);

  useEffect(() => {
    void carregarBase();
  }, [carregarBase]);

  useEffect(() => {
    setAviso('');
    setBusca('');
    void carregarJogo(jogoId);
  }, [jogoId, carregarJogo]);

  function nomeDoGrupo(id: string | null): string {
    if (!id) {
      return '—';
    }

    return grupos.find((grupo) => grupo.id === id)?.nome ?? '—';
  }

  function pagamentoDe(participanteId: string): Pagamento | undefined {
    return pagamentos.find((pagamento) => pagamento.participanteId === participanteId);
  }

  function pagoDe(convocado: Convocado): boolean {
    return pagamentoDe(convocado.participanteId)?.pago ?? convocado.pago;
  }

  function pagoComCreditoDe(convocado: Convocado): boolean {
    return pagamentoDe(convocado.participanteId)?.pagoComCredito ?? convocado.pagoComCredito;
  }

  async function usarCreditoNaLinha(participanteId: string) {
    const atual = ++sequencia.current;
    setProcessando(true);

    try {
      const resultado = await usarCredito(jogoId, participanteId);

      if (atual === sequencia.current) {
        setErro('');
        await carregarJogo(jogoId);
        setAviso(`Crédito usado. Restam ${resultado.creditosDisponiveis} crédito(s).`);
      }
    } catch (error) {
      if (atual === sequencia.current) {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setProcessando(false);
    }
  }

  async function confirmarCancelamento(credito: boolean) {
    if (!paraCancelar) {
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      const resultado = await cancelarParticipacao(jogoId, paraCancelar.id, credito);
      setErro('');
      setParaCancelar(null);
      await carregarJogo(jogoId);
      setAviso(resultado.creditoGerado ? 'Crédito gerado.' : 'Participação cancelada.');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  async function marcar(participanteId: string) {
    const atual = ++sequencia.current;
    setProcessando(true);

    try {
      await api.post(`/api/jogos/${jogoId}/pagamentos/${participanteId}/marcar-pago`);

      if (atual === sequencia.current) {
        setAviso('');
        await carregarJogo(jogoId);
      }
    } catch (error) {
      if (atual === sequencia.current) {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setProcessando(false);
    }
  }

  async function desmarcar(participanteId: string) {
    const atual = ++sequencia.current;
    setProcessando(true);

    try {
      const { data } = await api.post<DesmarcarPagamento>(
        `/api/jogos/${jogoId}/pagamentos/${participanteId}/desmarcar-pago`,
      );

      if (atual !== sequencia.current) {
        return;
      }

      setAviso(
        data.reembolsoDevido
          ? 'Pagamento desmarcado: reembolso devido.'
          : 'Pagamento desmarcado: sem reembolso.',
      );
      await carregarJogo(jogoId);
    } catch (error) {
      if (atual === sequencia.current) {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setProcessando(false);
    }
  }

  async function marcarTodos() {
    if (!jogoId || processando || aMarcar.length === 0) {
      return;
    }

    if (!window.confirm(`Marcar os ${aMarcar.length} pagamentos visíveis?`)) {
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      const resultado = await marcarPagamentos(jogoId, { participanteIds: aMarcar });
      await carregarJogo(jogoId);
      setAviso(`${plural(resultado.marcados, 'pagamento marcado', 'pagamentos marcados')}.`);
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  async function desmarcarTodos() {
    if (!jogoId || processando || aDesmarcar.length === 0) {
      return;
    }

    if (!window.confirm(`Desmarcar os ${aDesmarcar.length} pagamentos visíveis?`)) {
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      const resultado = await desmarcarPagamentos(jogoId, { participanteIds: aDesmarcar });
      await carregarJogo(jogoId);
      setAviso(
        `${plural(resultado.desmarcados, 'pagamento desmarcado', 'pagamentos desmarcados')}: ${
          resultado.reembolsoDevido ? 'reembolso devido' : 'sem reembolso'
        }.`,
      );
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  const visiveis = useBusca(convocados, busca, textosDoConvocado);

  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Convocado, CampoPagamento>(
    visiveis,
    compararPorNome,
    'participante',
    compararPorNome,
  );

  const termo = busca.trim();

  const aMarcar = useMemo(
    () => visiveis.filter((c) => !pagoDe(c)).map((c) => c.participanteId),
    [visiveis, pagamentos, convocados],
  );

  const aDesmarcar = useMemo(
    () => visiveis.filter((c) => pagoDe(c)).map((c) => c.participanteId),
    [visiveis, pagamentos, convocados],
  );

  return (
    <section>
      <CabecalhoPagina titulo="Pagamentos" subtitulo="Marque quem já pagou entre os convocados." />

      {finalizado && <p className="aviso">Jogo finalizado. Não é possível alterar.</p>}

      {erro && <p className="erro">{erro}</p>}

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

        {jogoId && !carregando && convocados.length > 0 && (
          <div className="acoes">
            <button
              type="button"
              onClick={() => void marcarTodos()}
              disabled={processando || aMarcar.length === 0 || finalizado}
            >
              Marcar todos ({aMarcar.length})
            </button>
            <button
              type="button"
              onClick={() => void desmarcarTodos()}
              disabled={processando || aDesmarcar.length === 0 || finalizado}
            >
              Desmarcar todos ({aDesmarcar.length})
            </button>
          </div>
        )}
      </div>

      {aviso && <p className="aviso">{aviso}</p>}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : !jogoId ? (
        <p className="vazio">Selecione um jogo para ver os pagamentos.</p>
      ) : convocados.length === 0 ? (
        <p className="vazio">Nenhum participante convocado para este jogo.</p>
      ) : (
        <>
          <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por participante" />

          <SeletorOrdenacao
            campos={CAMPOS_ORDENACAO}
            campoAtivo={campo}
            direcao={direcao}
            onOrdenar={ordenarPor}
          />

          <TabelaRolavel>
            <thead>
              <tr>
                <CabecalhoOrdenavel
                  label="Participante"
                  campo="participante"
                  campoAtivo={campo}
                  direcao={direcao}
                  onOrdenar={ordenarPor}
                />
                <th>Rota</th>
                <th>Grupo</th>
                <th>Status</th>
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {ordenados.length === 0 && (
                <tr>
                  <td colSpan={5} className="vazio">{`Nenhum resultado para "${termo}".`}</td>
                </tr>
              )}

              {ordenados.map((convocado) => {
                const pago = pagoDe(convocado);
                const pagoComCredito = pagoComCreditoDe(convocado);

                return (
                  <tr key={convocado.participanteId}>
                    <td data-label="Participante">{convocado.nome}</td>
                    <td data-label="Rota">{convocado.rota}</td>
                    <td data-label="Grupo">{nomeDoGrupo(convocado.grupoId)}</td>
                    <td data-label="Status">
                      <span className={pago ? 'selo selo-pago' : 'selo selo-nao-pago'}>
                        {pagoComCredito ? 'Pago (crédito)' : pago ? 'Pago' : 'Não pago'}
                      </span>
                    </td>
                    <td className="td-acoes">
                      <div className="acoes">
                        {!pago && convocado.creditosDisponiveis > 0 && (
                          <button
                            type="button"
                            disabled={processando || finalizado}
                            onClick={() => void usarCreditoNaLinha(convocado.participanteId)}
                          >
                            Usar crédito
                          </button>
                        )}
                        {pago ? (
                          <button
                            type="button"
                            disabled={processando || finalizado}
                            onClick={() => void desmarcar(convocado.participanteId)}
                          >
                            Desmarcar
                          </button>
                        ) : (
                          <button
                            type="button"
                            disabled={processando || finalizado}
                            onClick={() => void marcar(convocado.participanteId)}
                          >
                            Marcar pago
                          </button>
                        )}
                        <button
                          type="button"
                          disabled={processando || finalizado}
                          onClick={() =>
                            setParaCancelar({
                              id: convocado.participanteId,
                              nome: convocado.nome,
                              pago,
                            })
                          }
                        >
                          Cancelar
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </TabelaRolavel>
        </>
      )}

      <ModalCancelarParticipacao
        jogoId={jogoId || null}
        participante={paraCancelar}
        onFechar={() => setParaCancelar(null)}
        onConfirmar={(credito) => void confirmarCancelamento(credito)}
      />
    </section>
  );
}
