import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { api, apiErrorMessage } from '../api/client';
import type { Adversario, Competicao, Estadio, Jogo, JogoRequest } from '../types';

export default function JogoFormPage() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [competicoes, setCompeticoes] = useState<Competicao[]>([]);
  const [adversarios, setAdversarios] = useState<Adversario[]>([]);
  const [estadios, setEstadios] = useState<Estadio[]>([]);
  const [competicaoId, setCompeticaoId] = useState('');
  const [adversarioId, setAdversarioId] = useState('');
  const [estadioId, setEstadioId] = useState('');
  const [data, setData] = useState('');
  const [horarioSaida, setHorarioSaida] = useState('');
  const [pontoEmbarque, setPontoEmbarque] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);
  const [naoEncontrado, setNaoEncontrado] = useState(false);
  const [finalizado, setFinalizado] = useState(false);

  useEffect(() => {
    if (!id) {
      setNaoEncontrado(true);
      setCarregando(false);
      return;
    }

    let ativo = true;

    void (async () => {
      try {
        const [jogoRes, competicoesRes, adversariosRes, estadiosRes] = await Promise.all([
          api.get<Jogo>(`/api/jogos/${id}`),
          api.get<Competicao[]>('/api/competicoes'),
          api.get<Adversario[]>('/api/adversarios'),
          api.get<Estadio[]>('/api/estadios'),
        ]);

        if (!ativo) {
          return;
        }

        const jogo = jogoRes.data;

        setCompeticoes(competicoesRes.data);
        setAdversarios(adversariosRes.data);
        setEstadios(estadiosRes.data);
        setCompeticaoId(jogo.competicaoId);
        setAdversarioId(jogo.adversarioId);
        setEstadioId(jogo.estadioId ?? '');
        setData(jogo.data.slice(0, 10));
        setHorarioSaida(jogo.horarioSaida.slice(0, 5));
        setPontoEmbarque(jogo.pontoEmbarque);
        setFinalizado(jogo.finalizado);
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

    const payload: JogoRequest = {
      competicaoId,
      adversarioId,
      estadioId,
      data,
      horarioSaida,
      pontoEmbarque,
    };

    try {
      await api.put(`/api/jogos/${id}`, payload);
      navigate('/jogos');
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  if (naoEncontrado) {
    return (
      <section>
        <h1>Editar jogo</h1>
        <p className="erro">Registro não encontrado.</p>
        <button type="button" onClick={() => navigate('/jogos')}>
          Voltar
        </button>
      </section>
    );
  }

  return (
    <section>
      <h1>Editar jogo</h1>

      {finalizado && <p className="aviso">Jogo finalizado. Não é possível alterar.</p>}

      {erro && <p className="erro">{erro}</p>}

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <form onSubmit={(event) => void salvar(event)} className="formulario">
          <label>
            Competição
            <select value={competicaoId} onChange={(event) => setCompeticaoId(event.target.value)} disabled={finalizado} required>
              <option value="">Selecione…</option>
              {competicoes.map((competicao) => (
                <option key={competicao.id} value={competicao.id}>
                  {competicao.nome} — {competicao.codigo}
                </option>
              ))}
            </select>
          </label>

          <label>
            Adversário
            <select value={adversarioId} onChange={(event) => setAdversarioId(event.target.value)} disabled={finalizado} required>
              <option value="">Selecione…</option>
              {adversarios.map((adversario) => (
                <option key={adversario.id} value={adversario.id}>
                  {adversario.nome}
                </option>
              ))}
            </select>
          </label>

          <label>
            Estádio
            <select value={estadioId} onChange={(event) => setEstadioId(event.target.value)} disabled={finalizado} required>
              <option value="">Selecione…</option>
              {estadios.map((estadio) => (
                <option key={estadio.id} value={estadio.id}>
                  {estadio.nome} — {estadio.cidade}
                </option>
              ))}
            </select>
          </label>

          <label>
            Data
            <input
              type="date"
              value={data}
              onChange={(event) => setData(event.target.value)}
              disabled={finalizado}
              required
            />
          </label>

          <label>
            Saída
            <input
              type="time"
              value={horarioSaida}
              onChange={(event) => setHorarioSaida(event.target.value)}
              disabled={finalizado}
              required
            />
          </label>

          <label>
            Embarque
            <input
              value={pontoEmbarque}
              onChange={(event) => setPontoEmbarque(event.target.value)}
              disabled={finalizado}
              required
            />
          </label>

          <div className="acoes">
            {!finalizado && <button type="submit">Salvar</button>}
            <button type="button" onClick={() => navigate('/jogos')}>
              Cancelar
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
