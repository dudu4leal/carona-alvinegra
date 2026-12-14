import CabecalhoPagina from '../components/CabecalhoPagina';
import TabelaRolavel from '../components/TabelaRolavel';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, apiErrorMessage } from '../api/client';
import type { Jogo, JogoRequest } from '../types';

export default function JogosPage() {
  const navigate = useNavigate();
  const [jogos, setJogos] = useState<Jogo[]>([]);
  const [competicaoCodigo, setCompeticaoCodigo] = useState('');
  const [adversario, setAdversario] = useState('');
  const [data, setData] = useState('');
  const [horarioSaida, setHorarioSaida] = useState('');
  const [pontoEmbarque, setPontoEmbarque] = useState('');
  const [erro, setErro] = useState('');
  const [carregando, setCarregando] = useState(true);

  const carregar = useCallback(async () => {
    setCarregando(true);

    try {
      const { data: jogosApi } = await api.get<Jogo[]>('/api/jogos');
      setJogos(jogosApi);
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

  function limpar() {
    setCompeticaoCodigo('');
    setAdversario('');
    setData('');
    setHorarioSaida('');
    setPontoEmbarque('');
  }

  function formatarData(valor: string): string {
    const [ano, mes, dia] = valor.slice(0, 10).split('-');
    return ano && mes && dia ? `${dia}/${mes}/${ano}` : valor;
  }

  async function salvar(event: FormEvent) {
    event.preventDefault();

    const payload: JogoRequest = {
      competicaoCodigo,
      adversario,
      data,
      horarioSaida,
      pontoEmbarque,
    };

    try {
      await api.post('/api/jogos', payload);
      limpar();
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  async function excluir(jogo: Jogo) {
    const rotulo = `${jogo.competicaoCodigo} — ${jogo.adversario}`;

    if (!window.confirm(`Excluir "${rotulo}"? Esta ação não pode ser desfeita.`)) {
      return;
    }

    try {
      await api.delete(`/api/jogos/${jogo.id}`);
      await carregar();
    } catch (error) {
      setErro(apiErrorMessage(error));
    }
  }

  return (
    <section>
      <CabecalhoPagina titulo="Jogos" subtitulo="Jogos, data, saída e ponto de embarque." />

      {erro && <p className="erro">{erro}</p>}

      <form onSubmit={(event) => void salvar(event)} className="formulario">
        <label>
          Código
          <input
            value={competicaoCodigo}
            onChange={(event) => setCompeticaoCodigo(event.target.value)}
            placeholder="BR-26"
            required
          />
        </label>

        <label>
          Adversário
          <input value={adversario} onChange={(event) => setAdversario(event.target.value)} required />
        </label>

        <label>
          Data
          <input type="date" value={data} onChange={(event) => setData(event.target.value)} required />
        </label>

        <label>
          Saída
          <input
            type="time"
            value={horarioSaida}
            onChange={(event) => setHorarioSaida(event.target.value)}
            required
          />
        </label>

        <label>
          Embarque
          <input
            value={pontoEmbarque}
            onChange={(event) => setPontoEmbarque(event.target.value)}
            required
          />
        </label>

        <div className="acoes">
          <button type="submit">Criar</button>
        </div>
      </form>

      {carregando ? (
        <p className="carregando">Carregando…</p>
      ) : (
        <TabelaRolavel>
          <thead>
            <tr>
              <th>Código</th>
              <th>Adversário</th>
              <th>Data</th>
              <th>Saída</th>
              <th>Embarque</th>
              <th>Ações</th>
            </tr>
          </thead>
          <tbody>
            {jogos.length === 0 && (
              <tr>
                <td colSpan={6} className="vazio">Nenhum jogo cadastrado.</td>
              </tr>
            )}

            {jogos.map((jogo) => (
              <tr key={jogo.id}>
                <td><span className="selo selo-rota">{jogo.competicaoCodigo}</span></td>
                <td>{jogo.adversario}</td>
                <td>{formatarData(jogo.data)}</td>
                <td>{jogo.horarioSaida.slice(0, 5)}</td>
                <td>{jogo.pontoEmbarque}</td>
                <td>
                  <div className="acoes">
                    <button
                      type="button"
                      onClick={() => navigate(`/jogos/${jogo.id}/participantes`)}
                    >
                      Participantes
                    </button>
                    <button type="button" onClick={() => navigate(`/jogos/${jogo.id}/vans`)}>
                      Ver vans
                    </button>
                    <button type="button" onClick={() => navigate(`/jogos/${jogo.id}`)}>
                      Editar
                    </button>
                    <button
                      type="button"
                      className="perigo"
                      onClick={() => void excluir(jogo)}
                    >
                      Excluir
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </TabelaRolavel>
      )}
    </section>
  );
}
