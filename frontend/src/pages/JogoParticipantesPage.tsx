import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import TabelaRolavel from '../components/TabelaRolavel';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import CampoBusca from '../components/CampoBusca';
import ModalCancelarParticipacao from '../components/ModalCancelarParticipacao';
import type { ParticipanteParaCancelar } from '../components/ModalCancelarParticipacao';
import {
  api,
  apiErrorMessage,
  cancelarParticipacao,
  convocarParticipantes,
  desconvocarParticipante,
  obterConvocados,
  removerParticipantes,
  usarCredito,
} from '../api/client';
import { contarConvocadosPorGrupo } from '../lib/convocacao';
import { plural } from '../lib/plural';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome, useOrdenacao } from '../hooks/useOrdenacao';
import {
  CAMPOS_ORDENACAO_PARTICIPANTE,
  criarComparadorParticipante,
} from '../lib/ordenacaoParticipante';
import type { CampoParticipante } from '../lib/ordenacaoParticipante';
import type { Convocado, Grupo, Jogo, Participante } from '../types';

const textosDoParticipante = (p: Participante) => [p.nome];

export default function JogoParticipantesPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [jogo, setJogo] = useState<Jogo | null>(null);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [convocados, setConvocados] = useState<Convocado[]>([]);
  const [busca, setBusca] = useState('');
  const [aviso, setAviso] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [processando, setProcessando] = useState(false);
  const [paraCancelar, setParaCancelar] = useState<ParticipanteParaCancelar | null>(null);
  const [naoEncontrado, setNaoEncontrado] = useState(false);
  const finalizado = jogo?.finalizado === true;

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

  const visiveis = useBusca(participantes, busca, textosDoParticipante);
  const comparar = useMemo(() => criarComparadorParticipante(grupoPorId), [grupoPorId]);

  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Participante, CampoParticipante>(
    visiveis,
    comparar,
    'nome',
    compararPorNome,
  );

  const termo = busca.trim();

  const aMarcar = useMemo(
    () => visiveis.filter((p) => !convocadoPorId.has(p.id)).map((p) => p.id),
    [visiveis, convocadoPorId],
  );

  const aDesmarcar = useMemo(
    () => visiveis.filter((p) => convocadoPorId.has(p.id)).map((p) => p.id),
    [visiveis, convocadoPorId],
  );

  const pagosVisiveis = useMemo(
    () => visiveis.filter((p) => convocadoPorId.get(p.id)?.pago === true).length,
    [visiveis, convocadoPorId],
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

    const convocado = convocadoPorId.get(participante.id);

    if (convocado?.pago) {
      setParaCancelar({ id: participante.id, nome: participante.nome, pago: true });
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      if (convocado) {
        await desconvocarParticipante(id, participante.id);
      } else {
        const lista = await convocarParticipantes(id, { participanteIds: [participante.id] });
        const novo = lista.find((item) => item.participanteId === participante.id);

        if (
          novo &&
          novo.creditosDisponiveis > 0 &&
          window.confirm(`${participante.nome} tem ${novo.creditosDisponiveis} crédito(s). Usar neste jogo?`)
        ) {
          await usarCredito(id, participante.id);
        }
      }

      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  async function confirmarCancelamento(credito: boolean) {
    if (!id || !paraCancelar) {
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      const resultado = await cancelarParticipacao(id, paraCancelar.id, credito);
      setErro('');
      setParaCancelar(null);
      await carregar();
      setAviso(resultado.creditoGerado ? 'Crédito gerado.' : 'Participação cancelada.');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  async function marcarTodos() {
    if (!id || processando || aMarcar.length === 0) {
      return;
    }

    if (!window.confirm(`Convocar os ${aMarcar.length} participantes visíveis?`)) {
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      await convocarParticipantes(id, { participanteIds: aMarcar });
      await carregar();
      setAviso(`${plural(aMarcar.length, 'participante convocado', 'participantes convocados')}.`);
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  async function desmarcarTodos() {
    if (!id || processando || aDesmarcar.length === 0) {
      return;
    }

    const pergunta =
      pagosVisiveis > 0
        ? `Desconvocar os ${aDesmarcar.length} participantes visíveis? ${plural(
            pagosVisiveis,
            'já pagou e será mantido',
            'já pagaram e serão mantidos',
          )}.`
        : `Desconvocar os ${aDesmarcar.length} participantes visíveis?`;

    if (!window.confirm(pergunta)) {
      return;
    }

    setAviso('');
    setProcessando(true);

    try {
      const resultado = await removerParticipantes(id, { participanteIds: aDesmarcar });
      await carregar();

      let texto = `${plural(
        resultado.removidos,
        'participante desconvocado',
        'participantes desconvocados',
      )}.`;

      if (resultado.mantidosPorPago > 0) {
        texto += ` ${plural(resultado.mantidosPorPago, 'mantido', 'mantidos')} porque já ${
          resultado.mantidosPorPago === 1 ? 'pagou' : 'pagaram'
        }.`;
      }

      setAviso(texto);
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

      {finalizado && <p className="aviso">Jogo finalizado. Não é possível alterar.</p>}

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
      </div>

      {aviso && <p className="aviso">{aviso}</p>}

      <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

      <SeletorOrdenacao
        campos={CAMPOS_ORDENACAO_PARTICIPANTE}
        campoAtivo={campo}
        direcao={direcao}
        onOrdenar={ordenarPor}
      />

      <TabelaRolavel>
        <thead>
          <tr>
            <th>Vai</th>
            <CabecalhoOrdenavel
              label="Nome"
              campo="nome"
              campoAtivo={campo}
              direcao={direcao}
              onOrdenar={ordenarPor}
            />
            <CabecalhoOrdenavel
              label="Rota"
              campo="rota"
              campoAtivo={campo}
              direcao={direcao}
              onOrdenar={ordenarPor}
            />
            <CabecalhoOrdenavel
              label="Grupo"
              campo="grupo"
              campoAtivo={campo}
              direcao={direcao}
              onOrdenar={ordenarPor}
            />
            <th>Pago</th>
          </tr>
        </thead>
        <tbody>
          {ordenados.length === 0 && (
            <tr>
              <td colSpan={5} className="vazio">
                {participantes.length === 0
                  ? 'Nenhum participante cadastrado.'
                  : `Nenhum resultado para "${termo}".`}
              </td>
            </tr>
          )}

          {ordenados.map((participante) => {
            const convocado = convocadoPorId.get(participante.id);
            const selo = parcial(participante.grupoId);

            return (
              <tr key={participante.id}>
                <td data-label="Vai">
                  <label className="toque-44">
                    <input
                      type="checkbox"
                      checked={convocado !== undefined}
                      disabled={processando || finalizado}
                      onChange={() => void alternar(participante)}
                      aria-label={`Convocar ${participante.nome}`}
                    />
                  </label>
                </td>
                <td data-label="Nome">
                  {participante.nome}
                  {convocado && convocado.creditosDisponiveis > 0 && (
                    <span className="selo selo-parcial">Crédito</span>
                  )}
                </td>
                <td data-label="Rota">{participante.rota}</td>
                <td data-label="Grupo">
                  {nomeDoGrupo(participante.grupoId)}
                  {selo && <span className="selo selo-parcial">{selo}</span>}
                </td>
                <td data-label="Pago">
                  <span className={convocado?.pago ? 'selo selo-pago' : 'selo selo-nao-pago'}>
                    {convocado?.pagoComCredito ? 'Crédito' : convocado?.pago ? 'Sim' : 'Não'}
                  </span>
                </td>
              </tr>
            );
          })}
        </tbody>
      </TabelaRolavel>

      <ModalCancelarParticipacao
        jogoId={id ?? null}
        participante={paraCancelar}
        onFechar={() => setParaCancelar(null)}
        onConfirmar={(credito) => void confirmarCancelamento(credito)}
      />
    </section>
  );
}
