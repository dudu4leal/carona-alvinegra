import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import CabecalhoOrdenavel from '../components/CabecalhoOrdenavel';
import SeletorOrdenacao from '../components/SeletorOrdenacao';
import CampoBusca from '../components/CampoBusca';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome, useOrdenacao } from '../hooks/useOrdenacao';
import type { Grupo, GrupoRequest, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];

const textosDoGrupo = (g: Grupo) => [g.nome];

type CampoGrupo = 'nome' | 'rota' | 'participantes';

const CAMPOS_ORDENACAO: { valor: CampoGrupo; label: string }[] = [
  { valor: 'nome', label: 'Nome' },
  { valor: 'rota', label: 'Rota' },
  { valor: 'participantes', label: 'Participantes' },
];

export default function GruposPage() {
  const navigate = useNavigate();
  const [grupos, setGrupos] = useState<Grupo[]>([]);
  const [nome, setNome] = useState('');
  const [rota, setRota] = useState<Rota>('Quitandinha');
  const [busca, setBusca] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const { data } = await api.get<Grupo[]>('/api/grupos');
      setGrupos(data);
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

  const comparar = useCallback((a: Grupo, b: Grupo, campo: CampoGrupo) => {
    switch (campo) {
      case 'rota':
        return a.rota.localeCompare(b.rota, 'pt-BR');

      case 'participantes':
        return a.participantes.length - b.participantes.length;

      case 'nome':
      default:
        return compararPorNome(a, b);
    }
  }, []);

  const visiveis = useBusca(grupos, busca, textosDoGrupo);
  const termo = busca.trim();

  const { ordenados, campo, direcao, ordenarPor } = useOrdenacao<Grupo, CampoGrupo>(
    visiveis,
    comparar,
    'nome',
    compararPorNome,
  );

  function limpar() {
    setNome('');
    setRota('Quitandinha');
  }

  async function salvar(event: FormEvent) {
    event.preventDefault();

    const payload: GrupoRequest = { nome, rota };

    try {
      await api.post('/api/grupos', payload);
      limpar();
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(grupo: Grupo) {
    if (
      !window.confirm(
        `Excluir "${grupo.nome}"? Esta ação não pode ser desfeita.`,
      )
    ) {
      return;
    }

    try {
      await api.delete(`/api/grupos/${grupo.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir um grupo que possui participantes.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Grupos" subtitulo="Grupos de torcedores organizados por rota." />

      {erro && <p className="erro">{erro}</p>}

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
          <button type="submit">Criar</button>
        </div>
      </form>

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <>
          <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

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
                <CabecalhoOrdenavel
                  label="Rota"
                  campo="rota"
                  campoAtivo={campo}
                  direcao={direcao}
                  onOrdenar={ordenarPor}
                />
                <CabecalhoOrdenavel
                  label="Participantes"
                  campo="participantes"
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
                  <td colSpan={4} className="vazio">
                    {grupos.length === 0 ? 'Nenhum grupo cadastrado.' : `Nenhum resultado para "${termo}".`}
                  </td>
                </tr>
              )}

              {ordenados.map((grupo) => (
                <tr key={grupo.id}>
                  <td data-label="Nome">{grupo.nome}</td>
                  <td data-label="Rota"><span className="selo selo-rota">{grupo.rota}</span></td>
                  <td data-label="Participantes">{grupo.participantes.length}</td>
                  <td className="td-acoes">
                    <div className="acoes">
                      <button type="button" onClick={() => navigate(`/grupos/${grupo.id}`)}>
                        Editar
                      </button>
                      <button
                        type="button"
                        className="perigo"
                        onClick={() => void excluir(grupo)}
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
