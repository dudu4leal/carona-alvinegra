import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, apiErrorMessage } from '../api/client';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import { compararPorNome, useOrdenacao } from '../hooks/useOrdenacao';
import type { Grupo, Participante, ParticipanteRequest, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];

type CampoParticipante = 'nome' | 'rota' | 'grupo';

const CAMPOS_ORDENACAO: { valor: CampoParticipante; label: string }[] = [
  { valor: 'nome', label: 'Nome' },
  { valor: 'rota', label: 'Rota' },
  { valor: 'grupo', label: 'Grupo' },
];

export default function ParticipantesPage() {
  const navigate = useNavigate();
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [nome, setNome] = useState('');
  const [whatsApp, setWhatsApp] = useState('');
  const [rota, setRota] = useState<Rota | ''>('');
  const [grupoId, setGrupoId] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const [participantesRes, gruposRes] = await Promise.all([
        api.get<Participante[]>('/api/participantes'),
        api.get<Grupo[]>('/api/grupos'),
      ]);

      setParticipantes(participantesRes.data);
      setGrupos(gruposRes.data);
      setErro('');
    } catch (error) {
      setErro(apiErrorMessage(error));
    } finally {
      setCarregando(false);
    }
  }, []);

  useEffect(() => {
    void carregar();
  }, [carregar]);

  const grupoPorId = useMemo(
    () => new Map(grupos.map((grupo) => [grupo.id, grupo])),
    [grupos],
  );

  const comparar = useCallback(
    (a: Participante, b: Participante, campo: CampoParticipante) => {
      switch (campo) {
        case 'rota':
          return a.rota.localeCompare(b.rota, 'pt-BR');

        case 'grupo': {
          const nomeA = a.grupoId ? grupoPorId.get(a.grupoId)?.nome ?? '' : '';
          const nomeB = b.grupoId ? grupoPorId.get(b.grupoId)?.nome ?? '' : '';

          // Participantes sem grupo vão para o fim na ordem crescente.
          if (!nomeA && !nomeB) {
            return 0;
          }

          if (!nomeA) {
            return 1;
          }

          if (!nomeB) {
            return -1;
          }

          return nomeA.localeCompare(nomeB, 'pt-BR', { sensitivity: 'base' });
        }

        case 'nome':
        default:
          return compararPorNome(a, b);
      }
    },
    [grupoPorId],
  );

  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Participante, CampoParticipante>(
    participantes,
    comparar,
    'nome',
    compararPorNome,
  );

  function limpar() {
    setNome('');
    setWhatsApp('');
    setRota('');
    setGrupoId('');
  }

  function trocarRota(novaRota: Rota | '') {
    setRota(novaRota);

    if (!novaRota) {
      setGrupoId('');
      return;
    }

    const grupoAtual = grupos.find((grupo) => grupo.id === grupoId);

    if (grupoAtual && grupoAtual.rota !== novaRota) {
      setGrupoId('');
    }
  }

  function nomeDoGrupo(id: string | null): string {
    if (!id) {
      return '—';
    }

    return grupoPorId.get(id)?.nome ?? '—';
  }

  async function salvar(event: FormEvent) {
    event.preventDefault();

    if (!rota) {
      return;
    }

    const payload: ParticipanteRequest = {
      nome,
      whatsApp,
      rota,
      grupoId: grupoId || null,
    };

    try {
      await api.post('/api/participantes', payload);
      limpar();
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(participante: Participante) {
    if (
      !window.confirm(
        `Excluir "${participante.nome}"? Esta ação não pode ser desfeita.`,
      )
    ) {
      return;
    }

    try {
      await api.delete(`/api/participantes/${participante.id}`);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  const gruposDaRota = rota ? grupos.filter((grupo) => grupo.rota === rota) : [];

  return (
    <section>
      <CabecalhoPagina titulo="Participantes" subtitulo="Quem pode ser convocado para os jogos." />

      {erro && <p className="erro">{erro}</p>}

      <form onSubmit={(event) => void salvar(event)} className="formulario">
        <label>
          Nome
          <input value={nome} onChange={(event) => setNome(event.target.value)} required />
        </label>

        <label>
          WhatsApp
          <input
            type="tel"
            value={whatsApp}
            onChange={(event) => setWhatsApp(event.target.value)}
            required
          />
        </label>

        <label>
          Rota
          <select
            value={rota}
            onChange={(event) => trocarRota(event.target.value as Rota | '')}
            required
          >
            <option value="">Selecione…</option>
            {ROTAS.map((opcao) => (
              <option key={opcao} value={opcao}>
                {opcao}
              </option>
            ))}
          </select>
        </label>

        <label>
          Grupo (opcional)
          <select value={grupoId} onChange={(event) => setGrupoId(event.target.value)}>
            <option value="">Sem grupo</option>
            {gruposDaRota.map((grupo) => (
              <option key={grupo.id} value={grupo.id}>
                {grupo.nome}
              </option>
            ))}
          </select>
        </label>

        <div className="acoes">
          <button type="submit" disabled={!rota}>
            Criar
          </button>
        </div>
      </form>

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <>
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
                  label="Nome"
                  campo="nome"
                  campoAtivo={campo}
                  direcao={direcao}
                  onOrdenar={ordenarPor}
                />
                <th>WhatsApp</th>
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
                <th>Ações</th>
              </tr>
            </thead>
            <tbody>
              {ordenados.length === 0 && (
                <tr>
                  <td colSpan={5} className="vazio">Nenhum participante cadastrado.</td>
                </tr>
              )}

              {ordenados.map((participante) => (
                <tr key={participante.id}>
                  <td data-label="Nome">{participante.nome}</td>
                  <td data-label="WhatsApp">{participante.whatsApp}</td>
                  <td data-label="Rota"><span className="selo selo-rota">{participante.rota}</span></td>
                  <td data-label="Grupo">{nomeDoGrupo(participante.grupoId)}</td>
                  <td className="td-acoes">
                    <div className="acoes">
                      <button
                        type="button"
                        onClick={() => navigate(`/participantes/${participante.id}`)}
                      >
                        Editar
                      </button>
                      <button
                        type="button"
                        className="perigo"
                        onClick={() => void excluir(participante)}
                      >
                        Excluir
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </TabelaRolavel>
        </>
      )}
    </section>
  );
}
