import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome } from '../hooks/useOrdenacao';
import type { Estadio } from '../types';

const textosDoEstadio = (e: Estadio) => [e.nome, e.cidade];

export default function EstadiosPage() {
  const navigate = useNavigate();
  const [estadios, setEstadios] = useState<Estadio[]>([]);
  const [busca, setBusca] = useState('');
  const [nome, setNome] = useState('');
  const [cidade, setCidade] = useState('');
  const [mostrandoForm, setMostrandoForm] = useState(false);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const { data } = await api.get<Estadio[]>('/api/estadios');
      setEstadios(data);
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

  const filtrados = useBusca(estadios, busca, textosDoEstadio);
  const visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados]);

  function abrirForm() {
    setNome('');
    setCidade('');
    setMostrandoForm(true);
  }

  async function criar(event: FormEvent) {
    event.preventDefault();

    try {
      await api.post('/api/estadios', { nome, cidade });
      setMostrandoForm(false);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(estadio: Estadio) {
    if (!window.confirm(`Excluir "${estadio.nome}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/estadios/${estadio.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir um estádio que possui jogos.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Estádios" subtitulo="Estádios das partidas (nome e cidade).">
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
            Cidade
            <input value={cidade} onChange={(event) => setCidade(event.target.value)} required />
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
      ) : estadios.length === 0 ? (
        !erro && (
          <article className="cartao">
            <p className="vazio">Nenhum estádio cadastrado.</p>

            {!mostrandoForm && (
              <div className="acoes">
                <button type="button" onClick={abrirForm}>
                  Cadastrar o primeiro
                </button>
              </div>
            )}
          </article>
        )
      ) : (
        <>
          <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome ou cidade" />

          {visiveis.length > 0 ? (
            <>
              <p className="contagem-cadastros">
                {visiveis.length} {visiveis.length === 1 ? 'estádio' : 'estádios'}
              </p>

              <ul className="fichas">
                {visiveis.map((estadio) => (
                  <li key={estadio.id} className="ficha">
                    <div className="ficha-topo">
                      <strong className="ficha-nome">{estadio.nome}</strong>
                    </div>
                    <p className="subtitulo">{estadio.cidade}</p>

                    <div className="ficha-rodape">
                      <div className="acoes compactas">
                        <button
                          type="button"
                          onClick={() => navigate(`/estadios/${estadio.id}`)}
                        >
                          Editar
                        </button>
                        <button
                          type="button"
                          className="perigo"
                          onClick={() => void excluir(estadio)}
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
