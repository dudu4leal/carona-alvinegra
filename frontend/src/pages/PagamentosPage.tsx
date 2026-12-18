import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { useJogoDaUrl } from '../hooks/useJogoDaUrl';
import { useCallback, useEffect, useRef, useState } from 'react';
import { api, apiErrorMessage, obterConvocados } from '../api/client';
import type { Convocado, DesmarcarPagamento, Grupo, Jogo, Pagamento } from '../types';

export default function PagamentosPage() {
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [jogoId, setJogoId] = useState('');
  const [convocados, setConvocados] = useState<Convocado[]>([]);
  const [pagamentos, setPagamentos] = useState<Pagamento[]>([]);
  const [aviso, setAviso] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [processando, setProcessando] = useState(false);
  const sequencia = useRef(0);

  useJogoDaUrl(jogos, jogoId, setJogoId);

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

  return (
    <section>
      <CabecalhoPagina titulo="Pagamentos" subtitulo="Marque quem já pagou entre os convocados." />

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
      </div>

      {aviso && <p className="aviso">{aviso}</p>}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : !jogoId ? (
        <p className="vazio">Selecione um jogo para ver os pagamentos.</p>
      ) : convocados.length === 0 ? (
        <p className="vazio">Nenhum participante convocado para este jogo.</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr>
              <th>Participante</th>
              <th>Rota</th>
              <th>Grupo</th>
              <th>Status</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {convocados.map((convocado) => {
              const pago = pagamentoDe(convocado.participanteId)?.pago ?? convocado.pago;

              return (
                <tr key={convocado.participanteId}>
                  <td data-label="Participante">{convocado.nome}</td>
                  <td data-label="Rota">{convocado.rota}</td>
                  <td data-label="Grupo">{nomeDoGrupo(convocado.grupoId)}</td>
                  <td data-label="Status"><span className={pago ? 'selo selo-pago' : 'selo selo-nao-pago'}>{pago ? 'Pago' : 'Não pago'}</span></td>
                  <td className="td-acoes">
                    <div className="acoes">
                      {pago ? (
                        <button
                          type="button"
                          disabled={processando}
                          onClick={() => void desmarcar(convocado.participanteId)}
                        >
                          Desmarcar
                        </button>
                      ) : (
                        <button
                          type="button"
                          disabled={processando}
                          onClick={() => void marcar(convocado.participanteId)}
                        >
                          Marcar pago
                        </button>
                      )}
                    </div>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </TabelaRolavel>
      )}
    </section>
  );
}
