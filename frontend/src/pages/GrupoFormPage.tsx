import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import CampoBusca from '../components/CampoBusca';
import TabelaRolavel from '../components/TabelaRolavel';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome } from '../hooks/useOrdenacao';
import type { Grupo, GrupoRequest, Participante, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];
const CAPACIDADE_GRUPO = 15; // Grupo.CapacidadeMaxima
const textosDoParticipante = (p: Participante) => [p.nome];

export default function GrupoFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [grupo, setGrupo] = useState<Grupo | null>(null);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [nome, setNome] = useState('');
  const [rota, setRota] = useState<Rota>('Quitandinha');
  const [buscaGrupo, setBuscaGrupo] = useState('');
  const [buscaCandidatos, setBuscaCandidatos] = useState('');
  const [processando, setProcessando] = useState(false);
  const [aviso, setAviso] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);

  const carregar = useCallback(async () => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    setCarregando(true);

    try {
      const [grupoRes, participantesRes] = await Promise.all([
        api.get<Grupo>(`/api/grupos/${id}`),
        api.get<Participante[]>('/api/participantes'),
      ]);

      setGrupo(grupoRes.data);
      setParticipantes(participantesRes.data);
      setNome(grupoRes.data.nome);
      setRota(grupoRes.data.rota);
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

  const candidatos = useMemo(() => {
    if (!grupo) {
      return [];
    }

    return participantes
      .filter((p) => p.rota === grupo.rota && p.grupoId !== grupo.id)
      .sort(compararPorNome);
  }, [participantes, grupo]);

  const doGrupoVisiveis = useBusca(grupo?.participantes ?? [], buscaGrupo, textosDoParticipante);
  const doGrupoOrdenados = useMemo(() => [...doGrupoVisiveis].sort(compararPorNome), [doGrupoVisiveis]);
  const candidatosVisiveis = useBusca(candidatos, buscaCandidatos, textosDoParticipante);

  async function salvar(event: FormEvent) {
    event.preventDefault();
    setAviso('');

    if (!id) {
      return;
    }

    const payload: GrupoRequest = { nome, rota };

    try {
      await api.put(`/api/grupos/${id}`, payload);
      navigate('/grupos');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function alterarGrupoDoParticipante(
    participante: Participante,
    grupoId: string | null,
    mensagem: string,
  ) {
    setErro('');
    setAviso('');
    setProcessando(true);

    try {
      await api.put(`/api/participantes/${participante.id}`, {
        nome: participante.nome,
        whatsApp: participante.whatsApp,
        rota: participante.rota,
        grupoId,
      });

      await carregar();
      setAviso(mensagem);
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setProcessando(false);
    }
  }

  async function remover(participante: Participante) {
    if (!window.confirm(`Remover "${participante.nome}" do grupo?`)) {
      return;
    }

    await alterarGrupoDoParticipante(participante, null, 'Participante removido do grupo.');
  }

  async function adicionar(participante: Participante) {
    if (!grupo) {
      return;
    }

    await alterarGrupoDoParticipante(participante, grupo.id, 'Participante adicionado ao grupo.');
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar grupo</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/grupos')}>
          Voltar
        </button>
      </section>
    );
  }

  return (
    <section>
      <h1>Editar grupo</h1>

      {erro && <p className="erro">{erro}</p>}
      {aviso && <p className="aviso">{aviso}</p>}

      {carregando && !grupo ? (
        <p className="carregando">Carregando…</p>
      ) : (
        grupo && (
          <>
            <form onSubmit={(event) => void salvar(event)} className="formulario">
              <label>
                Nome
                <input value={nome} onChange={(event) => setNome(event.target.value)} required />
              </label>

              <label>
                Rota
                <select value={rota} onChange={(event) => setRota(event.target.value as Rota)}>
                  {ROTAS.map((opcao) => (
                    <option key={opcao} value={opcao}>
                      {opcao}
                    </option>
                  ))}
                </select>
              </label>

              <div className="acoes">
                <button type="submit">Salvar</button>
                <button type="button" onClick={() => navigate('/grupos')}>
                  Cancelar
                </button>
              </div>
            </form>

            <h2>{`Pessoas do grupo (${grupo.participantes.length}/${CAPACIDADE_GRUPO})`}</h2>

            <CampoBusca valor={buscaGrupo} onChange={setBuscaGrupo} placeholder="Pesquisar por nome" />

            {grupo.participantes.length === 0 ? (
              <p className="vazio">Nenhum participante neste grupo.</p>
            ) : (
              <TabelaRolavel>
                <thead>
                  <tr>
                    <th>Nome</th>
                    <th>Ações</th>
                  </tr>
                </thead>
                <tbody>
                  {doGrupoOrdenados.length === 0 && (
                    <tr>
                      <td colSpan={2} className="vazio">{`Nenhum resultado para "${buscaGrupo.trim()}".`}</td>
                    </tr>
                  )}

                  {doGrupoOrdenados.map((p) => (
                    <tr key={p.id}>
                      <td data-label="Nome">{p.nome}</td>
                      <td className="td-acoes">
                        <div className="acoes">
                          <button
                            type="button"
                            className="perigo"
                            disabled={processando}
                            onClick={() => void remover(p)}
                          >
                            Remover
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </TabelaRolavel>
            )}

            <h2>Adicionar pessoas</h2>

            {grupo.participantes.length >= CAPACIDADE_GRUPO ? (
              <p className="vazio">Grupo atingiu a capacidade máxima de 15 participantes.</p>
            ) : candidatos.length === 0 ? (
              <p className="vazio">{`Nenhum participante de ${grupo.rota} fora deste grupo.`}</p>
            ) : (
              <>
                <CampoBusca
                  valor={buscaCandidatos}
                  onChange={setBuscaCandidatos}
                  placeholder="Pesquisar por nome"
                />

                <TabelaRolavel>
                  <thead>
                    <tr>
                      <th>Nome</th>
                      <th>Ações</th>
                    </tr>
                  </thead>
                  <tbody>
                    {candidatosVisiveis.length === 0 && (
                      <tr>
                        <td colSpan={2} className="vazio">{`Nenhum resultado para "${buscaCandidatos.trim()}".`}</td>
                      </tr>
                    )}

                    {candidatosVisiveis.map((p) => (
                      <tr key={p.id}>
                        <td data-label="Nome">{p.nome}</td>
                        <td className="td-acoes">
                          <div className="acoes">
                            <button
                              type="button"
                              disabled={processando}
                              onClick={() => void adicionar(p)}
                            >
                              Adicionar
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </TabelaRolavel>
              </>
            )}
          </>
        )
      )}
    </section>
  );
}
