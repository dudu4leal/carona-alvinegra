import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import { formatarCpf, somenteDigitos } from '../lib/cpf';
import type { Grupo, Participante, ParticipanteRequest, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];

export default function ParticipanteFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [whatsApp, setWhatsApp] = useState('');
  const [cpf, setCpf] = useState('');
  const [rota, setRota] = useState<Rota | ''>('');
  const [grupoId, setGrupoId] = useState('');
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);

  useEffect(() => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    let ativo = true;

    void (async () => {
      try {
        const [participanteRes, gruposRes] = await Promise.all([
          api.get<Participante>(`/api/participantes/${id}`),
          api.get<Grupo[]>('/api/grupos'),
        ]);

        if (!ativo) {
          return;
        }

        setNome(participanteRes.data.nome);
        setWhatsApp(participanteRes.data.whatsApp);
        setCpf(participanteRes.data.cpf ?? '');
        setRota(participanteRes.data.rota);
        setGrupoId(participanteRes.data.grupoId ?? '');
        setGrupos(gruposRes.data);
      } catch (error) {
        if (!ativo) {
          return;
        }

        if (axios.isAxiosError(error) && error.response?.status === 404) {
          setNaoEncontrado(true);
        } else {
          setErro(apiErrorMessage(error));
        }
      } finally {
        if (ativo) {
          setCarregando(false);
        }
      }
    })();

    return () => {
      ativo = false;
    };
  }, [id]);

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

  async function salvar(event: FormEvent) {
    event.preventDefault();

    if (!id || !rota) {
      return;
    }

    const payload: ParticipanteRequest = {
      nome,
      whatsApp,
      cpf,
      rota,
      grupoId: grupoId || null,
    };

    try {
      await api.put(`/api/participantes/${id}`, payload);
      navigate('/participantes');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar participante</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/participantes')}>
          Voltar
        </button>
      </section>
    );
  }

  const gruposDaRota = rota ? grupos.filter((grupo) => grupo.rota === rota) : [];

  return (
    <section>
      <h1>Editar participante</h1>

      {erro && <p className="erro">{erro}</p>}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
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
            CPF
            <input
              inputMode="numeric"
              autoComplete="off"
              value={formatarCpf(cpf)}
              onChange={(event) => setCpf(somenteDigitos(event.target.value))}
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
              Salvar
            </button>
            <button type="button" onClick={() => navigate('/participantes')}>
              Cancelar
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
