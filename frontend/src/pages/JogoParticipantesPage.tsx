import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import TabelaRolavel from '../components/TabelaRolavel';
import {
  api,
  apiErrorMessage,
  convocarParticipantes,
  desconvocarParticipante,
  obterConvocados,
} from '../api/client';
import { contarConvocadosPorGrupo } from '../lib/convocacao';
import type { Convocado, Grupo, Jogo, Participante } from '../types';

export default function JogoParticipantesPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [jogo, setJogo] = useState<Jogo | null>(null);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [convocados, setConvocados] = useState<Convocado[]>([]);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [processando, setProcessando] = useState(false);
  const [naoEncontrado, setNaoEncontrado] = useState(false);

  const carregar = useCallback(async () => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    setCarregando(true);

    try {
      const [jogoRes, participantesRes, gruposRes, convocadosRes] = await Promise.all([
        api.get<Jogo>(`/api/jogos/${id}`),
        api.get<Participante[]>('/api/participantes'),
        api.get<Grupo[]>('/api/grupos'),
        obterConvocados(id),
      ]);

      setJogo(jogoRes.data);
      setParticipantes(participantesRes.data);
      setGrupos(gruposRes.data);
      setConvocados(convocadosRes);
      setErro('');
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 404) {
        setNaoEncontrado(true);
      } else {
        setErro(apiErrorMessage(error));
      }
    } finally {
      setCarregando(false);
    }
  }, [id]);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  const convocadoPorId = useMemo(
    () => new Map(convocados.map((convocado) => [convocado.participanteId, convocado])),
    [convocados],
  );

  const grupoPorId = useMemo(
    () => new Map(grupos.map((grupo) => [grupo.id, grupo])),
    [grupos],
  );

  const contagemPorGrupo = useMemo(
    () => contarConvocadosPorGrupo(convocados),
    [convocados],
  );

  function nomeDoGrupo(idGrupo: string | null): string {
    if (!idGrupo) {
      return '—';
    }

    return grupoPorId.get(idGrupo)?.nome ?? '—';
  }

  function parcial(idGrupo: string | null): string | null {
    if (!idGrupo) {
      return null;
    }

    const grupo = grupoPorId.get(idGrupo);
    const total = grupo?.participantes.length ?? 0;
    const marcados = contagemPorGrupo.get(idGrupo) ?? 0;

    if (total === 0 || marcados === 0 || marcados === total) {
      return null;
    }

    return `Parcial (${marcados}/${total})`;
  }

  async function alternar(participante: Participante) {
    if (!id) {
      return;
    }

    setProcessando(true);

    try {
      if (convocadoPorId.has(participante.id)) {
        await desconvocarParticipante(id, participante.id);
      } else {
        await convocarParticipantes(id, { participanteIds: [participante.id] });
      }

      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Participantes do jogo</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/jogos')}>
          Voltar
        </button>
      </section>
    );
  }

  if (carregando) {
    return (
      <section>
        <h1>Participantes do jogo</h1>
        <p className="carregando">Carregando…</p>
      </section>
    );
  }

  return (
    <section>
      <h1>Participantes do jogo</h1>

      {erro && <p className="erro">{erro}</p>}

      <div className="formulario">
        <p>
          <strong>
            {jogo?.competicaoCodigo} — {jogo?.adversarioNome}
          </strong>
        </p>
        <p>{convocados.length} convocados</p>
        <button type="button" onClick={() => navigate('/jogos')}>
          Voltar
        </button>
      </div>

      <TabelaRolavel>
        <thead>
          <tr>
            <th>Vai</th>
            <th>Nome</th>
            <th>Rota</th>
            <th>Grupo</th>
            <th>Pago</th>
          </tr>
        </thead>
        <tbody>
          {participantes.length === 0 && (
            <tr>
              <td colSpan={5} className="vazio">Nenhum participante cadastrado.</td>
            </tr>
          )}

          {participantes.map((participante) => {
            const convocado = convocadoPorId.get(participante.id);
            const selo = parcial(participante.grupoId);

            return (
              <tr key={participante.id}>
                <td data-label="Vai">
                  <label className="toque-44">
                    <input
                      type="checkbox"
                      checked={convocado !== undefined}
                      disabled={processando}
                      onChange={() => void alternar(participante)}
                      aria-label={`Convocar ${participante.nome}`}
                    />
                  </label>
                </td>
                <td data-label="Nome">{participante.nome}</td>
                <td data-label="Rota">{participante.rota}</td>
                <td data-label="Grupo">
                  {nomeDoGrupo(participante.grupoId)}
                  {selo && <span className="selo selo-parcial">{selo}</span>}
                </td>
                <td data-label="Pago"><span className={convocado?.pago ? 'selo selo-pago' : 'selo selo-nao-pago'}>{convocado?.pago ? 'Sim' : 'Não'}</span></td>
              </tr>
            );
          })}
        </tbody>
      </TabelaRolavel>
    </section>
  );
}
