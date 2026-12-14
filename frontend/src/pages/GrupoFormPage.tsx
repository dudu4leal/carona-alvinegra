import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Grupo, GrupoRequest, Rota } from '../types';

const ROTAS: Rota[] = ['Quitandinha', 'Bingen'];

export default function GrupoFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [nome, setNome] = useState('');
  const [rota, setRota] = useState<Rota>('Quitandinha');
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
        const { data } = await api.get<Grupo>(`/api/grupos/${id}`);

        if (!ativo) {
          return;
        }

        setNome(data.nome);
        setRota(data.rota);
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

    const payload: GrupoRequest = { nome, rota };

    try {
      await api.put(`/api/grupos/${id}`, payload);
      navigate('/grupos');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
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

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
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
      )}
    </section>
  );
}
