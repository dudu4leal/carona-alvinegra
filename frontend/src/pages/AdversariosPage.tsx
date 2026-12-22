import CabecalhoPagina from '../components/CabecalhoPagina';
import CampoBusca from '../components/CampoBusca';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import { useBusca } from '../hooks/useBusca';
import { compararPorNome } from '../hooks/useOrdenacao';
import { iniciais } from '../lib/iniciais';
import type { Adversario } from '../types';

const textosDoAdversario = (a: Adversario) => [a.nome];

export default function AdversariosPage() {
  const navigate = useNavigate();
  const [adversarios, setAdversarios] = useState<Adversario[]>([]);
  const [busca, setBusca] = useState('');
  const [nome, setNome] = useState('');
  const [mostrandoForm, setMostrandoForm] = useState(false);
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const { data } = await api.get<Adversario[]>('/api/adversarios');
      setAdversarios(data);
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

  const filtrados = useBusca(adversarios, busca, textosDoAdversario);
  const visiveis = useMemo(() => [...filtrados].sort(compararPorNome), [filtrados]);

  function abrirForm() {
    setNome('');
    setMostrandoForm(true);
  }

  async function criar(event: FormEvent) {
    event.preventDefault();

    try {
      await api.post('/api/adversarios', { nome });
      setMostrandoForm(false);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(adversario: Adversario) {
    if (!window.confirm(`Excluir "${adversario.nome}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/adversarios/${adversario.id}`);
      await carregar();
    } catch (error) {
      if (axios.isAxiosError(error) && error.response?.status === 409) {
        setErro('Não é possível excluir um adversário que possui jogos.');
      } else {
        setErro(apiErrorMessage(error));
      }
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Adversários" subtitulo="Times que o Botafogo enfrenta nos jogos.">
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
      ) : adversarios.length === 0 ? (
        !erro && (
          <article className="cartao">
            <p className="vazio">Nenhum adversário cadastrado.</p>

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
          <CampoBusca valor={busca} onChange={setBusca} placeholder="Pesquisar por nome" />

          {visiveis.length > 0 ? (
            <>
              <p className="contagem-cadastros">
                {visiveis.length} {visiveis.length === 1 ? 'adversário' : 'adversários'}
              </p>

              <ul className="fichas">
                {visiveis.map((adversario) => (
                  <li key={adversario.id} className="ficha">
                    <div className="ficha-topo">
                      <span className="medalhao" aria-hidden="true">
                        {adversario.logo ? (
                          <img src={adversario.logo} alt="" />
                        ) : (
                          iniciais(adversario.nome)
                        )}
                      </span>
                      <strong className="ficha-nome">{adversario.nome}</strong>
                    </div>

                    <div className="ficha-rodape">
                      <div className="acoes compactas">
                        <button
                          type="button"
                          onClick={() => navigate(`/adversarios/${adversario.id}`)}
                        >
                          Editar
                        </button>
                        <button
                          type="button"
                          className="perigo"
                          onClick={() => void excluir(adversario)}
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
