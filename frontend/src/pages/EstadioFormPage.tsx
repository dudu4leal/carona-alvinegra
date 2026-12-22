import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Estadio, EstadioRequest } from '../types';

export default function EstadioFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [cidade, setCidade] = useState('');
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
        const { data } = await api.get<Estadio>(`/api/estadios/${id}`);

        if (!ativo) {
          return;
        }

        setNome(data.nome);
        setCidade(data.cidade);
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

    const payload: EstadioRequest = { nome, cidade };

    try {
      await api.put(`/api/estadios/${id}`, payload);
      navigate('/estadios');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar estádio</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/estadios')}>
          Voltar
        </button>
      </section>
    );
  }

  return (
    <section>
      <h1>Editar estádio</h1>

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
            Cidade
            <input value={cidade} onChange={(event) => setCidade(event.target.value)} required />
          </label>

          <div className="acoes">
            <button type="submit">Salvar</button>
            <button type="button" onClick={() => navigate('/estadios')}>
              Cancelar
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
