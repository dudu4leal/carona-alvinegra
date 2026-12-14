import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Competicao, CompeticaoRequest } from '../types';

export default function CompeticaoFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [codigo, setCodigo] = useState('');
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
        const { data } = await api.get<Competicao>(`/api/competicoes/${id}`);

        if (!ativo) {
          return;
        }

        setNome(data.nome);
        setCodigo(data.codigo);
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

  async function salvar(event: FormEvent) {
    event.preventDefault();

    if (!id) {
      return;
    }

    const payload: CompeticaoRequest = { nome, codigo };

    try {
      await api.put(`/api/competicoes/${id}`, payload);
      navigate('/competicoes');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar competição</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/competicoes')}>
          Voltar
        </button>
      </section>
    );
  }

  return (
    <section>
      <h1>Editar competição</h1>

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
            Código
            <input
              value={codigo}
              onChange={(event) => setCodigo(event.target.value)}
              required
            />
          </label>

          <div className="acoes">
            <button type="submit">Salvar</button>
            <button type="button" onClick={() => navigate('/competicoes')}>
              Cancelar
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
