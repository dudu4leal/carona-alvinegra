import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome } from '../hooks/useOrdenacao';
import type { Competicao } from '../types';

const textosDaCompeticao = (c: Competicao) => [c.nome, c.codigo];

export default function CompeticoesPage() {
  const navigate = useNavigate();
  const [competicoes, setCompeticoes] = useState<Competicao[]>([]);
  const [busca, setBusca] = useState('');
  const [nome, setNome] = useState('');
  const [codigo, setCodigo] = useState('');
  const [mostrandoForm, setMostrandoForm] = useState(false);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const { data } = await api.get<Competicao[]>('/api/competicoes');
      setCompeticoes(data);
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

  const filtrados = useBusca(competicoes, busca, textosDaCompeticao);
  const visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados]);

  function abrirForm() {
    setNome('');
    setCodigo('');
    setMostrandoForm(true);
  }

  async function criar(event: FormEvent) {
    event.preventDefault();

    try {
      await api.post('/api/competicoes', { nome, codigo });
      setMostrandoForm(false);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(competicao: Competicao) {
    if (!window.confirm(`Excluir "${competicao.nome}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/competicoes/${competicao.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir uma competição que possui jogos.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Competições" subtitulo="Campeonatos e torneios dos jogos.">
        {!mostrandoForm && (
          <button type="button" onClick={abrirForm}>
            + Novo
          </button>
        )}
      </CabecalhoPagina>

      {erro && <p className="erro">{erro}</p>}

      {mostrandoForm && (
        <form onSubmit={(event) => void criar(event)} className="formulario">
          <label>
            Nome
            <input
              value={nome}
              onChange={(event) => setNome(event.target.value)}
              autoFocus
              required
            />
          </label>

          <label>
            Código
            <input
              value={codigo}
              onChange={(event) => setCodigo(event.target.value)}
              placeholder="BR-26"
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">Criar</button>
            <button type="button" onClick={() => setMostrandoForm(false)}>
              Cancelar
            </button>
          </div>
        </form>
      )}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : competicoes.length === 0 ? (
        !erro && (
          <article className="cartao">
            <p className="vazio">Nenhuma competição cadastrada.</p>

            {!mostrandoForm && (
              <div className="acoes">
                <button type="button" onClick={abrirForm}>
                  Cadastrar a primeira
                </button>
              </div>
            )}
          </article>
        )
      ) : (
        <>
          <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome ou código" />

          {visiveis.length > 0 ? (
            <>
              <p className="contagem-cadastros">
                {visiveis.length} {visiveis.length === 1 ? 'competição' : 'competições'}
              </p>

              <ul className="fichas">
                {visiveis.map((competicao) => (
                  <li key={competicao.id} className="ficha">
                    <div className="ficha-topo">
                      <span className="chip-codigo">{competicao.codigo}</span>
                      <strong className="ficha-nome">{competicao.nome}</strong>
                    </div>

                    <div className="ficha-rodape">
                      <div className="acoes compactas">
                        <button
                          type="button"
                          onClick={() => navigate(`/competicoes/${competicao.id}`)}
                        >
                          Editar
                        </button>
                        <button
                          type="button"
                          className="perigo"
                          onClick={() => void excluir(competicao)}
                        >
                          Excluir
                        </button>
                      </div>
                    </div>
                  </li>
                ))}
              </ul>
            </>
          ) : (
            <p className="vazio">{`Nenhum resultado para "${busca.trim()}".`}</p>
          )}
        </>
      )}
    </section>
  );
}
